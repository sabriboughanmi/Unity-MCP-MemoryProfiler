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
            "memoryprofiler-object-details",
            Title = "Memory Profiler / Object Details",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Get detailed information for a specific memory object (UnityObject, ManagedObject, NativeObject, NativeAllocation, etc.) using its NodeId.")]
        [AiSkillBody("## Input\n\n" +
            "- `sessionId`: the active snapshot session ID\n" +
            "- `nodeId`: the NodeId (e.g. 'UnityObject:12', 'ManagedObject:450')\n\n" +
            "## Output\n\n" +
            "Detailed metadata such as sizes, type info, namespace, assembly, instance ID, asset path, and connection mapping.")]
        [Description("Returns detailed metadata for a specific memory node in the snapshot.")]
        public ObjectDetailsDto GetObjectDetails(
            string sessionId,
            string nodeId)
        {
            return MainThread.Instance.Run(() => ObjectDetailsEngine.GetObjectDetails(sessionId, nodeId));
        }
    }
}
