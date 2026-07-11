#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using com.IvanMurzak.McpPlugin;
using com.IvanMurzak.ReflectorNet.Utils;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor
{
    [AiToolType]
    public partial class Tool_MemoryProfiler
    {
        [AiTool(
            "memoryprofiler-begin-open-snapshot",
            Title = "Memory Profiler / Begin Open Snapshot",
            ReadOnlyHint = false
        )]
        [AiSkillDescription("Initiate opening a memory snapshot file (.snap) asynchronously.")]
        [AiSkillBody("Call this tool with the absolute path to a .snap file to begin loading it. " +
            "The tool returns immediately with an OperationId. Use 'memoryprofiler-advance-open-operation' " +
            "to drive the incremental crawl forward. When the State becomes 'Ready', the SessionId is returned. " +
            "A maximum of 2 concurrent sessions are allowed.")]
        [Description("Begins loading and parsing a memory snapshot file. Returns an OperationId to use with advance/status tools.")]
        public OperationStatusDto BeginOpenSnapshot(string filePath)
        {
            return MainThread.Instance.Run(() => SnapshotSessionManager.BeginOpenSnapshot(filePath));
        }

        [AiTool(
            "memoryprofiler-advance-open-operation",
            Title = "Memory Profiler / Advance Open Operation",
            ReadOnlyHint = false
        )]
        [AiSkillDescription("Advance the incremental post-processing of an open snapshot operation.")]
        [AiSkillBody("Call this tool repeatedly with the OperationId returned by 'memoryprofiler-begin-open-snapshot'. " +
            "Each call drives up to `maxSteps` (default 10) crawl steps on the main thread without freezing the Editor. " +
            "When State becomes 'Ready', the SessionId field is populated and the session is ready to query. " +
            "States: Queued, Opening, Processing, Ready, Failed, Cancelled.")]
        [Description("Advances the crawl process of an active snapshot load by a maximum number of steps. Call until State is 'Ready'.")]
        public OperationStatusDto AdvanceOpenOperation(string operationId, int maxSteps = 10)
        {
            return MainThread.Instance.Run(() => SnapshotSessionManager.AdvanceOpenOperation(operationId, maxSteps));
        }

        [AiTool(
            "memoryprofiler-get-open-operation-status",
            Title = "Memory Profiler / Get Open Operation Status",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Check the loading state and progress of an active snapshot open operation.")]
        [AiSkillBody("Use this to poll the status of a load operation between advance calls. Returns the current State and Progress (0-1 float).")]
        [Description("Gets the current status and progress percentage of a snapshot load operation.")]
        public OperationStatusDto GetOpenOperationStatus(string operationId)
        {
            return SnapshotSessionManager.GetOpenOperationStatus(operationId);
        }

        [AiTool(
            "memoryprofiler-cancel-open-operation",
            Title = "Memory Profiler / Cancel Open Operation",
            ReadOnlyHint = false
        )]
        [AiSkillDescription("Cancel a pending snapshot load and release resources.")]
        [AiSkillBody("Disposes the CachedSnapshot and FileReader for the given operation and removes it from tracking. Safe to call at any point during loading.")]
        [Description("Cancels an active snapshot open operation and frees its resources.")]
        public string CancelOpenOperation(string operationId)
        {
            MainThread.Instance.Run(() => SnapshotSessionManager.CancelOpenOperation(operationId));
            return "Cancelled";
        }

        [AiTool(
            "memoryprofiler-list-sessions",
            Title = "Memory Profiler / List Sessions",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("List all active/loaded snapshot sessions.")]
        [AiSkillBody("Returns a list of all currently open snapshot sessions with SessionId, file path, and file size in bytes. Maximum 2 sessions active at once.")]
        [Description("Lists details of all currently active loaded snapshot sessions.")]
        public List<SessionInfoDto> ListSessions(string? nothing = null)
        {
            return SnapshotSessionManager.ListSessions();
        }

        [AiTool(
            "memoryprofiler-get-snapshot-metadata",
            Title = "Memory Profiler / Get Snapshot Metadata",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Get target info and memory overview metadata for a loaded snapshot.")]
        [AiSkillBody("Returns UnityVersion, Platform, ProductName, TotalReservedMemory, TotalAllocatedMemory, and GcHeapSize for the snapshot. Requires a SessionId from a Ready operation.")]
        [Description("Gets target info and memory metadata for a loaded snapshot session.")]
        public SnapshotMetadataDto GetSnapshotMetadata(string sessionId)
        {
            return MainThread.Instance.Run(() => SnapshotSessionManager.GetSnapshotMetadata(sessionId));
        }

        [AiTool(
            "memoryprofiler-get-basic-summary",
            Title = "Memory Profiler / Get Basic Summary",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Get the primary memory breakdown summary (committed, resident size, count) by category.")]
        [AiSkillBody("Uses AllMemorySummaryModelBuilder to produce a category-level summary table with Name, Committed bytes, Resident bytes, and Count per category. Requires a SessionId from a Ready operation.")]
        [Description("Gets basic category breakdown summary (committed, resident, count) for a snapshot session.")]
        public List<SummaryRowDto> GetBasicSummary(string sessionId)
        {
            return MainThread.Instance.Run(() => SnapshotSessionManager.GetBasicSummary(sessionId));
        }

        [AiTool(
            "memoryprofiler-close-snapshot",
            Title = "Memory Profiler / Close Snapshot",
            ReadOnlyHint = false
        )]
        [AiSkillDescription("Close and unload a loaded snapshot session, freeing native memory.")]
        [AiSkillBody("Disposes the CachedSnapshot and FileReader for the given session and removes it from tracking. Always call this when done to avoid memory leaks.")]
        [Description("Closes and disposes a snapshot session, freeing associated native memory.")]
        public string CloseSnapshot(string sessionId)
        {
            MainThread.Instance.Run(() => SnapshotSessionManager.CloseSnapshot(sessionId));
            return "Closed";
        }
    }
}
