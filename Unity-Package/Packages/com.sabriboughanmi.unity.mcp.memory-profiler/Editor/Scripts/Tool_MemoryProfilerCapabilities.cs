#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using com.IvanMurzak.McpPlugin;
using com.IvanMurzak.ReflectorNet.Utils;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor
{
    public partial class Tool_MemoryProfiler
    {
        [AiTool(
            "memoryprofiler-capabilities",
            Title = "Memory Profiler / Capabilities",
            ReadOnlyHint = true,
            IdempotentHint = true
        )]
        [AiSkillDescription("List all available Memory Profiler MCP tools, query domains, and structured error codes.")]
        [AiSkillBody("## Workflow\n\n" +
            "1. `memoryprofiler-begin-open-snapshot` — provide file path, get OperationId\n" +
            "2. `memoryprofiler-advance-open-operation` — call repeatedly until State='Ready', then use SessionId\n" +
            "3. `memoryprofiler-get-snapshot-metadata` / `memoryprofiler-get-basic-summary` — query loaded data\n" +
            "4. `memoryprofiler-search` — search by domain with pagination, sorting, filters\n" +
            "   - Aggregated domains: summary, native-types, managed-types, unity-object-types, native-regions, native-memory-labels, native-root-allocations, native-allocation-sites, native-callstacks, native-allocations\n" +
            "   - Individual-object domains (Stage 9): unityObjects, managedObjects (each row has a NodeId)\n" +
            "5. `memoryprofiler-close-snapshot` — always call when done to free memory\n\n" +
            "## Query Domains\n\n" +
            "- `summary` — category totals (Native, Managed, Graphics, Untracked)\n" +
            "- `native-memory-labels` — named native allocator label buckets\n" +
            "- `native-allocations` — individual native heap allocations\n" +
            "- `native-types` — size/count aggregated per C++ native type\n" +
            "- `native-regions` — native memory regions with base address\n" +
            "- `managed-types` — managed .NET types with assembly info\n" +
            "- `unity-object-types` — size/count aggregated per Unity Object type\n" +
            "- `native-root-allocations` — allocation sizes aggregated by root reference\n" +
            "- `native-allocation-sites` — allocation sites index mapped to memory label\n" +
            "- `native-callstacks` — call stack symbols and stack traces\n" +
            "- `unityObjects` — individual native Unity objects (Texture2D, Mesh, Material…) — each row has NodeId\n" +
            "- `managedObjects` — individual managed GC heap objects — each row has NodeId\n\n" +
            "## Limits\n\n" +
            "- Max concurrent sessions: 2\n" +
            "- Max rows per query: 500 (default 50)\n" +
            "- File format: .snap (Unity Memory Profiler captures only)\n\n" +
            "## Error Codes\n\n" +
            "- InvalidPath — file path is null/empty\n" +
            "- FileNotFound — file does not exist at the given path\n" +
            "- UnsupportedSnapshot — file exists but is not a valid .snap file\n" +
            "- OperationNotFound — operationId does not match any active load\n" +
            "- SessionNotFound — sessionId does not match any loaded session\n" +
            "- SessionLimitReached — 2 sessions already open, close one first\n" +
            "- SnapshotNotReady — operation still in progress (not yet Ready)\n" +
            "- InvalidQuery — unknown domain or invalid parameter combination\n" +
            "- QueryLimitExceeded — limit > 500 (capped automatically)\n" +
            "- InternalError — unexpected exception during snapshot processing")]
        [Description("Returns capabilities, available domains, tool list, limits, and error codes for the Memory Profiler MCP tools.")]
        public CapabilitiesDto GetCapabilities(string? nothing = null)
        {
            var sessions = SnapshotSessionManager.ListSessions();
            return new CapabilitiesDto
            {
                PackageVersion = "0.3.0",
                MemoryProfilerPackageVersion = "1.1.12",
                MaxConcurrentSessions = 2,
                CurrentSessionCount = sessions.Count,
                MaxQueryLimit = 500,
                DefaultQueryLimit = 50,
                SupportedDomains = new List<string>
                {
                    "summary",
                    "native-memory-labels",
                    "native-allocations",
                    "native-types",
                    "native-regions",
                    "managed-types",
                    "unity-object-types",
                    "native-root-allocations",
                    "native-allocation-sites",
                    "native-callstacks",
                    "unityObjects",
                    "managedObjects"
                },
                SupportedSortFields = new List<string> { "name", "size", "count", "address" },
                Tools = new List<string>
                {
                    "memoryprofiler-capabilities",
                    "memoryprofiler-begin-open-snapshot",
                    "memoryprofiler-advance-open-operation",
                    "memoryprofiler-get-open-operation-status",
                    "memoryprofiler-cancel-open-operation",
                    "memoryprofiler-list-sessions",
                    "memoryprofiler-get-snapshot-metadata",
                    "memoryprofiler-get-basic-summary",
                    "memoryprofiler-search",
                    "memoryprofiler-diff",
                    "memoryprofiler-close-snapshot",
                    "memoryprofiler-object-details",
                    "memoryprofiler-references",
                    "memoryprofiler-paths-to-roots",
                    "memoryprofiler-export",
                    "memoryprofiler-capture"
                },
                ErrorCodes = new List<string>
                {
                    "InvalidPath",
                    "FileNotFound",
                    "UnsupportedSnapshot",
                    "OperationNotFound",
                    "SessionNotFound",
                    "SessionLimitReached",
                    "SnapshotNotReady",
                    "InvalidQuery",
                    "QueryLimitExceeded",
                    "InternalError"
                }
            };
        }
    }

    [Description("Memory Profiler MCP capabilities report.")]
    public class CapabilitiesDto
    {
        [Description("Version of this Memory Profiler MCP package.")]
        public string? PackageVersion { get; set; }
        [Description("Version of com.unity.memoryprofiler being bridged.")]
        public string? MemoryProfilerPackageVersion { get; set; }
        [Description("Maximum number of concurrently loaded snapshots.")]
        public int MaxConcurrentSessions { get; set; }
        [Description("Current number of open sessions.")]
        public int CurrentSessionCount { get; set; }
        [Description("Maximum rows returned per query call.")]
        public int MaxQueryLimit { get; set; }
        [Description("Default rows per query when limit is not specified.")]
        public int DefaultQueryLimit { get; set; }
        [Description("All supported query domain identifiers for memoryprofiler-search.")]
        public List<string>? SupportedDomains { get; set; }
        [Description("Sort fields supported by all query domains.")]
        public List<string>? SupportedSortFields { get; set; }
        [Description("All registered MCP tool names in this package.")]
        public List<string>? Tools { get; set; }
        [Description("Structured error code names returned in ErrorMessage fields.")]
        public List<string>? ErrorCodes { get; set; }
    }
}
