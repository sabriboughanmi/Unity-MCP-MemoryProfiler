using System;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    /// <summary>
    /// Identifies a single node in the memory graph of a loaded snapshot.
    /// Valid only while the parent session remains open.
    /// Serialises as { "kind": "ManagedObject", "index": 1234 }.
    /// </summary>
    [Serializable]
    public struct MemoryNodeId : IEquatable<MemoryNodeId>
    {
        /// <summary>The node kind (maps to a specific snapshot data table).</summary>
        public MemoryNodeKind Kind;

        /// <summary>
        /// Zero-based index into the relevant snapshot table.
        /// For UnityObject / NativeObject: NativeObjects table index.
        /// For ManagedObject: ManagedObjects (crawled heap) index.
        /// For NativeAllocation: NativeAllocations table index.
        /// For GCHandle: GCHandles table index.
        /// For StaticField: TypeDescriptions static field index.
        /// For NativeRoot: NativeRootReferences table index.
        /// </summary>
        public long Index;

        public MemoryNodeId(MemoryNodeKind kind, long index)
        {
            Kind = kind;
            Index = index;
        }

        public bool Equals(MemoryNodeId other) => Kind == other.Kind && Index == other.Index;
        public override bool Equals(object obj) => obj is MemoryNodeId other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Kind, Index);
        public override string ToString() => $"{Kind}:{Index}";

        /// <summary>Parse from "Kind:Index" string produced by ToString().</summary>
        public static bool TryParse(string value, out MemoryNodeId result)
        {
            result = default;
            if (string.IsNullOrEmpty(value)) return false;
            int sep = value.LastIndexOf(':');
            if (sep < 0) return false;
            if (!Enum.TryParse<MemoryNodeKind>(value.Substring(0, sep), out var kind)) return false;
            if (!long.TryParse(value.Substring(sep + 1), out var index)) return false;
            result = new MemoryNodeId(kind, index);
            return true;
        }
    }

    /// <summary>
    /// Classifies the type of memory graph node a <see cref="MemoryNodeId"/> refers to.
    /// </summary>
    public enum MemoryNodeKind
    {
        /// <summary>A native Unity object (Component, Texture2D, Mesh, etc.).</summary>
        UnityObject = 0,

        /// <summary>A managed .NET heap object crawled from the GC heap.</summary>
        ManagedObject = 1,

        /// <summary>A native C++ object (non-Unity type, e.g. RenderBuffer, gfx resource).</summary>
        NativeObject = 2,

        /// <summary>A native heap allocation (anonymous, below object level).</summary>
        NativeAllocation = 3,

        /// <summary>A GC handle root reference (graph-only; limited details).</summary>
        GCHandle = 4,

        /// <summary>A static field root (graph-only; limited details).</summary>
        StaticField = 5,

        /// <summary>A native root reference (graph-only; limited details).</summary>
        NativeRoot = 6
    }
}
