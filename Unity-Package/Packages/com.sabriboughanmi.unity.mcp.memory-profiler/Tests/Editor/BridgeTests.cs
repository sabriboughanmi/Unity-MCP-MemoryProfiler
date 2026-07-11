using NUnit.Framework;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class BridgeTests
    {
        [Test]
        public void Bridge_Accesses_InternalType_And_Call_Succeeds()
        {
            // 4. Call the public bridge API
            bool available = BridgeProbe.IsFileReaderAvailable();
            Assert.IsTrue(available);

            // 2. Confirms the bridge class is compiled into Unity.MemoryProfiler.Editor
            string bridgeAssemblyName = typeof(BridgeProbe).Assembly.GetName().Name;
            Assert.AreEqual("Unity.MemoryProfiler.Editor", bridgeAssemblyName, 
                "BridgeProbe must compile into Unity.MemoryProfiler.Editor via the .asmref bridge.");

            // 3. Confirms the caller/test is compiled into the test assembly
            string testAssemblyName = typeof(BridgeTests).Assembly.GetName().Name;
            Assert.AreEqual("SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests", testAssemblyName,
                "Test must run from the package test assembly.");
        }
    }
}
