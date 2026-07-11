using UnityEditor;
using UnityEngine;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor
{
    public static class PackageDiagnostics
    {
        [MenuItem("Tools/Unity MCP Memory Profiler/Package Diagnostics")]
        public static void DisplayDiagnostics()
        {
            string packageVersion = PackageInfo.Version;
            string unityVersion = Application.unityVersion;
            string memoryProfilerVersion = "1.1.12"; // Pinned version as defined in the plan
            string ivanMcpVersion = com.IvanMurzak.Unity.MCP.UnityMcpPlugin.Version;
            
            string message = $"Package Version: {packageVersion}\n" +
                             $"Unity Version: {unityVersion}\n" +
                             $"Memory Profiler Version: {memoryProfilerVersion}\n" +
                             $"Ivan MCP Version: {ivanMcpVersion}\n" +
                             $"Assembly: SabriBoughanmi.UnityMCP.MemoryProfiler.Editor\n" +
                             $"Bridge Assembly Target: Unity.MemoryProfiler.Editor\n" +
                             $"Dependency Assembly: com.IvanMurzak.Unity.MCP.Editor";
                             
            Debug.Log($"[Package Diagnostics]\n{message}");
            EditorUtility.DisplayDialog("Package Diagnostics", message, "OK");
        }
    }
}
