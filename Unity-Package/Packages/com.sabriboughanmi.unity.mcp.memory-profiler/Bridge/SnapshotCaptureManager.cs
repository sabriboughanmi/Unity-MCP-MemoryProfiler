using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Unity.Profiling.Memory;
using UnityEditorInternal;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public static class SnapshotCaptureManager
    {
        internal class CaptureOperation
        {
            public string Id;
            public string TempFilePath;
            public string TargetFilePath;
            public string Preset;
            public uint CustomMask;
            public string TargetRequirement;
            public string State; // "Queued" | "Capturing" | "Captured" | "OpeningSnapshot" | "Ready" | "Failed" | "Cancelled"
            public float Progress;
            public string ErrorMessage;
            public bool OpenAfterCapture;
            public string SessionId;
            public string OpenOperationId;
            public bool IsNativeCaptureStarted;
        }

        private static readonly Dictionary<string, CaptureOperation> s_CaptureOperations = new Dictionary<string, CaptureOperation>();

        public static bool HasOperation(string operationId)
        {
            return s_CaptureOperations.ContainsKey(operationId);
        }

        public static void CleanupAll()
        {
            foreach (var op in s_CaptureOperations.Values)
            {
                try
                {
                    if (File.Exists(op.TempFilePath)) File.Delete(op.TempFilePath);
                }
                catch {}
            }
            s_CaptureOperations.Clear();
        }

        public static OperationStatusDto GetCaptureOperationStatus(string operationId)
        {
            if (!s_CaptureOperations.TryGetValue(operationId, out var op))
            {
                return new OperationStatusDto
                {
                    OperationId = operationId,
                    State = "Failed",
                    ErrorMessage = "Operation not found."
                };
            }

            if (op.State == "OpeningSnapshot" && !string.IsNullOrEmpty(op.OpenOperationId))
            {
                var openStatus = SnapshotSessionManager.GetOpenOperationStatus(op.OpenOperationId);
                op.Progress = 0.5f + (openStatus.Progress * 0.5f);
                if (openStatus.State == "Ready")
                {
                    op.State = "Ready";
                    op.SessionId = openStatus.SessionId;
                    op.Progress = 1f;
                }
                else if (openStatus.State == "Failed")
                {
                    op.State = "Failed";
                    op.ErrorMessage = openStatus.ErrorMessage;
                }
            }

            return new OperationStatusDto
            {
                OperationId = op.Id,
                State = op.State,
                Progress = op.Progress,
                ErrorMessage = op.ErrorMessage,
                SessionId = op.SessionId
            };
        }

        public static OperationStatusDto AdvanceCaptureOperation(string operationId, int maxSteps)
        {
            if (!s_CaptureOperations.TryGetValue(operationId, out var op))
            {
                return new OperationStatusDto
                {
                    OperationId = operationId,
                    State = "Failed",
                    ErrorMessage = "Operation not found."
                };
            }

            if (op.State == "OpeningSnapshot" && !string.IsNullOrEmpty(op.OpenOperationId))
            {
                var openStatus = SnapshotSessionManager.AdvanceOpenOperation(op.OpenOperationId, maxSteps);
                op.Progress = 0.5f + (openStatus.Progress * 0.5f);
                if (openStatus.State == "Ready")
                {
                    op.State = "Ready";
                    op.SessionId = openStatus.SessionId;
                    op.Progress = 1f;
                }
                else if (openStatus.State == "Failed")
                {
                    op.State = "Failed";
                    op.ErrorMessage = openStatus.ErrorMessage;
                }
            }
            else if (op.State == "Captured" && op.OpenAfterCapture)
            {
                op.State = "OpeningSnapshot";
                var openOp = SnapshotSessionManager.BeginOpenSnapshot(op.TargetFilePath);
                op.OpenOperationId = openOp.OperationId;
                if (openOp.State == "Failed")
                {
                    op.State = "Failed";
                    op.ErrorMessage = openOp.ErrorMessage;
                }
                else
                {
                    var advancedStatus = SnapshotSessionManager.AdvanceOpenOperation(op.OpenOperationId, maxSteps);
                    op.Progress = 0.5f + (advancedStatus.Progress * 0.5f);
                }
            }

            return GetCaptureOperationStatus(operationId);
        }

        public static void CancelCaptureOperation(string operationId)
        {
            if (s_CaptureOperations.TryGetValue(operationId, out var op))
            {
                if (op.State == "Queued" && !op.IsNativeCaptureStarted)
                {
                    op.State = "Cancelled";
                }
                else if (op.State == "OpeningSnapshot" && !string.IsNullOrEmpty(op.OpenOperationId))
                {
                    SnapshotSessionManager.CancelOpenOperation(op.OpenOperationId);
                    op.State = "Cancelled";
                }
                else if (op.State == "Capturing")
                {
                    throw new InvalidOperationException("Active native capture cancellation is unavailable.");
                }
            }
        }

        public static OperationStatusDto BeginCapture(
            string preset,
            uint customMask,
            string targetRequirement,
            bool openAfterCapture,
            string outputPath)
        {
            string opId = Guid.NewGuid().ToString();

            int targetId = ProfilerDriver.connectedProfiler;
            bool isPlayer = targetId != -1;

            if (targetRequirement == "RequireEditor" && isPlayer)
            {
                return new OperationStatusDto
                {
                    OperationId = opId,
                    State = "Failed",
                    ErrorMessage = "Capture failed: Profiler target is set to a Player, but RequireEditor target requirement was specified."
                };
            }
            if (targetRequirement == "RequireConnectedPlayer" && !isPlayer)
            {
                return new OperationStatusDto
                {
                    OperationId = opId,
                    State = "Failed",
                    ErrorMessage = "Capture failed: Profiler target is set to Editor, but RequireConnectedPlayer target requirement was specified."
                };
            }

            CaptureFlags flags = CaptureFlags.ManagedObjects;
            if (preset == "Minimal")
            {
                flags = CaptureFlags.ManagedObjects;
            }
            else if (preset == "Standard")
            {
                flags = CaptureFlags.ManagedObjects | CaptureFlags.NativeObjects;
            }
            else if (preset == "Full")
            {
                flags = CaptureFlags.ManagedObjects | CaptureFlags.NativeObjects | CaptureFlags.NativeAllocations | CaptureFlags.NativeAllocationSites | CaptureFlags.NativeStackTraces;
            }
            else if (preset == "Custom")
            {
                flags = (CaptureFlags)customMask;
            }

            if (string.IsNullOrEmpty(outputPath))
            {
                string folder = Path.Combine(Directory.GetCurrentDirectory(), "MemoryCaptures/MCP");
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                outputPath = Path.Combine(folder, $"Snapshot_{timestamp}.snap");
            }
            else
            {
                outputPath = Path.GetFullPath(outputPath);
                string dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }

            string tempPath = Path.ChangeExtension(outputPath, ".tmpsnap");

            var op = new CaptureOperation
            {
                Id = opId,
                TempFilePath = tempPath,
                TargetFilePath = outputPath,
                Preset = preset,
                CustomMask = customMask,
                TargetRequirement = targetRequirement,
                State = "Queued",
                Progress = 0f,
                OpenAfterCapture = openAfterCapture
            };
            s_CaptureOperations[opId] = op;

            EditorApplication.delayCall += () =>
            {
                if (op.State == "Cancelled") return;

                op.State = "Capturing";
                op.Progress = 0.25f;
                op.IsNativeCaptureStarted = true;

                try
                {
                    Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot(op.TempFilePath, (path, success) =>
                    {
                        if (op.State == "Cancelled")
                        {
                            if (File.Exists(path)) File.Delete(path);
                            return;
                        }

                        if (success && File.Exists(path))
                        {
                            try
                            {
                                if (File.Exists(op.TargetFilePath))
                                    File.Delete(op.TargetFilePath);

                                File.Move(path, op.TargetFilePath);
                                op.State = "Captured";
                                op.Progress = 0.5f;
                            }
                            catch (Exception ex)
                            {
                                op.State = "Failed";
                                op.ErrorMessage = $"Failed to move temporary capture file to target destination: {ex.Message}";
                            }
                        }
                        else
                        {
                            op.State = "Failed";
                            op.ErrorMessage = "Native snapshot capture callback reported failure or temporary file was missing.";
                            if (File.Exists(path)) File.Delete(path);
                        }
                    }, flags);
                }
                catch (Exception ex)
                {
                    op.State = "Failed";
                    op.ErrorMessage = $"Exception thrown during TakeSnapshot: {ex.Message}";
                }
            };

            return new OperationStatusDto
            {
                OperationId = opId,
                State = op.State,
                Progress = op.Progress
            };
        }
    }
}
