using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Editor;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class PackageVersionTests
    {
        [Test]
        public void PackageVersion_Matches_Expected_Constant()
        {
            Assert.AreEqual("0.3.0", PackageInfo.Version);
            Assert.AreEqual("com.sabriboughanmi.unity.mcp.memory-profiler", PackageInfo.PackageId);
            Assert.AreEqual("Unity MCP Memory Profiler", PackageInfo.DisplayName);
        }
    }
}
