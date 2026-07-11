using UnityEditor;
using UnityEngine;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;
using System.Linq;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor
{
    public static class MemoryProfilerMenuItems
    {
        private static string s_LastOpId = null;
        private static string s_LastSessionId = null;

        [MenuItem("Tools/Unity MCP Memory Profiler/Manual Test/Open Test Snapshot")]
        public static void OpenSnapshotMenu()
        {
            string path = EditorUtility.OpenFilePanel("Open Memory Snapshot", "", "snap");
            if (string.IsNullOrEmpty(path)) return;

            var op = SnapshotSessionManager.BeginOpenSnapshot(path);
            if (op.State == "Failed")
            {
                Debug.LogError($"[Memory Profiler Menu] Begin load failed: {op.ErrorMessage}");
                return;
            }

            s_LastOpId = op.OperationId;
            Debug.Log($"[Memory Profiler Menu] Started loading: {path}. OpID: {s_LastOpId}");

            // Run update ticks to advance incrementally
            EditorApplication.update += TickLoading;
        }

        private static void TickLoading()
        {
            if (string.IsNullOrEmpty(s_LastOpId))
            {
                EditorApplication.update -= TickLoading;
                return;
            }

            var op = SnapshotSessionManager.AdvanceOpenOperation(s_LastOpId, 5);
            if (op.State == "Ready")
            {
                s_LastSessionId = op.SessionId;
                s_LastOpId = null;
                EditorApplication.update -= TickLoading;
                Debug.Log($"[Memory Profiler Menu] Load Complete! SessionID: {s_LastSessionId}");
                EditorUtility.DisplayDialog("Memory Profiler", "Snapshot loaded successfully!", "OK");
            }
            else if (op.State == "Failed" || op.State == "Cancelled")
            {
                s_LastOpId = null;
                EditorApplication.update -= TickLoading;
                Debug.LogError($"[Memory Profiler Menu] Load failed or cancelled: {op.ErrorMessage}");
                EditorUtility.DisplayDialog("Memory Profiler", $"Load failed: {op.ErrorMessage}", "OK");
            }
            else
            {
                Debug.Log($"[Memory Profiler Menu] Loading progress: {op.Progress * 100:F1}% ({op.State})");
            }
        }

        [MenuItem("Tools/Unity MCP Memory Profiler/Manual Test/Show Test Snapshot Summary")]
        public static void ShowSummaryMenu()
        {
            var sessions = SnapshotSessionManager.ListSessions();
            if (sessions.Count == 0)
            {
                Debug.LogWarning("[Memory Profiler Menu] No active sessions.");
                return;
            }

            string targetSessionId = s_LastSessionId ?? sessions.First().SessionId;
            var meta = SnapshotSessionManager.GetSnapshotMetadata(targetSessionId);
            var summary = SnapshotSessionManager.GetBasicSummary(targetSessionId);

            string info = $"Product: {meta.ProductName}\n" +
                          $"Unity: {meta.UnityVersion}\n" +
                          $"Platform: {meta.Platform}\n" +
                          $"Reserved: {meta.TotalReservedMemory / 1024 / 1024} MB\n" +
                          $"Allocated: {meta.TotalAllocatedMemory / 1024 / 1024} MB\n" +
                          $"GC Heap: {meta.GcHeapSize / 1024 / 1024} MB\n\n" +
                          "Categories:\n";

            foreach (var row in summary)
            {
                info += $"- {row.Name}: Committed={row.Committed / 1024 / 1024}MB, Resident={row.Resident / 1024 / 1024}MB, Count={row.Count}\n";
            }

            Debug.Log($"[Memory Profiler Menu] Summary Info:\n{info}");
            EditorUtility.DisplayDialog("Snapshot Summary", info, "OK");
        }

        [MenuItem("Tools/Unity MCP Memory Profiler/Manual Test/List Snapshot Sessions")]
        public static void ListSessionsMenu()
        {
            var sessions = SnapshotSessionManager.ListSessions();
            string log = $"Active Sessions ({sessions.Count}):\n";
            foreach (var s in sessions)
            {
                log += $"- ID: {s.SessionId}, File: {s.FilePath}, Size: {s.FileSize / 1024 / 1024} MB\n";
            }
            Debug.Log(log);
            EditorUtility.DisplayDialog("Sessions", log, "OK");
        }

        [MenuItem("Tools/Unity MCP Memory Profiler/Manual Test/Close Test Snapshot")]
        public static void CloseSnapshotMenu()
        {
            var sessions = SnapshotSessionManager.ListSessions();
            if (sessions.Count == 0)
            {
                Debug.LogWarning("[Memory Profiler Menu] No active sessions to close.");
                return;
            }

            string targetSessionId = s_LastSessionId ?? sessions.First().SessionId;
            SnapshotSessionManager.CloseSnapshot(targetSessionId);
            if (s_LastSessionId == targetSessionId) s_LastSessionId = null;
            Debug.Log($"[Memory Profiler Menu] Closed session: {targetSessionId}");
            EditorUtility.DisplayDialog("Memory Profiler", "Session closed.", "OK");
        }

        [MenuItem("Tools/Unity MCP Memory Profiler/Manual Test/Cancel Snapshot Operation")]
        public static void CancelOperationMenu()
        {
            if (string.IsNullOrEmpty(s_LastOpId))
            {
                Debug.LogWarning("[Memory Profiler Menu] No active load operation to cancel.");
                return;
            }

            SnapshotSessionManager.CancelOpenOperation(s_LastOpId);
            s_LastOpId = null;
            Debug.Log("[Memory Profiler Menu] Cancelled active load operation.");
            EditorUtility.DisplayDialog("Memory Profiler", "Operation cancelled.", "OK");
        }
    }
}
