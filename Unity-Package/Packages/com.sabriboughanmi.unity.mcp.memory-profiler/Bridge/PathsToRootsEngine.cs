using System;
using System.Collections.Generic;
using Unity.MemoryProfiler.Editor;
using Unity.MemoryProfiler.Editor.Format.QueriedSnapshot;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    [Serializable]
    public class PathsToRootsResultDto
    {
        public string TargetNodeId;
        public List<PathDto> Paths;
        public int PathCount;
        public int VisitedNodeCount;
        public int MaxDepthReached;
        public bool Truncated;
        public string TruncationReason;
        public bool NoRepresentedRoot;
        public List<string> Warnings;
    }

    [Serializable]
    public class PathDto
    {
        public List<PathNodeDto> Nodes;
    }

    [Serializable]
    public class PathNodeDto
    {
        public string NodeId;
        public string Name;
        public string Type;
        public string Kind;
        public string Address;
    }

    public static class PathsToRootsEngine
    {
        private class BFSPath
        {
            public CachedSnapshot.SourceIndex Current;
            public BFSPath Parent;
            public int Length;
        }

        public static PathsToRootsResultDto GetPathsToRoots(string sessionId, string nodeIdStr, int maxDepth, int maxPaths, int maxVisitedNodes)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            if (session == null)
                throw new KeyNotFoundException($"Session '{sessionId}' not found.");

            var cs = session.Snapshot;

            if (!MemoryNodeId.TryParse(nodeIdStr, out var nodeId))
                throw new ArgumentException($"Invalid nodeId format: '{nodeIdStr}'");

            ObjectDetailsEngine.ValidateNodeIdBounds(cs, nodeId);

            var targetIndex = ObjectDetailsEngine.ToSourceIndex(cs, nodeId);

            // Safe upper bounds
            maxDepth = Math.Min(64, Math.Max(1, maxDepth <= 0 ? 16 : maxDepth));
            maxPaths = Math.Min(20, Math.Max(1, maxPaths <= 0 ? 5 : maxPaths));
            maxVisitedNodes = Math.Min(100000, Math.Max(100, maxVisitedNodes <= 0 ? 50000 : maxVisitedNodes));

            var result = new PathsToRootsResultDto
            {
                TargetNodeId = nodeIdStr,
                Paths = new List<PathDto>(),
                Warnings = new List<string>()
            };

            // Check if connection data is available
            if (cs.RootAndImpactInfo == null || !cs.RootAndImpactInfo.SuccessfullyBuilt)
            {
                result.NoRepresentedRoot = true;
                result.Warnings.Add("Connection or root information was not successfully built in this snapshot.");
                return result;
            }

            // Case 1: The selected node is already a root
            if (IsRootNode(cs, targetIndex))
            {
                var pathNodes = new List<PathNodeDto> { CreatePathNodeDto(cs, targetIndex) };
                result.Paths.Add(new PathDto { Nodes = pathNodes });
                result.PathCount = 1;
                result.VisitedNodeCount = 1;
                return result;
            }

            // BFS Queue
            var queue = new Queue<BFSPath>();
            var visited = new HashSet<CachedSnapshot.SourceIndex>();

            queue.Enqueue(new BFSPath { Current = targetIndex, Parent = null, Length = 0 });
            visited.Add(targetIndex);

            int maxDepthReached = 0;
            bool limitReached = false;

            while (queue.Count > 0)
            {
                var currentPath = queue.Dequeue();

                if (currentPath.Length > maxDepthReached)
                {
                    maxDepthReached = currentPath.Length;
                }

                if (currentPath.Length >= maxDepth)
                {
                    result.Truncated = true;
                    result.TruncationReason = "Max depth reached.";
                    limitReached = true;
                    break;
                }

                // Check if current is a root
                if (IsRootNode(cs, currentPath.Current))
                {
                    // Reconstruct path
                    var pathDto = ReconstructPath(cs, currentPath);
                    result.Paths.Add(pathDto);

                    if (result.Paths.Count >= maxPaths)
                    {
                        result.Truncated = true;
                        result.TruncationReason = "Max paths count reached.";
                        limitReached = true;
                        break;
                    }
                    continue; // Do not expand root further back
                }

                if (visited.Count >= maxVisitedNodes)
                {
                    result.Truncated = true;
                    result.TruncationReason = "Max visited nodes count reached.";
                    limitReached = true;
                    break;
                }

                // Expand incoming reference edges
                var incoming = new List<ObjectData>();
                var incomingSeen = new HashSet<CachedSnapshot.SourceIndex>();
                ObjectConnection.GetAllReferencingObjects(cs, currentPath.Current, incoming, incomingSeen, ObjectConnection.UnityObjectReferencesSearchMode.TreatAsOneObject, false);

                foreach (var refObj in incoming)
                {
                    var srcIdx = refObj.GetSourceLink(cs);
                    if (srcIdx.Valid && !visited.Contains(srcIdx))
                    {
                        visited.Add(srcIdx);
                        queue.Enqueue(new BFSPath { Current = srcIdx, Parent = currentPath, Length = currentPath.Length + 1 });
                    }
                }
            }

            result.PathCount = result.Paths.Count;
            result.VisitedNodeCount = visited.Count;
            result.MaxDepthReached = maxDepthReached;

            if (result.Paths.Count == 0 && !limitReached)
            {
                result.NoRepresentedRoot = true;
            }

            return result;
        }

        private static bool IsRootNode(CachedSnapshot cs, CachedSnapshot.SourceIndex sourceIndex)
        {
            if (sourceIndex.Id == CachedSnapshot.SourceIndex.SourceId.GCHandleIndex ||
                sourceIndex.Id == CachedSnapshot.SourceIndex.SourceId.NativeRootReference ||
                sourceIndex.Id == CachedSnapshot.SourceIndex.SourceId.ManagedType)
            {
                return true;
            }

            long groupIdx = cs.RootAndImpactInfo.SourceIndexToRootAndImpactInfo.SourceIndexToRootAndImpactGroupIndex(sourceIndex);
            if (groupIdx >= 0)
            {
                var info = SourceIndexToRootAndImpactInfoMapper.GetNestedElement(cs.RootAndImpactInfo.ShortestPathInfo, sourceIndex);
                if (info.Depth == 0 || info.Parent.Id == CachedSnapshot.SourceIndex.SourceId.None)
                {
                    return true;
                }
            }

            return false;
        }

        private static PathDto ReconstructPath(CachedSnapshot cs, BFSPath leaf)
        {
            var nodes = new List<PathNodeDto>();
            var curr = leaf;
            while (curr != null)
            {
                nodes.Add(CreatePathNodeDto(cs, curr.Current));
                curr = curr.Parent;
            }
            // Walking Parent pointers from root leaf back to target already yields root -> target order, so do not reverse.
            return new PathDto { Nodes = nodes };
        }

        private static PathNodeDto CreatePathNodeDto(CachedSnapshot cs, CachedSnapshot.SourceIndex index)
        {
            var node = new PathNodeDto
            {
                NodeId = ObjectDetailsEngine.ToMemoryNodeId(cs, index).ToString()
            };

            ObjectDetailsEngine.GetSourceIndexNameAndType(cs, index, out node.Name, out node.Type, out _, out _);
            node.Kind = index.Id.ToString();

            if (index.Id == CachedSnapshot.SourceIndex.SourceId.NativeObject && index.Index < cs.NativeObjects.Count)
            {
                node.Address = $"0x{cs.NativeObjects.NativeObjectAddress[index.Index]:X}";
            }
            else if (index.Id == CachedSnapshot.SourceIndex.SourceId.ManagedObject && index.Index < cs.CrawledData.ManagedObjects.Count)
            {
                node.Address = $"0x{cs.CrawledData.ManagedObjects[(int)index.Index].PtrObject:X}";
            }
            else if (index.Id == CachedSnapshot.SourceIndex.SourceId.NativeAllocation && index.Index < cs.NativeAllocations.Count)
            {
                node.Address = $"0x{cs.NativeAllocations.Address[index.Index]:X}";
            }

            return node;
        }
    }
}
