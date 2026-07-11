using System;
using Unity.MemoryProfiler.Editor;
using Unity.MemoryProfiler.Editor.Format.QueriedSnapshot;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public class SnapshotSession : IDisposable
    {
        private readonly string m_Id;
        private readonly string m_FilePath;
        private readonly FileReader m_Reader;
        private readonly CachedSnapshot m_Snapshot;

        public string Id => m_Id;
        public string FilePath => m_FilePath;
        internal FileReader Reader => m_Reader;
        internal CachedSnapshot Snapshot => m_Snapshot;

        internal SnapshotSession(string id, string filePath, FileReader reader, CachedSnapshot snapshot)
        {
            m_Id = id;
            m_FilePath = filePath;
            m_Reader = reader;
            m_Snapshot = snapshot;
        }

        public void Dispose()
        {
            m_Snapshot?.Dispose();
            m_Reader?.Close();
        }
    }
}
