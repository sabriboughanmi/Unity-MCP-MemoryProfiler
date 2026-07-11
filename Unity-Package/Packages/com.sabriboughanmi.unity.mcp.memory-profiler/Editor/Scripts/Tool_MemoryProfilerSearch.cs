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
            "memoryprofiler-search",
            Title = "Memory Profiler / Search",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Search memory data within a loaded snapshot by domain. Supports pagination, filtering, sorting, size range controls, and native-label focused filtering.")]
        [AiSkillBody("## Domains\n\n" +
            "- `summary` — category-level totals (Native, Managed, Graphics, etc.)\n" +
            "- `native-memory-labels` — named native allocator label buckets\n" +
            "- `native-allocations` — individual native heap allocations\n" +
            "- `native-types` — aggregated size/count per native C++ type\n" +
            "- `native-regions` — native memory regions with base address and allocation count\n" +
            "- `managed-types` — all managed .NET types with assembly info\n" +
            "- `unity-object-types` — aggregated size/count per Unity object type\n" +
            "- `native-root-allocations` — allocation sizes aggregated by root reference\n" +
            "- `native-allocation-sites` — allocation sites index mapped to memory label\n" +
            "- `native-callstacks` — call stack symbols and stack traces\n" +
            "- `unityObjects` — **individual** native Unity objects (Texture2D, Mesh, etc.) with NodeId\n" +
            "- `managedObjects` — **individual** managed GC heap objects with NodeId\n\n" +
            "## QueryParams\n\n" +
            "- `search`: substring filter (case-insensitive)\n" +
            "- `exactName`: exact match filter\n" +
            "- `offset`: pagination start index\n" +
            "- `limit`: max rows (capped at 500, default 50)\n" +
            "- `sortField`: name | size | count | address\n" +
            "- `sortDirection`: asc | desc\n" +
            "- `minBytes` / `maxBytes`: inclusive size filter\n" +
            "- `positiveOnly`: skip rows with 0 bytes\n" +
            "- `labelName`: optional generic filter focusing on allocations/regions/roots/sites for a specific native memory label name\n" +
            "- `labelIndex`: optional generic filter focusing on allocations/regions/roots/sites for a specific native memory label index\n\n" +
            "## Result fields\n\n" +
            "NodeId (Kind:Index, populated for unityObjects/managedObjects), Name, Size (bytes), Count, Address (hex string), Assembly, Extra")]
        [Description("Queries a specific memory domain from a loaded snapshot. Returns paginated, sorted, filtered rows.")]
        public QueryResultDto Search(
            string sessionId,
            string domain,
            string? search = null,
            string? exactName = null,
            int offset = 0,
            int limit = 50,
            string? sortField = "name",
            string? sortDirection = "desc",
            ulong minBytes = 0,
            ulong maxBytes = 0,
            bool positiveOnly = false,
            string? labelName = null,
            int labelIndex = -1)
        {
            var p = new QueryParams
            {
                Search = search ?? "",
                ExactName = exactName ?? "",
                Offset = offset,
                Limit = limit,
                SortField = sortField ?? "name",
                SortDirection = sortDirection ?? "desc",
                MinBytes = minBytes,
                MaxBytes = maxBytes,
                PositiveOnly = positiveOnly,
                LabelName = labelName ?? "",
                LabelIndex = labelIndex
            };

            return MainThread.Instance.Run(() => domain switch
            {
                "summary"                  => SnapshotQueryEngine.QuerySummary(sessionId, p),
                "native-memory-labels"     => SnapshotQueryEngine.QueryNativeMemoryLabels(sessionId, p),
                "native-allocations"       => SnapshotQueryEngine.QueryNativeAllocations(sessionId, p),
                "native-types"             => SnapshotQueryEngine.QueryNativeTypes(sessionId, p),
                "native-regions"           => SnapshotQueryEngine.QueryNativeRegions(sessionId, p),
                "managed-types"            => SnapshotQueryEngine.QueryManagedTypes(sessionId, p),
                "unity-object-types"       => SnapshotQueryEngine.QueryUnityObjectTypes(sessionId, p),
                "native-root-allocations"  => SnapshotQueryEngine.QueryNativeRootAllocations(sessionId, p),
                "native-allocation-sites"  => SnapshotQueryEngine.QueryNativeAllocationSites(sessionId, p),
                "native-callstacks"        => SnapshotQueryEngine.QueryNativeCallstacks(sessionId, p),
                "unityObjects"             => SnapshotQueryEngine.QueryUnityObjects(sessionId, p),
                "managedObjects"           => SnapshotQueryEngine.QueryManagedObjects(sessionId, p),
                _ => throw new ArgumentException($"Unknown domain '{domain}'. Valid domains: summary, native-memory-labels, native-allocations, native-types, native-regions, managed-types, unity-object-types, native-root-allocations, native-allocation-sites, native-callstacks, unityObjects, managedObjects")
            });
        }
    }
}
