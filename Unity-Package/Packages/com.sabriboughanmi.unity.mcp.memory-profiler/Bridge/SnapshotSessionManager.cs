using System;
using System.IO;
using System.Collections.Generic;
using Unity.MemoryProfiler.Editor;
using Unity.MemoryProfiler.Editor.Format;
using Unity.MemoryProfiler.Editor.Format.QueriedSnapshot;
using Unity.MemoryProfiler.Editor.EnumerationUtilities;
using Unity.MemoryProfiler.Editor.UI;
using UnityEditor;
using UnityEngine;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public static class SnapshotSessionManager
    {
        private static readonly Dictionary<string, SnapshotSession> s_Sessions = new Dictionary<string, SnapshotSession>();
        private static readonly Dictionary<string, LoadOperation> s_Operations = new Dictionary<string, LoadOperation>();

        static SnapshotSessionManager()
        {
            VerifyCompatibility();
        }

        private static void VerifyCompatibility()
        {
            try
            {
                var asm = typeof(Unity.Profiling.Memory.MemoryProfiler).Assembly;
                var pInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(asm);
                if (pInfo != null)
                {
                    if (!pInfo.version.StartsWith("1.1."))
                    {
                        Debug.LogWarning($"[Unity MCP Memory Profiler] The installed version of '{pInfo.name}' is '{pInfo.version}'. This package has only been tested and validated with com.unity.memoryprofiler version 1.1.x (such as 1.1.12). You may experience compatibility issues or compilation errors.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Unity MCP Memory Profiler] Failed to verify com.unity.memoryprofiler compatibility: {ex.Message}");
            }
        }

        internal class LoadOperation
        {
            public string Id;
            public string FilePath;
            public FileReader Reader;
            public CachedSnapshot Snapshot;
            public IEnumerator<EnumerationStatus> Enumerator;
            public string State;
            public float Progress;
            public string ErrorMessage;
        }

        [InitializeOnLoadMethod]
        public static void CleanupAll()
        {
            foreach (var op in s_Operations.Values)
            {
                try
                {
                    op.Enumerator?.Dispose();
                    op.Snapshot?.Dispose();
                    op.Reader?.Close();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SnapshotSessionManager] Error disposing operation {op.Id} during cleanup: {ex.Message}");
                }
            }
            s_Operations.Clear();

            foreach (var session in s_Sessions.Values)
            {
                try
                {
                    session.Dispose();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SnapshotSessionManager] Error disposing session {session.Id} during cleanup: {ex.Message}");
                }
            }
            s_Sessions.Clear();
            SnapshotCaptureManager.CleanupAll();
        }

        /// <summary>Must be called on the main thread.</summary>
        public static OperationStatusDto BeginOpenSnapshot(string filePath)
        {
            string opId = Guid.NewGuid().ToString();

            // Two-session limit
            if (s_Sessions.Count >= 2)
            {
                return new OperationStatusDto
                {
                    OperationId = opId,
                    State = "Failed",
                    Progress = 0f,
                    ErrorMessage = "Cannot open snapshot: Maximum of 2 active sessions reached.",
                    SessionId = null
                };
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return new OperationStatusDto
                {
                    OperationId = opId,
                    State = "Failed",
                    Progress = 0f,
                    ErrorMessage = $"File does not exist: '{filePath}'",
                    SessionId = null
                };
            }

            var op = new LoadOperation
            {
                Id = opId,
                FilePath = filePath,
                State = "Queued",
                Progress = 0f
            };
            s_Operations[opId] = op;

            try
            {
                var reader = new FileReader();
                ReadError error = reader.Open(filePath);
                if (error != ReadError.Success)
                {
                    reader.Close();
                    op.State = "Failed";
                    op.ErrorMessage = $"Failed to open snapshot: {error}";
                    return GetStatusDto(op);
                }

                op.Reader = reader;
                op.Snapshot = new CachedSnapshot(reader);
                op.Enumerator = op.Snapshot.PostProcess(crawlManaged: true);
                op.State = "Opening";
            }
            catch (Exception ex)
            {
                op.State = "Failed";
                op.ErrorMessage = $"Error initializing snapshot open: {ex.Message}";
                op.Snapshot?.Dispose();
                op.Reader?.Close();
            }

            return GetStatusDto(op);
        }

        /// <summary>Must be called on the main thread.</summary>
        public static OperationStatusDto AdvanceOpenOperation(string operationId, int maxSteps)
        {
            if (SnapshotCaptureManager.HasOperation(operationId))
            {
                return SnapshotCaptureManager.AdvanceCaptureOperation(operationId, maxSteps);
            }

            if (!s_Operations.TryGetValue(operationId, out var op))
            {
                return new OperationStatusDto
                {
                    OperationId = operationId,
                    State = "Failed",
                    Progress = 0f,
                    ErrorMessage = $"Operation '{operationId}' not found.",
                    SessionId = null
                };
            }

            if (op.State == "Failed" || op.State == "Cancelled")
            {
                return GetStatusDto(op);
            }

            op.State = "Processing";

            try
            {
                int stepsTaken = 0;
                bool hasMore = true;
                while (stepsTaken < maxSteps && hasMore)
                {
                    hasMore = op.Enumerator.MoveNext();
                    stepsTaken++;
                }

                if (!hasMore)
                {
                    // Finished processing! Create the session.
                    string sessionId = Guid.NewGuid().ToString();
                    var session = new SnapshotSession(sessionId, op.FilePath, op.Reader, op.Snapshot);
                    s_Sessions[sessionId] = session;

                    op.State = "Ready";
                    op.Progress = 1.0f;

                    // Remove from active operations list as it's completed
                    s_Operations.Remove(operationId);

                    return new OperationStatusDto
                    {
                        OperationId = operationId,
                        State = "Ready",
                        Progress = 1.0f,
                        ErrorMessage = null,
                        SessionId = sessionId
                    };
                }
                else
                {
                    var status = op.Enumerator.Current;
                    op.Progress = status != null ? (float)status.CurrentStep / status.StepCount : 0.5f;
                }
            }
            catch (Exception ex)
            {
                op.State = "Failed";
                op.ErrorMessage = $"Crawl error: {ex.Message}";
                op.Snapshot?.Dispose();
                op.Reader?.Close();
            }

            return GetStatusDto(op);
        }

        /// <summary>May be called from any thread.</summary>
        public static OperationStatusDto GetOpenOperationStatus(string operationId)
        {
            if (SnapshotCaptureManager.HasOperation(operationId))
            {
                return SnapshotCaptureManager.GetCaptureOperationStatus(operationId);
            }

            if (s_Operations.TryGetValue(operationId, out var op))
            {
                return GetStatusDto(op);
            }

            return new OperationStatusDto
            {
                OperationId = operationId,
                State = "Failed",
                Progress = 0f,
                ErrorMessage = $"Operation '{operationId}' not found.",
                SessionId = null
            };
        }

        /// <summary>Must be called on the main thread.</summary>
        public static void CancelOpenOperation(string operationId)
        {
            if (SnapshotCaptureManager.HasOperation(operationId))
            {
                SnapshotCaptureManager.CancelCaptureOperation(operationId);
                return;
            }

            if (s_Operations.TryGetValue(operationId, out var op))
            {
                op.State = "Cancelled";
                try
                {
                    op.Enumerator?.Dispose();
                    op.Snapshot?.Dispose();
                    op.Reader?.Close();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SnapshotSessionManager] Error during cancellation of {operationId}: {ex.Message}");
                }
                s_Operations.Remove(operationId);
            }
        }

        /// <summary>May be called from any thread.</summary>
        public static List<SessionInfoDto> ListSessions()
        {
            var list = new List<SessionInfoDto>();
            foreach (var session in s_Sessions.Values)
            {
                long size = 0;
                try
                {
                    if (File.Exists(session.FilePath))
                        size = new FileInfo(session.FilePath).Length;
                }
                catch { }

                list.Add(new SessionInfoDto
                {
                    SessionId = session.Id,
                    FilePath = session.FilePath,
                    FileSize = size
                });
            }
            return list;
        }

        /// <summary>Must be called on the main thread.</summary>
        public static SnapshotMetadataDto GetSnapshotMetadata(string sessionId)
        {
            if (!s_Sessions.TryGetValue(sessionId, out var session))
                throw new KeyNotFoundException($"Session '{sessionId}' not found.");

            var cs = session.Snapshot;
            var meta = cs.MetaData;
            var stats = meta.TargetMemoryStats;

            ulong totalReserved = 0;
            ulong totalAllocated = 0;
            ulong heapSize = 0;

            if (stats.HasValue)
            {
                totalReserved = stats.Value.TotalReservedMemory;
                totalAllocated = stats.Value.TotalUsedMemory;
                heapSize = stats.Value.GcHeapReservedMemory;
            }

            return new SnapshotMetadataDto
            {
                UnityVersion = meta.UnityVersion ?? "Unknown",
                Platform = $"{meta.Platform} {meta.PlatformExtra}".Trim(),
                ProductName = meta.ProductName ?? "Unknown",
                TotalReservedMemory = totalReserved,
                TotalAllocatedMemory = totalAllocated,
                GcHeapSize = heapSize
            };
        }

        /// <summary>Must be called on the main thread.</summary>
        public static List<SummaryRowDto> GetBasicSummary(string sessionId)
        {
            if (!s_Sessions.TryGetValue(sessionId, out var session))
                throw new KeyNotFoundException($"Session '{sessionId}' not found.");

            var list = new List<SummaryRowDto>();
            var builder = new AllMemorySummaryModelBuilder(session.Snapshot, null);
            var model = builder.Build();
            foreach (var row in model.Rows)
            {
                list.Add(new SummaryRowDto
                {
                    Name = row.Name,
                    Committed = row.BaseSize.Committed,
                    Resident = row.BaseSize.Resident,
                    Count = row.BaseCount
                });
            }
            return list;
        }

        /// <summary>Must be called on the main thread.</summary>
        public static void CloseSnapshot(string sessionId)
        {
            if (s_Sessions.TryGetValue(sessionId, out var session))
            {
                try
                {
                    session.Dispose();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SnapshotSessionManager] Error closing session {sessionId}: {ex.Message}");
                }
                s_Sessions.Remove(sessionId);
            }
        }

        public static SnapshotSession GetSession(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId)) return null;
            s_Sessions.TryGetValue(sessionId, out var session);
            return session;
        }

        private static OperationStatusDto GetStatusDto(LoadOperation op)
        {
            return new OperationStatusDto
            {
                OperationId = op.Id,
                State = op.State,
                Progress = op.Progress,
                ErrorMessage = op.ErrorMessage,
                SessionId = null
            };
        }
    }
}
