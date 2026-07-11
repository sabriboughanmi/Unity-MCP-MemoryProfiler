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
            "memoryprofiler-references",
            Title = "Memory Profiler / References",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Get incoming or outgoing references (one-hop connections) for a specific memory object.")]
        [AiSkillBody("## Input\n\n" +
            "- `sessionId`: the active snapshot session ID\n" +
            "- `nodeId`: the target object NodeId\n" +
            "- `direction`: 'incoming' or 'outgoing'\n" +
            "- `search`: optional text filter for names or types\n" +
            "- `sourceKindFilter` / `targetKindFilter`: optional node kind filter (e.g. 'UnityObject', 'ManagedObject')\n" +
            "- `refKindFilter`: optional reference kind filter ('Field', 'ArrayElement', 'Connection')\n" +
            "- `offset` / `limit`: pagination (max limit 500, default 50)\n" +
            "- `collapseDuplicates`: set true to collapse structurally identical edges\n\n" +
            "## Output\n\n" +
            "A list of reference edges containing source/target NodeId, kind, name, type, and field/array details.")]
        [Description("Returns incoming or outgoing reference edges for a specific memory node in the snapshot.")]
        public ReferencesResultDto GetReferences(
            string sessionId,
            string nodeId,
            string direction,
            string? search = null,
            string? sourceKindFilter = null,
            string? targetKindFilter = null,
            string? refKindFilter = null,
            int offset = 0,
            int limit = 50,
            bool collapseDuplicates = true)
        {
            return MainThread.Instance.Run(() => ObjectDetailsEngine.GetReferences(
                sessionId, nodeId, direction, search ?? "",
                sourceKindFilter ?? "", targetKindFilter ?? "", refKindFilter ?? "",
                offset, limit, collapseDuplicates));
        }
    }
}
