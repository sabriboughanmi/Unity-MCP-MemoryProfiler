#nullable enable
using System;
using System.ComponentModel;
using com.IvanMurzak.McpPlugin;
using com.IvanMurzak.ReflectorNet.Utils;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor
{
    public partial class Tool_MemoryProfiler
    {
        [AiTool(
            "memoryprofiler-diff",
            Title = "Memory Profiler / Diff",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Compare two loaded memory snapshot sessions or exported JSON profiles (before/after) and return deltas for a specific domain.")]
        [AiSkillBody("## Input Sources\n\n" +
            "The `beforeSessionId` and `afterSessionId` parameters can accept either an active snapshot session ID OR an absolute file path to a saved JSON profile.\n\n" +
            "## Domains\n\n" +
            "- `summary` — category totals with committed/resident deltas\n" +
            "- `native-memory-labels` — changes in native label bucket sizes\n" +
            "- `native-types` — changes in native C++ type allocation count/bytes\n" +
            "- `native-regions` — native region sizes/allocations compared\n" +
            "- `managed-types` — managed type metadata and size changes\n" +
            "- `unity-object-types` — aggregated unity objects compared by type\n" +
            "- `allocation-sites` — allocation site index comparisons\n" +
            "- `unityObjects` — (Detailed mode only) individual Unity assets compared using 4-pass matching logic\n\n" +
            "## DiffParams\n\n" +
            "- `search`: filter key names\n" +
            "- `exactKey`: exact match filter\n" +
            "- `offset` / `limit`: pagination (max limit 500, default 50)\n" +
            "- `sortField`: name | countdelta | sizedelta (default: sizedelta)\n" +
            "- `sortDirection`: asc | desc (default: desc)\n" +
            "- `minAbsoluteCountDelta`: skip rows with smaller absolute count change\n" +
            "- `minAbsoluteSizeDelta`: skip rows with smaller absolute byte change\n" +
            "- `positiveOnly`: only returns rows with growth\n" +
            "- `negativeOnly`: only returns rows with reduction\n" +
            "- `labelName`: optional generic filter focusing on allocations/regions/roots/sites for a specific native memory label name\n" +
            "- `labelIndex`: optional generic filter focusing on allocations/regions/roots/sites for a specific native memory label index\n\n" +
            "## Return DTO fields\n\n" +
            "Key, BeforeCount, AfterCount, CountDelta, BeforeBytes, AfterBytes, ByteDelta, BeforeCommittedBytes, AfterCommittedBytes, CommittedDelta, BeforeResidentBytes, AfterResidentBytes, ResidentDelta, MatchMethod, MatchConfidence, PathChanged, BeforePath, AfterPath")]
        [Description("Compares two snapshots (sessions or profile paths) to find leaks, increases, or reductions. Returns paginated delta rows.")]
        public DiffResultDto Diff(
            string beforeSessionId,
            string afterSessionId,
            string domain,
            string? search = null,
            string? exactKey = null,
            int offset = 0,
            int limit = 50,
            string? sortField = "sizedelta",
            string? sortDirection = "desc",
            long minAbsoluteCountDelta = 0,
            ulong minAbsoluteSizeDelta = 0,
            bool positiveOnly = false,
            bool negativeOnly = false,
            string? labelName = null,
            int labelIndex = -1)
        {
            var p = new DiffParams
            {
                Search = search ?? "",
                ExactKey = exactKey ?? "",
                Offset = offset,
                Limit = limit,
                SortField = sortField ?? "sizedelta",
                SortDirection = sortDirection ?? "desc",
                MinAbsoluteCountDelta = minAbsoluteCountDelta,
                MinAbsoluteSizeDelta = minAbsoluteSizeDelta,
                PositiveOnly = positiveOnly,
                NegativeOnly = negativeOnly,
                LabelName = labelName ?? "",
                LabelIndex = labelIndex
            };

            return MainThread.Instance.Run(() => SnapshotDiffEngine.Diff(beforeSessionId, afterSessionId, domain, p));
        }
    }
}
