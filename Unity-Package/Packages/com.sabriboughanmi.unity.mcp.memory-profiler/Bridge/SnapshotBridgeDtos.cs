using System;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    [Serializable]
    public struct SnapshotMetadataDto
    {
        public string UnityVersion;
        public string Platform;
        public string ProductName;
        public ulong TotalReservedMemory;
        public ulong TotalAllocatedMemory;
        public ulong GcHeapSize;
    }

    [Serializable]
    public struct SummaryRowDto
    {
        public string Name;
        public ulong Committed;
        public ulong Resident;
        public long Count;
    }

    [Serializable]
    public struct OperationStatusDto
    {
        public string OperationId;
        public string State;
        public float Progress;
        public string ErrorMessage;
        public string SessionId;
    }

    [Serializable]
    public struct SessionInfoDto
    {
        public string SessionId;
        public string FilePath;
        public long FileSize;
    }
}
