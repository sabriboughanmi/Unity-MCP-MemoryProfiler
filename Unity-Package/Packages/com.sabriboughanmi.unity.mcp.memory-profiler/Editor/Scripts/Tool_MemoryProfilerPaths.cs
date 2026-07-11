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
            "memoryprofiler-paths-to-roots",
            Title = "Memory Profiler / Paths to Roots",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Find paths from retaining roots (GC handles, static fields, native roots) to a target memory object using bounded traversal.")]
        [AiSkillBody("## Input\n\n" +
            "- `sessionId`: the active snapshot session ID\n" +
            "- `nodeId`: the target object NodeId\n" +
            "- `maxDepth`: maximum traversal depth (default 16, cap 64)\n" +
            "- `maxPaths`: maximum paths to return (default 5, cap 20)\n" +
            "- `maxVisitedNodes`: maximum nodes to inspect before halting (default 50000, cap 100000)\n\n" +
            "## Output\n\n" +
            "A list of shortest paths from GC/native roots retaining the target node, including node descriptions and truncation flags.")]
        [Description("Returns shortest paths from retaining roots to the target memory object.")]
        public PathsToRootsResultDto GetPathsToRoots(
            string sessionId,
            string nodeId,
            int maxDepth = 16,
            int maxPaths = 5,
            int maxVisitedNodes = 50000)
        {
            return MainThread.Instance.Run(() => PathsToRootsEngine.GetPathsToRoots(
                sessionId, nodeId, maxDepth, maxPaths, maxVisitedNodes));
        }
    }
}
