using System;
using System.Collections.Generic;
using Unity.MemoryProfiler.Editor;
using UnityEngine;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public static class SnapshotQueryEngine
    {
        const int k_MaxLimit = 500;
        const int k_DefaultLimit = 50;

        // ──────────────────────────────────────────────────────────────────────
        // Helpers
        // ──────────────────────────────────────────────────────────────────────

        static int ClampLimit(int limit) =>
            limit <= 0 ? k_DefaultLimit : Math.Min(limit, k_MaxLimit);

        static bool MatchesFilter(string name, in QueryParams p)
        {
            if (!string.IsNullOrEmpty(p.ExactName))
                return string.Equals(name, p.ExactName, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(p.Search))
                return name != null && name.IndexOf(p.Search, StringComparison.OrdinalIgnoreCase) >= 0;
            return true;
        }

        static bool InSizeRange(ulong size, in QueryParams p)
        {
            if (p.PositiveOnly && size == 0) return false;
            if (p.MinBytes > 0 && size < p.MinBytes) return false;
            if (p.MaxBytes > 0 && size > p.MaxBytes) return false;
            return true;
        }

        static int CompareRows(QueryRowDto a, QueryRowDto b, string field, bool asc)
        {
            int cmp = field switch
            {
                "size" => a.Size.CompareTo(b.Size),
                "count" => a.Count.CompareTo(b.Count),
                "address" => string.Compare(a.Address, b.Address, StringComparison.Ordinal),
                _ => string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.OrdinalIgnoreCase)
            };
            return asc ? cmp : -cmp;
        }

        static QueryResultDto BuildResult(List<QueryRowDto> allRows, in QueryParams p, int limit)
        {
            bool asc = string.IsNullOrEmpty(p.SortDirection) ||
                       !p.SortDirection.StartsWith("desc", StringComparison.OrdinalIgnoreCase);
            string field = p.SortField?.ToLowerInvariant() ?? "name";
            allRows.Sort((a, b) => CompareRows(a, b, field, asc));

            int total = allRows.Count;
            int offset = Math.Max(0, p.Offset);
            var page = new List<QueryRowDto>();
            for (int i = offset; i < total && page.Count < limit; i++)
                page.Add(allRows[i]);

            return new QueryResultDto
            {
                TotalCount = total,
                ReturnedCount = page.Count,
                Offset = offset,
                Rows = page
            };
        }

        static CachedSnapshot GetReadySnapshot(string sessionId)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            if (session == null) throw new KeyNotFoundException($"Session '{sessionId}' not found.");
            return session.Snapshot;
        }

        // ──────────────────────────────────────────────────────────────────────
        // summary – delegates to AllMemorySummaryModelBuilder, wrapper for query
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QuerySummary(string sessionId, QueryParams p)
        {
            var rows = SnapshotSessionManager.GetBasicSummary(sessionId);
            int limit = ClampLimit(p.Limit);
            var allRows = new List<QueryRowDto>(rows.Count);
            foreach (var r in rows)
            {
                if (!MatchesFilter(r.Name, p)) continue;
                if (!InSizeRange(r.Committed, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = r.Name,
                    Size = r.Committed,
                    Count = r.Count,
                    Address = null,
                    Assembly = null,
                    Extra = $"Resident:{r.Resident}"
                });
            }
            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-memory-labels
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeMemoryLabels(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var labels = cs.NativeMemoryLabels;
            int limit = ClampLimit(p.Limit);
            var allRows = new List<QueryRowDto>((int)labels.Count);

            for (int i = 0; i < labels.Count; i++)
            {
                string name = labels.MemoryLabelName[i];
                ulong size = labels.MemoryLabelSizes.Count > 0 ? labels.MemoryLabelSizes[i] : 0ul;
                if (!MatchesFilter(name, p)) continue;
                if (!InSizeRange(size, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = size,
                    Count = i,
                    Address = null,
                    Assembly = null,
                    Extra = null
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-allocations
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeAllocations(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var allocs = cs.NativeAllocations;
            int limit = ClampLimit(p.Limit);

            // Collect all matching rows
            var allRows = new List<QueryRowDto>();
            for (long i = 0; i < allocs.Count; i++)
            {
                ulong addr = allocs.Address[i];
                ulong size = allocs.Size[i];
                string name = allocs.ProduceAllocationNameForAllocation(cs, i);
                if (!MatchesFilter(name, p)) continue;
                if (!InSizeRange(size, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = size,
                    Count = i,
                    Address = $"0x{addr:X}",
                    Assembly = null,
                    Extra = $"OverheadSize:{allocs.OverheadSize[i]}"
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-types
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeTypes(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var nativeTypes = cs.NativeTypes;
            var nativeObjects = cs.NativeObjects;
            int limit = ClampLimit(p.Limit);

            // Aggregate sizes per native type
            var sizePerType = new ulong[nativeTypes.Count];
            var countPerType = new long[nativeTypes.Count];
            for (long i = 0; i < nativeObjects.Count; i++)
            {
                int typeIdx = nativeObjects.NativeTypeArrayIndex[i];
                if (typeIdx >= 0 && typeIdx < nativeTypes.Count)
                {
                    sizePerType[typeIdx] += nativeObjects.Size[i];
                    countPerType[typeIdx]++;
                }
            }

            var allRows = new List<QueryRowDto>((int)nativeTypes.Count);
            for (int i = 0; i < nativeTypes.Count; i++)
            {
                string name = nativeTypes.TypeName[i];
                ulong size = sizePerType[i];
                long count = countPerType[i];
                if (!MatchesFilter(name, p)) continue;
                if (!InSizeRange(size, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = size,
                    Count = count,
                    Address = null,
                    Assembly = null,
                    Extra = $"TypeIndex:{i}"
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-regions
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeRegions(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var regions = cs.NativeMemoryRegions;
            int limit = ClampLimit(p.Limit);

            var allRows = new List<QueryRowDto>((int)regions.Count);
            for (int i = 0; i < regions.Count; i++)
            {
                string name = regions.MemoryRegionName[i];
                ulong size = regions.AddressSize[i];
                ulong addr = regions.AddressBase[i];
                if (!MatchesFilter(name, p)) continue;
                if (!InSizeRange(size, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = size,
                    Count = regions.NumAllocations[i],
                    Address = $"0x{addr:X}",
                    Assembly = null,
                    Extra = $"FirstAllocIdx:{regions.FirstAllocationIndex[i]}"
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // managed-types
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryManagedTypes(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var types = cs.TypeDescriptions;
            int limit = ClampLimit(p.Limit);

            var allRows = new List<QueryRowDto>(types.Count);
            for (int i = 0; i < types.Count; i++)
            {
                string name = types.TypeDescriptionName[i];
                string asm = types.Assembly[i];
                int size = types.Size[i];
                ulong sz = size > 0 ? (ulong)size : 0;
                if (!MatchesFilter(name, p) && !MatchesFilter(asm, p)) continue;
                if (!InSizeRange(sz, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = sz,
                    Count = i,
                    Address = null,
                    Assembly = asm,
                    Extra = null
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // unity-object-types (aggregated by native type name)
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryUnityObjectTypes(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var nativeObjects = cs.NativeObjects;
            var nativeTypes = cs.NativeTypes;
            int limit = ClampLimit(p.Limit);

            // Aggregate all objects by type name
            var sizeByName = new Dictionary<string, ulong>(StringComparer.Ordinal);
            var countByName = new Dictionary<string, long>(StringComparer.Ordinal);

            for (long i = 0; i < nativeObjects.Count; i++)
            {
                int typeIdx = nativeObjects.NativeTypeArrayIndex[i];
                string typeName = (typeIdx >= 0 && typeIdx < nativeTypes.Count)
                    ? nativeTypes.TypeName[typeIdx]
                    : "<unknown>";

                ulong size = nativeObjects.Size[i];
                if (!sizeByName.ContainsKey(typeName))
                {
                    sizeByName[typeName] = 0;
                    countByName[typeName] = 0;
                }
                sizeByName[typeName] += size;
                countByName[typeName]++;
            }

            var allRows = new List<QueryRowDto>(sizeByName.Count);
            foreach (var kvp in sizeByName)
            {
                string name = kvp.Key;
                ulong size = kvp.Value;
                if (!MatchesFilter(name, p)) continue;
                if (!InSizeRange(size, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = size,
                    Count = countByName[name],
                    Address = null,
                    Assembly = null,
                    Extra = null
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-root-allocations (aggregated by area+object name)
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeRootAllocations(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var roots = cs.NativeRootReferences;
            var allocs = cs.NativeAllocations;
            int limit = ClampLimit(p.Limit);

            // Aggregate allocation sizes per root reference
            var sizeByRoot = new Dictionary<long, ulong>();
            var countByRoot = new Dictionary<long, long>();
            for (long i = 0; i < allocs.Count; i++)
            {
                long rootId = allocs.RootReferenceId[i];
                ulong size = allocs.Size[i];
                if (!sizeByRoot.ContainsKey(rootId)) { sizeByRoot[rootId] = 0; countByRoot[rootId] = 0; }
                sizeByRoot[rootId] += size;
                countByRoot[rootId]++;
            }

            var allRows = new List<QueryRowDto>();
            foreach (var kvp in sizeByRoot)
            {
                long rootId = kvp.Key;
                ulong size = kvp.Value;
                string name;
                string extra;
                if (rootId == 0)
                {
                    name = "<untracked>";
                    extra = "RootId:0";
                }
                else if (roots.IdToIndex.TryGetValue(rootId, out long rootIdx))
                {
                    string area = roots.AreaName[rootIdx];
                    string objName = roots.ObjectName[rootIdx];
                    name = string.IsNullOrEmpty(area) ? objName : $"{area}:{objName}";
                    extra = $"RootId:{rootId},AccumulatedSize:{roots.AccumulatedSize[rootIdx]}";
                }
                else
                {
                    name = $"<unknown-root:{rootId}>";
                    extra = $"RootId:{rootId}";
                }

                if (!MatchesFilter(name, p)) continue;
                if (!InSizeRange(size, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = size,
                    Count = countByRoot[rootId],
                    Address = null,
                    Assembly = null,
                    Extra = extra
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-allocation-sites (aggregated by memory label, grouped by site)
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeAllocationSites(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var sites = cs.NativeAllocationSites;
            var allocs = cs.NativeAllocations;
            var labels = cs.NativeMemoryLabels;
            var syms = cs.NativeCallstackSymbols;
            int limit = ClampLimit(p.Limit);

            if (sites.Count == 0 || allocs.Count == 0)
            {
                return new QueryResultDto
                {
                    TotalCount = 0,
                    ReturnedCount = 0,
                    Offset = p.Offset,
                    Rows = new List<QueryRowDto>()
                };
            }

            // 1. Resolve target memory label index
            int targetLabelIdx = -1;
            if (p.LabelIndex >= 0)
            {
                targetLabelIdx = p.LabelIndex;
            }
            else if (!string.IsNullOrEmpty(p.LabelName))
            {
                for (int i = 0; i < labels.Count; i++)
                {
                    if (string.Equals(labels.MemoryLabelName[i], p.LabelName, StringComparison.OrdinalIgnoreCase))
                    {
                        targetLabelIdx = i;
                        break;
                    }
                }
            }

            // 2. Filter native allocations to the resolved label, group by site ID, and sum sizes
            var sizePerSite = new Dictionary<ulong, ulong>();
            var countPerSite = new Dictionary<ulong, int>();

            for (long i = 0; i < allocs.Count; i++)
            {
                ulong siteId = allocs.AllocationSiteId.Count > 0 ? allocs.AllocationSiteId[i] : 0;
                if (siteId == 0) continue;

                // Check label of this site
                int siteLabelIdx = -1;
                if (sites.IdToIndex.TryGetValue(siteId, out var siteIdx))
                {
                    siteLabelIdx = sites.MemoryLabelIndex[siteIdx];
                }

                // If label filter is active, exclude mismatching labels
                if (targetLabelIdx >= 0 && siteLabelIdx != targetLabelIdx)
                {
                    continue;
                }

                ulong size = allocs.Size[i];
                if (!sizePerSite.ContainsKey(siteId))
                {
                    sizePerSite[siteId] = 0;
                    countPerSite[siteId] = 0;
                }
                sizePerSite[siteId] += size;
                countPerSite[siteId]++;
            }

            var allRows = new List<QueryRowDto>();
            foreach (var kvp in sizePerSite)
            {
                ulong siteId = kvp.Key;
                ulong totalSize = kvp.Value;
                int count = countPerSite[siteId];

                if (!InSizeRange(totalSize, p)) continue;

                string siteLabelName = "<unlabeled>";
                string callStackStr = "";
                if (sites.IdToIndex.TryGetValue(siteId, out var siteIdx))
                {
                    int labelIdx = sites.MemoryLabelIndex[siteIdx];
                    if (labelIdx >= 0 && labelIdx < labels.Count)
                    {
                        siteLabelName = labels.MemoryLabelName[labelIdx];
                    }

                    // Resolve the complete call stack for this allocation site if available
                    var readableStack = sites.GetReadableCallstack(labels, syms, siteIdx, simplifyCallStacks: false, clickableCallStacks: false);
                    callStackStr = readableStack.Callstack ?? "";
                }

                string name = $"0x{siteId:X}";
                if (!MatchesFilter(siteLabelName, p) && !MatchesFilter(name, p)) continue;

                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = totalSize,
                    Count = count,
                    Address = $"0x{siteId:X}",
                    Assembly = null,
                    Extra = $"MemoryLabel:{siteLabelName}|CallStack:{callStackStr.Replace("\r", "").Replace("\n", " -> ")}"
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // native-callstacks
        // ──────────────────────────────────────────────────────────────────────

        public static QueryResultDto QueryNativeCallstacks(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var syms = cs.NativeCallstackSymbols;
            int limit = ClampLimit(p.Limit);

            if (syms.Count == 0)
            {
                return new QueryResultDto
                {
                    TotalCount = 0,
                    ReturnedCount = 0,
                    Offset = p.Offset,
                    Rows = new List<QueryRowDto>()
                };
            }

            var allRows = new List<QueryRowDto>((int)syms.Count);
            for (long i = 0; i < syms.Count; i++)
            {
                string trace = syms.ReadableStackTrace[i];
                string name = string.IsNullOrEmpty(trace)
                    ? $"0x{syms.Symbol[i]:X}"
                    : trace.Length > 120 ? trace.Substring(0, 120) + "..." : trace;

                if (!MatchesFilter(name, p)) continue;
                allRows.Add(new QueryRowDto
                {
                    Name = name,
                    Size = 0,
                    Count = i,
                    Address = $"0x{syms.Symbol[i]:X}",
                    Assembly = null,
                    Extra = null
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // unityObjects – individual native Unity objects (Stage 9)
        // ──────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Returns one row per individual native Unity object (e.g. Texture2D, Mesh, Material).
        /// Each row carries a session-scoped <see cref="MemoryNodeId"/> for use with
        /// object-details, references, and paths-to-roots in later stages.
        /// Raw managed payloads and string contents are never included.
        /// </summary>
        public static QueryResultDto QueryUnityObjects(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var nativeObjects = cs.NativeObjects;
            var nativeTypes   = cs.NativeTypes;
            int limit = ClampLimit(p.Limit);

            var allRows = new List<QueryRowDto>((int)Math.Min(nativeObjects.Count, 4096));

            for (long i = 0; i < nativeObjects.Count; i++)
            {
                string name     = nativeObjects.ObjectName[i];
                ulong  size     = nativeObjects.Size[i];
                ulong  addr     = nativeObjects.NativeObjectAddress[i];
                int    typeIdx  = nativeObjects.NativeTypeArrayIndex[i];
                ulong  instanceId = (ulong)nativeObjects.InstanceId[i];
                string typeName = (typeIdx >= 0 && typeIdx < nativeTypes.Count)
                    ? nativeTypes.TypeName[typeIdx]
                    : "<unknown>";

                if (!MatchesFilter(name, p) && !MatchesFilter(typeName, p)) continue;
                if (!InSizeRange(size, p)) continue;

                allRows.Add(new QueryRowDto
                {
                    NodeId   = new MemoryNodeId(MemoryNodeKind.UnityObject, i).ToString(),
                    Name     = string.IsNullOrEmpty(name) ? $"<{typeName}>" : name,
                    Size     = size,
                    Count    = i,   // row index — stable within session
                    Address  = addr != 0 ? $"0x{addr:X}" : null,
                    Assembly = typeName,
                    Extra    = $"InstanceId:{instanceId}"
                });
            }

            return BuildResult(allRows, p, limit);
        }

        // ──────────────────────────────────────────────────────────────────────
        // managedObjects – individual managed heap objects (Stage 9)
        // ──────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Returns one row per individual managed (GC heap) object crawled by the snapshot.
        /// Each row carries a session-scoped <see cref="MemoryNodeId"/> for use with
        /// object-details, references, and paths-to-roots in later stages.
        /// Raw managed values, string contents, and field data are never included.
        /// </summary>
        public static QueryResultDto QueryManagedObjects(string sessionId, QueryParams p)
        {
            var cs = GetReadySnapshot(sessionId);
            var managed     = cs.CrawledData.ManagedObjects;
            var typeDescs   = cs.TypeDescriptions;
            int limit = ClampLimit(p.Limit);

            int objectCount = (int)managed.Count;
            var allRows = new List<QueryRowDto>(Math.Min(objectCount, 4096));

            for (int i = 0; i < objectCount; i++)
            {
                var obj      = managed[i];
                int typeIdx  = obj.ITypeDescription;
                string typeName = (typeIdx >= 0 && typeIdx < typeDescs.Count)
                    ? typeDescs.TypeDescriptionName[typeIdx]
                    : "<unknown>";
                string asmName = (typeIdx >= 0 && typeIdx < typeDescs.Count)
                    ? typeDescs.Assembly[typeIdx]
                    : null;
                ulong  addr  = obj.PtrObject;
                ulong  size  = (ulong)obj.Size;

                if (!MatchesFilter(typeName, p)) continue;
                if (!InSizeRange(size, p)) continue;

                allRows.Add(new QueryRowDto
                {
                    NodeId   = new MemoryNodeId(MemoryNodeKind.ManagedObject, i).ToString(),
                    Name     = typeName,
                    Size     = size,
                    Count    = i,   // row index — stable within session
                    Address  = addr != 0 ? $"0x{addr:X}" : null,
                    Assembly = asmName,
                    Extra    = null // raw field data deliberately excluded
                });
            }

            return BuildResult(allRows, p, limit);
        }
    }
}
