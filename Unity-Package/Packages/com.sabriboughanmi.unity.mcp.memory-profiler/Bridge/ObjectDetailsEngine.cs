using System;
using System.Collections.Generic;
using Unity.MemoryProfiler.Editor;
using Unity.MemoryProfiler.Editor.Format.QueriedSnapshot;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    [Serializable]
    public class ObjectDetailsDto
    {
        public string NodeId;
        public string NodeKind;
        public string Name;
        public string Type;
        public string Namespace;
        public string Assembly;
        public string Address;
        public string InstanceId;
        public ulong NativeSize;
        public ulong ManagedSize;
        public ulong GraphicsSize;
        public ulong TotalSize;
        public int ArrayLength;
        public int StringLength;
        public string AssetPath;
        public string Scene;
        public string PersistenceState;
        public string ConnectedNodeId;
        public int IncomingReferenceCount;
        public int OutgoingReferenceCount;
        public bool RootStatus;
        public List<string> CapabilityFlags;
    }

    [Serializable]
    public struct ReferencesResultDto
    {
        public int TotalCount;
        public int ReturnedCount;
        public int Offset;
        public List<ReferenceRowDto> Rows;
    }

    [Serializable]
    public struct ReferenceRowDto
    {
        public string SourceNodeId;
        public string TargetNodeId;
        public string SourceKind;
        public string TargetKind;
        public string SourceName;
        public string TargetName;
        public string SourceType;
        public string TargetType;
        public string Direction;
        public string ReferenceKind;
        public string FieldName;
        public long ArrayIndex;
        public string Extra;
    }

    public static class ObjectDetailsEngine
    {
        internal static MemoryNodeId ToMemoryNodeId(CachedSnapshot cs, CachedSnapshot.SourceIndex sourceIndex)
        {
            if (!sourceIndex.Valid)
                return default;

            switch (sourceIndex.Id)
            {
                case CachedSnapshot.SourceIndex.SourceId.NativeObject:
                    // Distinguish UnityObject (has managed counterpart) from NativeObject
                    if (sourceIndex.Index >= 0 && sourceIndex.Index < cs.NativeObjects.Count)
                    {
                        int managedIdx = cs.NativeObjects.ManagedObjectIndex[sourceIndex.Index];
                        if (managedIdx >= 0)
                            return new MemoryNodeId(MemoryNodeKind.UnityObject, sourceIndex.Index);
                    }
                    return new MemoryNodeId(MemoryNodeKind.NativeObject, sourceIndex.Index);

                case CachedSnapshot.SourceIndex.SourceId.ManagedObject:
                    return new MemoryNodeId(MemoryNodeKind.ManagedObject, sourceIndex.Index);

                case CachedSnapshot.SourceIndex.SourceId.NativeAllocation:
                    return new MemoryNodeId(MemoryNodeKind.NativeAllocation, sourceIndex.Index);

                case CachedSnapshot.SourceIndex.SourceId.GCHandleIndex:
                    return new MemoryNodeId(MemoryNodeKind.GCHandle, sourceIndex.Index);

                case CachedSnapshot.SourceIndex.SourceId.NativeRootReference:
                    return new MemoryNodeId(MemoryNodeKind.NativeRoot, sourceIndex.Index);

                case CachedSnapshot.SourceIndex.SourceId.ManagedType:
                    return new MemoryNodeId(MemoryNodeKind.StaticField, sourceIndex.Index);

                default:
                    return new MemoryNodeId(MemoryNodeKind.NativeObject, sourceIndex.Index);
            }
        }

        internal static CachedSnapshot.SourceIndex ToSourceIndex(CachedSnapshot cs, MemoryNodeId nodeId)
        {
            switch (nodeId.Kind)
            {
                case MemoryNodeKind.UnityObject:
                case MemoryNodeKind.NativeObject:
                    return new CachedSnapshot.SourceIndex(CachedSnapshot.SourceIndex.SourceId.NativeObject, nodeId.Index);
                case MemoryNodeKind.ManagedObject:
                    return new CachedSnapshot.SourceIndex(CachedSnapshot.SourceIndex.SourceId.ManagedObject, nodeId.Index);
                case MemoryNodeKind.NativeAllocation:
                    return new CachedSnapshot.SourceIndex(CachedSnapshot.SourceIndex.SourceId.NativeAllocation, nodeId.Index);
                case MemoryNodeKind.GCHandle:
                    return new CachedSnapshot.SourceIndex(CachedSnapshot.SourceIndex.SourceId.GCHandleIndex, nodeId.Index);
                case MemoryNodeKind.StaticField:
                    return new CachedSnapshot.SourceIndex(CachedSnapshot.SourceIndex.SourceId.ManagedType, nodeId.Index);
                case MemoryNodeKind.NativeRoot:
                    return new CachedSnapshot.SourceIndex(CachedSnapshot.SourceIndex.SourceId.NativeRootReference, nodeId.Index);
                default:
                    return default;
            }
        }

        internal static void GetSourceIndexNameAndType(CachedSnapshot cs, CachedSnapshot.SourceIndex sourceIndex, out string name, out string type, out string ns, out string asmName)
        {
            name = null;
            type = null;
            ns = null;
            asmName = null;

            if (!sourceIndex.Valid) return;

            switch (sourceIndex.Id)
            {
                case CachedSnapshot.SourceIndex.SourceId.NativeObject:
                    if (sourceIndex.Index >= 0 && sourceIndex.Index < cs.NativeObjects.Count)
                    {
                        name = cs.NativeObjects.ObjectName[sourceIndex.Index];
                        int typeIdx = cs.NativeObjects.NativeTypeArrayIndex[sourceIndex.Index];
                        type = (typeIdx >= 0 && typeIdx < cs.NativeTypes.Count) ? cs.NativeTypes.TypeName[typeIdx] : "<unknown>";
                        if (string.IsNullOrEmpty(name)) name = $"<{type}>";
                        asmName = "UnityEngine";
                        ParseNamespace(type, out ns, out type);
                    }
                    break;

                case CachedSnapshot.SourceIndex.SourceId.ManagedObject:
                    if (sourceIndex.Index >= 0 && sourceIndex.Index < cs.CrawledData.ManagedObjects.Count)
                    {
                        var mObj = cs.CrawledData.ManagedObjects[(int)sourceIndex.Index];
                        int mTypeIdx = mObj.ITypeDescription;
                        string fullType = (mTypeIdx >= 0 && mTypeIdx < cs.TypeDescriptions.Count) ? cs.TypeDescriptions.TypeDescriptionName[mTypeIdx] : "<unknown>";
                        asmName = (mTypeIdx >= 0 && mTypeIdx < cs.TypeDescriptions.Count) ? cs.TypeDescriptions.Assembly[mTypeIdx] : null;
                        ParseNamespace(fullType, out ns, out type);
                        name = fullType;
                    }
                    break;

                case CachedSnapshot.SourceIndex.SourceId.NativeAllocation:
                    name = cs.NativeAllocations.ProduceAllocationNameForAllocation(cs, (int)sourceIndex.Index);
                    type = "NativeAllocation";
                    break;

                case CachedSnapshot.SourceIndex.SourceId.GCHandleIndex:
                    name = $"GCHandle {sourceIndex.Index}";
                    type = "GCHandle";
                    break;

                case CachedSnapshot.SourceIndex.SourceId.NativeRootReference:
                    if (sourceIndex.Index >= 0 && sourceIndex.Index < cs.NativeRootReferences.Count)
                    {
                        name = cs.NativeRootReferences.ObjectName[sourceIndex.Index];
                    }
                    type = "NativeRoot";
                    break;

                case CachedSnapshot.SourceIndex.SourceId.ManagedType:
                    string typeDesc = (sourceIndex.Index >= 0 && sourceIndex.Index < cs.TypeDescriptions.Count) ? cs.TypeDescriptions.TypeDescriptionName[sourceIndex.Index] : "<unknown>";
                    name = $"Static Fields of {typeDesc}";
                    type = "StaticField";
                    break;

                default:
                    name = sourceIndex.ToString();
                    type = sourceIndex.Id.ToString();
                    break;
            }
        }

        private static void ParseNamespace(string fullType, out string ns, out string type)
        {
            if (string.IsNullOrEmpty(fullType))
            {
                ns = null;
                type = null;
                return;
            }

            int lastDot = fullType.LastIndexOf('.');
            if (lastDot >= 0)
            {
                ns = fullType.Substring(0, lastDot);
                type = fullType.Substring(lastDot + 1);
            }
            else
            {
                ns = null;
                type = fullType;
            }
        }

        public static ObjectDetailsDto GetObjectDetails(string sessionId, string nodeIdStr)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            if (session == null)
                throw new KeyNotFoundException($"Session '{sessionId}' not found.");

            var cs = session.Snapshot;

            if (!MemoryNodeId.TryParse(nodeIdStr, out var nodeId))
                throw new ArgumentException($"Invalid nodeId format: '{nodeIdStr}'");

            // Bounds check based on the kind
            ValidateNodeIdBounds(cs, nodeId);

            var sourceIndex = ToSourceIndex(cs, nodeId);
            var dto = new ObjectDetailsDto
            {
                NodeId = nodeIdStr,
                NodeKind = nodeId.Kind.ToString(),
                CapabilityFlags = new List<string> { "details" }
            };

            // Get basic Name/Type/Namespace/Assembly
            GetSourceIndexNameAndType(cs, sourceIndex, out dto.Name, out dto.Type, out dto.Namespace, out dto.Assembly);

            // Set address if available
            if (sourceIndex.Id == CachedSnapshot.SourceIndex.SourceId.NativeObject && nodeId.Index < cs.NativeObjects.Count)
            {
                dto.Address = $"0x{cs.NativeObjects.NativeObjectAddress[nodeId.Index]:X}";
                dto.NativeSize = cs.NativeObjects.Size[nodeId.Index];
                dto.TotalSize = dto.NativeSize;

                ulong instId = (ulong)cs.NativeObjects.InstanceId[nodeId.Index];
                dto.InstanceId = instId.ToString();

                int managedIdx = cs.NativeObjects.ManagedObjectIndex[nodeId.Index];
                if (managedIdx >= 0)
                {
                    dto.ConnectedNodeId = new MemoryNodeId(MemoryNodeKind.ManagedObject, managedIdx).ToString();
                    dto.ManagedSize = (ulong)cs.CrawledData.ManagedObjects[managedIdx].Size;
                    dto.TotalSize += dto.ManagedSize;
                }

                // Call ObjectData to get AssetPath/Scene
                var objData = ObjectData.FromSourceLink(cs, sourceIndex);
                if (objData.IsValid)
                {
                    dto.AssetPath = objData.GetAssetPath(cs);
                }
            }
            else if (sourceIndex.Id == CachedSnapshot.SourceIndex.SourceId.ManagedObject && nodeId.Index < cs.CrawledData.ManagedObjects.Count)
            {
                var mObj = cs.CrawledData.ManagedObjects[(int)nodeId.Index];
                dto.Address = $"0x{mObj.PtrObject:X}";
                dto.ManagedSize = (ulong)mObj.Size;
                dto.TotalSize = dto.ManagedSize;

                if (mObj.NativeObjectIndex >= 0)
                {
                    dto.ConnectedNodeId = new MemoryNodeId(MemoryNodeKind.UnityObject, mObj.NativeObjectIndex).ToString();
                    dto.NativeSize = cs.NativeObjects.Size[mObj.NativeObjectIndex];
                    dto.TotalSize += dto.NativeSize;
                }

                // Check string/array lengths safely if it is a string or array type
                var objData = ObjectData.FromSourceLink(cs, sourceIndex);
                if (objData.IsValid)
                {
                    var ai = objData.GetArrayInfo(cs);
                    if (ai.Rank != null && ai.Rank.Length > 0)
                    {
                        dto.ArrayLength = ai.Length;
                    }
                    // For string, string length is the second field or can be checked via TypeDescriptionName
                    if (dto.Namespace == "System" && dto.Type == "String")
                    {
                        // Safely retrieve string length
                        dto.StringLength = (int)((mObj.Size - 26) / 2); // basic string size overhead subtraction fallback
                        if (dto.StringLength < 0) dto.StringLength = 0;
                    }
                }
            }
            else if (sourceIndex.Id == CachedSnapshot.SourceIndex.SourceId.NativeAllocation && nodeId.Index < cs.NativeAllocations.Count)
            {
                dto.Address = $"0x{cs.NativeAllocations.Address[nodeId.Index]:X}";
                dto.NativeSize = cs.NativeAllocations.Size[nodeId.Index];
                dto.TotalSize = dto.NativeSize;
            }
            else
            {
                // Graph-only kinds (GCHandle, StaticField, NativeRoot)
                dto.RootStatus = true;
            }

            // Retrieve incoming and outgoing reference counts
            if (sourceIndex.Valid)
            {
                var inc = new List<ObjectData>();
                var incSeen = new HashSet<CachedSnapshot.SourceIndex>();
                ObjectConnection.GetAllReferencingObjects(cs, sourceIndex, inc, incSeen, ObjectConnection.UnityObjectReferencesSearchMode.TreatAsOneObject, false);
                dto.IncomingReferenceCount = inc.Count;

                var outg = new List<ObjectData>();
                var outgSeen = new HashSet<CachedSnapshot.SourceIndex>();
                ObjectConnection.GetAllReferencedObjects(cs, sourceIndex, outg, true, true, outgSeen);
                dto.OutgoingReferenceCount = outg.Count;

                // Root check
                if (cs.RootAndImpactInfo != null && cs.RootAndImpactInfo.SuccessfullyBuilt)
                {
                    long groupIdx = cs.RootAndImpactInfo.SourceIndexToRootAndImpactInfo.SourceIndexToRootAndImpactGroupIndex(sourceIndex);
                    if (groupIdx >= 0)
                    {
                        var info = SourceIndexToRootAndImpactInfoMapper.GetNestedElement(cs.RootAndImpactInfo.ShortestPathInfo, sourceIndex);
                        dto.RootStatus = (info.Depth == 0 || info.Parent.Id == CachedSnapshot.SourceIndex.SourceId.None);
                    }
                }
            }

            return dto;
        }

        internal static void ValidateNodeIdBounds(CachedSnapshot cs, MemoryNodeId nodeId)
        {
            switch (nodeId.Kind)
            {
                case MemoryNodeKind.UnityObject:
                case MemoryNodeKind.NativeObject:
                    if (nodeId.Index < 0 || nodeId.Index >= cs.NativeObjects.Count)
                        throw new ArgumentOutOfRangeException($"Node index {nodeId.Index} is out of bounds for NativeObjects (Count: {cs.NativeObjects.Count})");
                    break;
                case MemoryNodeKind.ManagedObject:
                    if (nodeId.Index < 0 || nodeId.Index >= cs.CrawledData.ManagedObjects.Count)
                        throw new ArgumentOutOfRangeException($"Node index {nodeId.Index} is out of bounds for ManagedObjects (Count: {cs.CrawledData.ManagedObjects.Count})");
                    break;
                case MemoryNodeKind.NativeAllocation:
                    if (nodeId.Index < 0 || nodeId.Index >= cs.NativeAllocations.Count)
                        throw new ArgumentOutOfRangeException($"Node index {nodeId.Index} is out of bounds for NativeAllocations (Count: {cs.NativeAllocations.Count})");
                    break;
                case MemoryNodeKind.GCHandle:
                    if (nodeId.Index < 0 || nodeId.Index >= cs.GcHandles.Count)
                        throw new ArgumentOutOfRangeException($"Node index {nodeId.Index} is out of bounds for GcHandles (Count: {cs.GcHandles.Count})");
                    break;
                case MemoryNodeKind.StaticField:
                    if (nodeId.Index < 0 || nodeId.Index >= cs.TypeDescriptions.Count)
                        throw new ArgumentOutOfRangeException($"Node index {nodeId.Index} is out of bounds for TypeDescriptions (Count: {cs.TypeDescriptions.Count})");
                    break;
                case MemoryNodeKind.NativeRoot:
                    if (nodeId.Index < 0 || nodeId.Index >= cs.NativeRootReferences.Count)
                        throw new ArgumentOutOfRangeException($"Node index {nodeId.Index} is out of bounds for NativeRootReferences (Count: {cs.NativeRootReferences.Count})");
                    break;
                default:
                    throw new ArgumentException($"Unsupported node kind: '{nodeId.Kind}'");
            }
        }

        public static ReferencesResultDto GetReferences(string sessionId, string nodeIdStr, string direction, string search, string sourceKindFilter, string targetKindFilter, string refKindFilter, int offset, int limit, bool collapseDuplicates)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            if (session == null)
                throw new KeyNotFoundException($"Session '{sessionId}' not found.");

            var cs = session.Snapshot;

            if (!MemoryNodeId.TryParse(nodeIdStr, out var nodeId))
                throw new ArgumentException($"Invalid nodeId format: '{nodeIdStr}'");

            ValidateNodeIdBounds(cs, nodeId);

            var sourceIndex = ToSourceIndex(cs, nodeId);
            var rawList = new List<ObjectData>();
            var seen = new HashSet<CachedSnapshot.SourceIndex>();

            bool isIncoming = direction.Equals("incoming", StringComparison.OrdinalIgnoreCase);

            if (isIncoming)
            {
                ObjectConnection.GetAllReferencingObjects(cs, sourceIndex, rawList, seen, ObjectConnection.UnityObjectReferencesSearchMode.TreatAsOneObject, false);
            }
            else
            {
                ObjectConnection.GetAllReferencedObjects(cs, sourceIndex, rawList, true, true, seen);
            }

            var processedRows = new List<ReferenceRowDto>();
            var collapsedKeys = new HashSet<string>();

            foreach (var item in rawList)
            {
                var itemSourceIndex = item.GetSourceLink(cs);
                if (!itemSourceIndex.Valid) continue;

                var itemNodeId = ToMemoryNodeId(cs, itemSourceIndex);

                string srcId = isIncoming ? itemNodeId.ToString() : nodeIdStr;
                string dstId = isIncoming ? nodeIdStr : itemNodeId.ToString();

                string srcKind = isIncoming ? itemNodeId.Kind.ToString() : nodeId.Kind.ToString();
                string dstKind = isIncoming ? nodeId.Kind.ToString() : itemNodeId.Kind.ToString();

                GetSourceIndexNameAndType(cs, itemSourceIndex, out string itemName, out string itemType, out _, out _);

                string srcName = isIncoming ? itemName : "";
                string dstName = isIncoming ? "" : itemName;

                string srcType = isIncoming ? itemType : "";
                string dstType = isIncoming ? "" : itemType;

                if (!isIncoming)
                {
                    GetSourceIndexNameAndType(cs, sourceIndex, out srcName, out srcType, out _, out _);
                }
                else
                {
                    GetSourceIndexNameAndType(cs, sourceIndex, out dstName, out dstType, out _, out _);
                }

                string refKind = item.IsField() ? "Field" : item.IsArrayItem() ? "ArrayElement" : "Connection";
                string fieldName = item.IsField() ? item.GetFieldName(cs, false) : null;
                long arrayIdx = item.IsArrayItem() ? item.arrayIndex : -1;

                // Search filter (match names or types)
                if (!string.IsNullOrEmpty(search))
                {
                    bool match = (srcName != null && srcName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                                 (dstName != null && dstName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                                 (srcType != null && srcType.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                                 (dstType != null && dstType.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                                 (fieldName != null && fieldName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!match) continue;
                }

                // Kind filters
                if (!string.IsNullOrEmpty(sourceKindFilter) && !srcKind.Equals(sourceKindFilter, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(targetKindFilter) && !dstKind.Equals(targetKindFilter, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(refKindFilter) && !refKind.Equals(refKindFilter, StringComparison.OrdinalIgnoreCase)) continue;

                if (collapseDuplicates)
                {
                    string collapseKey = $"{srcId}->{dstId}:{refKind}:{fieldName}:{arrayIdx}";
                    if (!collapsedKeys.Add(collapseKey))
                        continue;
                }

                processedRows.Add(new ReferenceRowDto
                {
                    SourceNodeId = srcId,
                    TargetNodeId = dstId,
                    SourceKind = srcKind,
                    TargetKind = dstKind,
                    SourceName = srcName,
                    TargetName = dstName,
                    SourceType = srcType,
                    TargetType = dstType,
                    Direction = direction,
                    ReferenceKind = refKind,
                    FieldName = fieldName,
                    ArrayIndex = arrayIdx
                });
            }

            // Deterministic sort by SourceNodeId, then TargetNodeId, then FieldName/ArrayIndex
            processedRows.Sort((a, b) =>
            {
                int cmp = string.Compare(a.SourceNodeId, b.SourceNodeId, StringComparison.Ordinal);
                if (cmp != 0) return cmp;
                cmp = string.Compare(a.TargetNodeId, b.TargetNodeId, StringComparison.Ordinal);
                if (cmp != 0) return cmp;
                cmp = string.Compare(a.FieldName ?? "", b.FieldName ?? "", StringComparison.Ordinal);
                if (cmp != 0) return cmp;
                return a.ArrayIndex.CompareTo(b.ArrayIndex);
            });

            int total = processedRows.Count;
            int returnCount = Math.Min(limit, Math.Max(0, total - offset));
            var pagedRows = new List<ReferenceRowDto>();
            if (returnCount > 0 && offset < total)
            {
                pagedRows = processedRows.GetRange(offset, returnCount);
            }

            return new ReferencesResultDto
            {
                TotalCount = total,
                ReturnedCount = returnCount,
                Offset = offset,
                Rows = pagedRows
            };
        }

        public static int GetNativeAllocationCount(string sessionId)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            return session != null ? (int)session.Snapshot.NativeAllocations.Count : 0;
        }

        public static int GetGCHandleCount(string sessionId)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            return session != null ? (int)session.Snapshot.GcHandles.Count : 0;
        }
    }
}
