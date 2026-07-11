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
            "memoryprofiler-capture",
            Title = "Memory Profiler / Capture Snapshot",
            ReadOnlyHint = false
        )]
        [AiSkillDescription("Capture a new memory snapshot asynchronously using Unity's public MemoryProfiler API.")]
        [AiSkillBody("## Input\n\n" +
            "- `preset`: Minimal | Standard | Full | Custom (default: Standard)\n" +
            "- `customMask`: Bitwise mask representing capture flags when preset is 'Custom' (default: 0)\n" +
            "- `targetRequirement`: CurrentProfilerTarget | RequireEditor | RequireConnectedPlayer (default: CurrentProfilerTarget)\n" +
            "- `openAfterCapture`: if true, automatically transitions to opening the captured snapshot afterwards (default: true)\n" +
            "- `outputPath`: optional absolute path to save the .snap file. Defaults to <ProjectRoot>/MemoryCaptures/MCP/Snapshot_<Timestamp>.snap\n\n" +
            "## Output\n\n" +
            "OperationStatusDto containing the OperationId and the current capture state. " +
            "If `openAfterCapture` is true, use 'memoryprofiler-advance-open-operation' to drive post-processing once state becomes 'Captured' or 'OpeningSnapshot'.")]
        [Description("Takes a memory snapshot asynchronously according to requested presets and target requirements.")]
        public OperationStatusDto Capture(
            string? preset = "Standard",
            int customMask = 0,
            string? targetRequirement = "CurrentProfilerTarget",
            bool openAfterCapture = true,
            string? outputPath = null)
        {
            return MainThread.Instance.Run(() => SnapshotCaptureManager.BeginCapture(
                preset ?? "Standard",
                (uint)customMask,
                targetRequirement ?? "CurrentProfilerTarget",
                openAfterCapture,
                outputPath ?? ""
            ));
        }
    }
}
