using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Unity.MemoryProfiler.Editor;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public static class SnapshotDiffEngine
    {
        const int k_MaxLimit = 500;
        const int k_DefaultLimit = 50;

        static int ClampLimit(int limit) =>
            limit <= 0 ? k_DefaultLimit : Math.Min(limit, k_MaxLimit);

        static bool MatchesFilter(string key, in DiffParams p)
        {
            if (!string.IsNullOrEmpty(p.ExactKey))
                return string.Equals(key, p.ExactKey, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(p.Search))
                return key != null && key.IndexOf(p.Search, StringComparison.OrdinalIgnoreCase) >= 0;
            return true;
        }

        static bool PassesDeltaFilters(long countDelta, long sizeDelta, in DiffParams p)
        {
            if (p.PositiveOnly && countDelta <= 0 && sizeDelta <= 0) return false;
            if (p.NegativeOnly && countDelta >= 0 && sizeDelta >= 0) return false;
            if (p.MinAbsoluteCountDelta > 0 && Math.Abs(countDelta) < p.MinAbsoluteCountDelta) return false;
            if (p.MinAbsoluteSizeDelta > 0 && (ulong)Math.Abs(sizeDelta) < p.MinAbsoluteSizeDelta) return false;
            return true;
        }

        static int CompareDiffRows(DiffRowDto a, DiffRowDto b, string field, bool asc)
        {
            int cmp = field switch
            {
                "countdelta" => a.CountDelta.CompareTo(b.CountDelta),
                "sizedelta" => a.ByteDelta.CompareTo(b.ByteDelta),
                _ => string.Compare(a.Key ?? "", b.Key ?? "", StringComparison.OrdinalIgnoreCase)
            };
            return asc ? cmp : -cmp;
        }

        static DiffResultDto BuildDiffResult(List<DiffRowDto> allRows, in DiffParams p, int limit)
        {
            bool asc = string.IsNullOrEmpty(p.SortDirection) ||
                       !p.SortDirection.StartsWith("desc", StringComparison.OrdinalIgnoreCase);
            string field = p.SortField?.ToLowerInvariant() ?? "sizedelta";
            allRows.Sort((a, b) => CompareDiffRows(a, b, field, asc));

            int total = allRows.Count;
            int offset = Math.Max(0, p.Offset);
            var page = new List<DiffRowDto>();
            for (int i = offset; i < total && page.Count < limit; i++)
                page.Add(allRows[i]);

            return new DiffResultDto
            {
                TotalCount = total,
                ReturnedCount = page.Count,
                Offset = offset,
                Rows = page
            };
        }

        // ──────────────────────────────────────────────────────────────────────
        // Internal profile document abstraction (Stage 12)
        // ──────────────────────────────────────────────────────────────────────

        public class MemoryProfileDoc
        {
            public string SourceName;
            public string UnityVersion;
            public string TargetPlatform;
            public Dictionary<string, List<ProfileRowJsonDto>> Domains = new Dictionary<string, List<ProfileRowJsonDto>>(StringComparer.OrdinalIgnoreCase);
            public List<DetailedObjectJsonDto> UnityObjects = new List<DetailedObjectJsonDto>();
        }

        public static MemoryProfileDoc LoadFromSession(string sessionId)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            if (session == null) throw new KeyNotFoundException($"Session '{sessionId}' not found.");
            var cs = session.Snapshot;
            var meta = cs.MetaData;

            var doc = new MemoryProfileDoc
            {
                SourceName = sessionId,
                UnityVersion = meta?.UnityVersion ?? "Unknown",
                TargetPlatform = $"{meta?.Platform} {meta?.PlatformExtra}".Trim()
            };

            var dummyParams = new QueryParams { Limit = 999999 };

            doc.Domains["summary"] = ConvertQueryRows(SnapshotQueryEngine.QuerySummary(sessionId, dummyParams).Rows);
            doc.Domains["native-memory-labels"] = ConvertQueryRows(SnapshotQueryEngine.QueryNativeMemoryLabels(sessionId, dummyParams).Rows);
            doc.Domains["native-types"] = ConvertQueryRows(SnapshotQueryEngine.QueryNativeTypes(sessionId, dummyParams).Rows);
            doc.Domains["native-regions"] = ConvertQueryRows(SnapshotQueryEngine.QueryNativeRegions(sessionId, dummyParams).Rows);
            doc.Domains["managed-types"] = ConvertQueryRows(SnapshotQueryEngine.QueryManagedTypes(sessionId, dummyParams).Rows);
            doc.Domains["unity-object-types"] = ConvertQueryRows(SnapshotQueryEngine.QueryUnityObjectTypes(sessionId, dummyParams).Rows);
            
            var sitesRes = SnapshotQueryEngine.QueryNativeAllocationSites(sessionId, dummyParams);
            if (sitesRes.Rows != null)
            {
                doc.Domains["allocation-sites"] = ConvertQueryRows(sitesRes.Rows);
            }

            // Also load individual unityObjects to support asset-level diff
            var uRes = SnapshotQueryEngine.QueryUnityObjects(sessionId, new QueryParams { Limit = 50000 });
            foreach (var row in uRes.Rows)
            {
                var detailObj = new DetailedObjectJsonDto
                {
                    nodeId = row.NodeId,
                    name = row.Name,
                    size = row.Size,
                    type = row.Assembly,
                    address = row.Address
                };

                if (MemoryNodeId.TryParse(row.NodeId, out var nodeId) && nodeId.Kind == MemoryNodeKind.UnityObject)
                {
                    int instanceId = 0;
                    if (!string.IsNullOrEmpty(row.Extra) && row.Extra.StartsWith("InstanceId:"))
                    {
                        int.TryParse(row.Extra.Substring("InstanceId:".Length), out instanceId);
                    }
                    if (instanceId != 0)
                    {
                        var identity = MemoryProfilerExportEngine.ResolveAssetIdentity(instanceId);
                        detailObj.guid = identity.guid;
                        detailObj.localFileId = identity.localFileId;
                        detailObj.path = identity.path;
                        detailObj.isPersistent = identity.isPersistent;
                        detailObj.type = identity.type ?? detailObj.type;
                    }
                }
                doc.UnityObjects.Add(detailObj);
            }

            return doc;
        }

        public static MemoryProfileDoc LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"Profile file '{filePath}' not found.");

            string json = File.ReadAllText(filePath, System.Text.Encoding.UTF8);
            var dto = JsonUtility.FromJson<MemoryProfileJsonDto>(json);
            if (dto == null || string.IsNullOrEmpty(dto.schemaVersion))
                throw new InvalidDataException($"File '{filePath}' is not a valid versioned memory profile.");

            var doc = new MemoryProfileDoc
            {
                SourceName = filePath,
                UnityVersion = dto.unityVersion,
                TargetPlatform = dto.targetPlatform
            };

            if (dto.summary != null) doc.Domains["summary"] = dto.summary;
            if (dto.nativeLabels != null) doc.Domains["native-memory-labels"] = dto.nativeLabels;
            if (dto.nativeTypes != null) doc.Domains["native-types"] = dto.nativeTypes;
            if (dto.nativeRegions != null) doc.Domains["native-regions"] = dto.nativeRegions;
            if (dto.managedTypes != null) doc.Domains["managed-types"] = dto.managedTypes;
            if (dto.unityObjectTypes != null) doc.Domains["unity-object-types"] = dto.unityObjectTypes;
            if (dto.allocationSites != null) doc.Domains["allocation-sites"] = dto.allocationSites;

            if (dto.unityObjects != null) doc.UnityObjects = dto.unityObjects;

            return doc;
        }

        private static List<ProfileRowJsonDto> ConvertQueryRows(List<QueryRowDto> rows)
        {
            var result = new List<ProfileRowJsonDto>();
            if (rows == null) return result;
            foreach (var r in rows)
            {
                result.Add(new ProfileRowJsonDto
                {
                    Key = r.Name,
                    Count = r.Count,
                    Size = r.Size,
                    CommittedSize = r.Size,
                    ResidentSize = ParseResident(r.Extra),
                    Extra = r.Extra
                });
            }
            return result;
        }

        private static ulong ParseResident(string extra)
        {
            if (string.IsNullOrEmpty(extra)) return 0;
            const string prefix = "Resident:";
            int idx = extra.IndexOf(prefix);
            if (idx >= 0 && ulong.TryParse(extra.Substring(idx + prefix.Length), out ulong val))
                return val;
            return 0;
        }

        // ──────────────────────────────────────────────────────────────────────
        // Diff orchestrator (supporting both Session and File combinations)
        // ──────────────────────────────────────────────────────────────────────

        public static DiffResultDto Diff(string beforeSource, string afterSource, string domain, DiffParams p)
        {
            int limit = ClampLimit(p.Limit);

            MemoryProfileDoc beforeDoc;
            if (SnapshotSessionManager.GetSession(beforeSource) != null)
                beforeDoc = LoadFromSession(beforeSource);
            else if (File.Exists(beforeSource))
                beforeDoc = LoadFromFile(beforeSource);
            else
                throw new KeyNotFoundException($"Before source '{beforeSource}' is not a loaded session and file does not exist.");

            MemoryProfileDoc afterDoc;
            if (SnapshotSessionManager.GetSession(afterSource) != null)
                afterDoc = LoadFromSession(afterSource);
            else if (File.Exists(afterSource))
                afterDoc = LoadFromFile(afterSource);
            else
                throw new KeyNotFoundException($"After source '{afterSource}' is not a loaded session and file does not exist.");

            // Standardize domain names
            if (domain == "unityObjects" || domain == "unityobjects")
            {
                return DiffUnityObjects(beforeDoc, afterDoc, p, limit);
            }

            // Normal domains comparison
            if (!beforeDoc.Domains.ContainsKey(domain) || !afterDoc.Domains.ContainsKey(domain))
            {
                throw new ArgumentException($"Domain '{domain}' is not complete or available in one or both compared profiles.");
            }

            var beforeRows = beforeDoc.Domains[domain];
            var afterRows = afterDoc.Domains[domain];

            var beforeMap = new Dictionary<string, ProfileRowJsonDto>(StringComparer.Ordinal);
            foreach (var r in beforeRows)
                if (r.Key != null) beforeMap[r.Key] = r;

            var afterMap = new Dictionary<string, ProfileRowJsonDto>(StringComparer.Ordinal);
            foreach (var r in afterRows)
                if (r.Key != null) afterMap[r.Key] = r;

            var allKeys = new HashSet<string>(StringComparer.Ordinal);
            allKeys.UnionWith(beforeMap.Keys);
            allKeys.UnionWith(afterMap.Keys);

            var diffRows = new List<DiffRowDto>();
            foreach (var key in allKeys)
            {
                if (!MatchesFilter(key, p)) continue;

                beforeMap.TryGetValue(key, out var before);
                afterMap.TryGetValue(key, out var after);

                long beforeCount = before != null ? before.Count : 0;
                long afterCount = after != null ? after.Count : 0;
                long countDelta = afterCount - beforeCount;

                ulong beforeBytes = before != null ? before.Size : 0;
                ulong afterBytes = after != null ? after.Size : 0;
                long byteDelta = (long)afterBytes - (long)beforeBytes;

                ulong beforeResident = before != null ? before.ResidentSize : 0;
                ulong afterResident = after != null ? after.ResidentSize : 0;
                ulong beforeCommitted = before != null ? before.CommittedSize : 0;
                ulong afterCommitted = after != null ? after.CommittedSize : 0;

                long residentDelta = (long)afterResident - (long)beforeResident;
                long committedDelta = (long)afterCommitted - (long)beforeCommitted;

                if (!PassesDeltaFilters(countDelta, byteDelta, p)) continue;

                diffRows.Add(new DiffRowDto
                {
                    Key = key,
                    BeforeCount = beforeCount,
                    AfterCount = afterCount,
                    CountDelta = countDelta,
                    BeforeBytes = beforeBytes,
                    AfterBytes = afterBytes,
                    ByteDelta = byteDelta,
                    BeforeCommittedBytes = beforeCommitted,
                    AfterCommittedBytes = afterCommitted,
                    CommittedDelta = committedDelta,
                    BeforeResidentBytes = beforeResident,
                    AfterResidentBytes = afterResident,
                    ResidentDelta = residentDelta
                });
            }

            return BuildDiffResult(diffRows, p, limit);
        }

        private static DiffResultDto DiffUnityObjects(MemoryProfileDoc beforeDoc, MemoryProfileDoc afterDoc, DiffParams p, int limit)
        {
            var unmatchedBefore = new List<DetailedObjectJsonDto>(beforeDoc.UnityObjects);
            var unmatchedAfter = new List<DetailedObjectJsonDto>(afterDoc.UnityObjects);

            var matchedPairs = new List<AssetMatchResultDto>();

            // Helper to normalize path
            string NormalizePath(string path) => path?.Replace('\\', '/').Trim().ToLowerInvariant() ?? "";

            // Pass 1: GUID + localFileId (Exact)
            for (int i = unmatchedBefore.Count - 1; i >= 0; i--)
            {
                var b = unmatchedBefore[i];
                if (!b.isPersistent || string.IsNullOrEmpty(b.guid) || string.IsNullOrEmpty(b.localFileId)) continue;

                int idx = unmatchedAfter.FindIndex(a => a.isPersistent && a.guid == b.guid && a.localFileId == b.localFileId);
                if (idx >= 0)
                {
                    var a = unmatchedAfter[idx];
                    matchedPairs.Add(new AssetMatchResultDto
                    {
                        BeforeNodeId = b.nodeId,
                        AfterNodeId = a.nodeId,
                        MatchMethod = "GUID + localFileId",
                        MatchConfidence = "Exact",
                        PathChanged = NormalizePath(b.path) != NormalizePath(a.path),
                        BeforePath = b.path,
                        AfterPath = a.path,
                        BeforeObject = b,
                        AfterObject = a
                    });
                    unmatchedBefore.RemoveAt(i);
                    unmatchedAfter.RemoveAt(idx);
                }
            }

            // Pass 2: GUID + type (High)
            for (int i = unmatchedBefore.Count - 1; i >= 0; i--)
            {
                var b = unmatchedBefore[i];
                if (!b.isPersistent || string.IsNullOrEmpty(b.guid) || string.IsNullOrEmpty(b.type)) continue;

                int idx = unmatchedAfter.FindIndex(a => a.isPersistent && a.guid == b.guid && a.type == b.type);
                if (idx >= 0)
                {
                    var a = unmatchedAfter[idx];
                    matchedPairs.Add(new AssetMatchResultDto
                    {
                        BeforeNodeId = b.nodeId,
                        AfterNodeId = a.nodeId,
                        MatchMethod = "GUID + type",
                        MatchConfidence = "High",
                        PathChanged = NormalizePath(b.path) != NormalizePath(a.path),
                        BeforePath = b.path,
                        AfterPath = a.path,
                        BeforeObject = b,
                        AfterObject = a
                    });
                    unmatchedBefore.RemoveAt(i);
                    unmatchedAfter.RemoveAt(idx);
                }
            }

            // Pass 3: path + type (Fallback)
            for (int i = unmatchedBefore.Count - 1; i >= 0; i--)
            {
                var b = unmatchedBefore[i];
                if (!b.isPersistent || string.IsNullOrEmpty(b.path) || string.IsNullOrEmpty(b.type)) continue;

                int idx = unmatchedAfter.FindIndex(a => a.isPersistent && NormalizePath(a.path) == NormalizePath(b.path) && a.type == b.type);
                if (idx >= 0)
                {
                    var a = unmatchedAfter[idx];
                    matchedPairs.Add(new AssetMatchResultDto
                    {
                        BeforeNodeId = b.nodeId,
                        AfterNodeId = a.nodeId,
                        MatchMethod = "path + type",
                        MatchConfidence = "Fallback",
                        PathChanged = false,
                        BeforePath = b.path,
                        AfterPath = a.path,
                        BeforeObject = b,
                        AfterObject = a
                    });
                    unmatchedBefore.RemoveAt(i);
                    unmatchedAfter.RemoveAt(idx);
                }
            }

            // Pass 4: name + type (Fallback / Ambiguous)
            for (int i = 0; i < unmatchedBefore.Count; i++)
            {
                var b = unmatchedBefore[i];
                if (string.IsNullOrEmpty(b.name) || string.IsNullOrEmpty(b.type)) continue;

                var matches = unmatchedAfter.FindAll(a => a.name == b.name && a.type == b.type);
                if (matches.Count > 0)
                {
                    var a = matches[0];
                    matchedPairs.Add(new AssetMatchResultDto
                    {
                        BeforeNodeId = b.nodeId,
                        AfterNodeId = a.nodeId,
                        MatchMethod = "name + type",
                        MatchConfidence = matches.Count == 1 ? "Fallback" : "Ambiguous",
                        PathChanged = NormalizePath(b.path) != NormalizePath(a.path),
                        BeforePath = b.path,
                        AfterPath = a.path,
                        BeforeObject = b,
                        AfterObject = a
                    });
                    unmatchedBefore.RemoveAt(i);
                    unmatchedAfter.Remove(a);
                    i--; // adjust index after removal
                }
            }

            var diffRows = new List<DiffRowDto>();

            // Add matched rows
            foreach (var pair in matchedPairs)
            {
                string key = pair.BeforeObject.name;
                if (!MatchesFilter(key, p) && !MatchesFilter(pair.BeforeObject.type, p)) continue;

                long countDelta = 0;
                long byteDelta = (long)pair.AfterObject.size - (long)pair.BeforeObject.size;

                if (!PassesDeltaFilters(countDelta, byteDelta, p)) continue;

                diffRows.Add(new DiffRowDto
                {
                    Key = $"{key} ({pair.BeforeObject.type})",
                    BeforeCount = 1,
                    AfterCount = 1,
                    CountDelta = countDelta,
                    BeforeBytes = pair.BeforeObject.size,
                    AfterBytes = pair.AfterObject.size,
                    ByteDelta = byteDelta,
                    MatchMethod = pair.MatchMethod,
                    MatchConfidence = pair.MatchConfidence,
                    PathChanged = pair.PathChanged,
                    BeforePath = pair.BeforePath,
                    AfterPath = pair.AfterPath
                });
            }

            // Add removed rows
            foreach (var b in unmatchedBefore)
            {
                if (!MatchesFilter(b.name, p) && !MatchesFilter(b.type, p)) continue;
                if (!PassesDeltaFilters(-1, -(long)b.size, p)) continue;

                diffRows.Add(new DiffRowDto
                {
                    Key = $"{b.name} ({b.type})",
                    BeforeCount = 1,
                    AfterCount = 0,
                    CountDelta = -1,
                    BeforeBytes = b.size,
                    AfterBytes = 0,
                    ByteDelta = -(long)b.size,
                    MatchMethod = "none",
                    MatchConfidence = "Unmatched",
                    PathChanged = false,
                    BeforePath = b.path,
                    AfterPath = null
                });
            }

            // Add added rows
            foreach (var a in unmatchedAfter)
            {
                if (!MatchesFilter(a.name, p) && !MatchesFilter(a.type, p)) continue;
                if (!PassesDeltaFilters(1, (long)a.size, p)) continue;

                diffRows.Add(new DiffRowDto
                {
                    Key = $"{a.name} ({a.type})",
                    BeforeCount = 0,
                    AfterCount = 1,
                    CountDelta = 1,
                    BeforeBytes = 0,
                    AfterBytes = a.size,
                    ByteDelta = (long)a.size,
                    MatchMethod = "none",
                    MatchConfidence = "Unmatched",
                    PathChanged = false,
                    BeforePath = null,
                    AfterPath = a.path
                });
            }

            return BuildDiffResult(diffRows, p, limit);
        }

        private class AssetMatchResultDto
        {
            public string BeforeNodeId;
            public string AfterNodeId;
            public string MatchMethod;
            public string MatchConfidence;
            public bool PathChanged;
            public string BeforePath;
            public string AfterPath;
            public DetailedObjectJsonDto BeforeObject;
            public DetailedObjectJsonDto AfterObject;
        }
    }
}
