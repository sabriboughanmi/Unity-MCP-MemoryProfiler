using Unity.MemoryProfiler.Editor.Format.QueriedSnapshot;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public static class BridgeProbe
    {
        public static bool IsFileReaderAvailable()
        {
            // Instantiating the internal FileReader class to prove direct access without reflection
            var reader = new FileReader();
            reader.Dispose();
            return true;
        }
    }
}
