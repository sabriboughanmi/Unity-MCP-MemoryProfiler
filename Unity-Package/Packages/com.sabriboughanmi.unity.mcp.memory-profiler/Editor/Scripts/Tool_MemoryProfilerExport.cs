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
            "memoryprofiler-export",
            Title = "Memory Profiler / Export",
            ReadOnlyHint = true
        )]
        [AiSkillDescription("Export a versioned, compact JSON memory profile from a snapshot session.")]
        [AiSkillBody("## Input\n\n" +
            "- `sessionId`: the active snapshot session ID\n" +
            "- `mode`: Summary | ComparisonBaseline | Detailed (default: ComparisonBaseline)\n" +
            "- `outputPath`: optional absolute path to output file. Defaults to <ProjectRoot>/MemoryProfilerExports/MemoryProfiler_Profile_<Timestamp>.json\n" +
            "- `overwrite`: if true, overwrites the target file if it already exists (default: false)\n" +
            "- `includeUnityObjects`: (Detailed mode only) include individual Unity objects (default: true)\n" +
            "- `includeManagedObjects`: (Detailed mode only) include individual managed objects (default: true)\n" +
            "- `includeAllocationSites`: include allocation site callstacks if captured (default: true)\n" +
            "- `minimumObjectSizeBytes`: (Detailed mode only) skip objects smaller than this size in bytes (default: 0)\n" +
            "- `maxObjectsPerDomain`: (Detailed mode only) cap individual objects exported per domain (default: 10000)\n\n" +
            "## Output\n\n" +
            "The absolute file path to the exported JSON profile.")]
        [Description("Exports a structured JSON profile of the snapshot for long-term storage or build comparison.")]
        public string ExportProfile(
            string sessionId,
            string? mode = "ComparisonBaseline",
            string? outputPath = null,
            bool overwrite = false,
            bool includeUnityObjects = true,
            bool includeManagedObjects = true,
            bool includeAllocationSites = true,
            long minimumObjectSizeBytes = 0,
            int maxObjectsPerDomain = 10000)
        {
            var limits = new ExportLimitsDto
            {
                includeUnityObjects = includeUnityObjects,
                includeManagedObjects = includeManagedObjects,
                includeAllocationSites = includeAllocationSites,
                minimumObjectSizeBytes = (ulong)Math.Max(0, minimumObjectSizeBytes),
                maxObjectsPerDomain = maxObjectsPerDomain
            };

            return MainThread.Instance.Run(() => MemoryProfilerExportEngine.ExportProfile(
                sessionId,
                mode ?? "ComparisonBaseline",
                outputPath ?? "",
                overwrite,
                limits
            ));
        }
    }
}
