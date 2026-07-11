using System;
using System.Collections.Generic;
using Unity.MemoryProfiler.Editor;
using UnityEngine;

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
        // Diff orchestrator
        // ──────────────────────────────────────────────────────────────────────

        public static DiffResultDto Diff(string beforeSessionId, string afterSessionId, string domain, DiffParams p)
        {
            int limit = ClampLimit(p.Limit);

            var beforeSession = SnapshotSessionManager.GetSession(beforeSessionId);
            if (beforeSession == null) throw new KeyNotFoundException($"Before session '{beforeSessionId}' not found.");
            var afterSession = SnapshotSessionManager.GetSession(afterSessionId);
            if (afterSession == null) throw new KeyNotFoundException($"After session '{afterSessionId}' not found.");

            var beforeCs = beforeSession.Snapshot;
            var afterCs = afterSession.Snapshot;

            var rowsBefore = CollectRows(beforeCs, beforeSessionId, domain, p);
            var rowsAfter = CollectRows(afterCs, afterSessionId, domain, p);

            // Match by Key
            var beforeMap = new Dictionary<string, QueryRowDto>(StringComparer.Ordinal);
            foreach (var r in rowsBefore)
                if (r.Name != null) beforeMap[r.Name] = r;

            var afterMap = new Dictionary<string, QueryRowDto>(StringComparer.Ordinal);
            foreach (var r in rowsAfter)
                if (r.Name != null) afterMap[r.Name] = r;

            var allKeys = new HashSet<string>(StringComparer.Ordinal);
            allKeys.UnionWith(beforeMap.Keys);
            allKeys.UnionWith(afterMap.Keys);

            var diffRows = new List<DiffRowDto>();
            foreach (var key in allKeys)
            {
                if (!MatchesFilter(key, p)) continue;

                beforeMap.TryGetValue(key, out var before);
                afterMap.TryGetValue(key, out var after);

                long beforeCount = before.Name != null ? before.Count : 0;
                long afterCount = after.Name != null ? after.Count : 0;
                long countDelta = afterCount - beforeCount;

                ulong beforeBytes = before.Name != null ? before.Size : 0;
                ulong afterBytes = after.Name != null ? after.Size : 0;
                long byteDelta = (long)afterBytes - (long)beforeBytes;

                // Resident/committed sizes (mostly relevant for summary)
                ulong beforeResident = 0, afterResident = 0, beforeCommitted = 0, afterCommitted = 0;
                if (domain == "summary")
                {
                    beforeCommitted = beforeBytes;
                    afterCommitted = afterBytes;
                    beforeResident = ParseResident(before.Extra);
                    afterResident = ParseResident(after.Extra);
                }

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

        static List<QueryRowDto> CollectRows(CachedSnapshot cs, string sessionId, string domain, in DiffParams p)
        {
            var dummyParams = new QueryParams
            {
                Limit = 999999,
                LabelName = p.LabelName,
                LabelIndex = p.LabelIndex
            };
            var result = domain switch
            {
                "summary" => SnapshotQueryEngine.QuerySummary(sessionId, dummyParams),
                "native-memory-labels" => SnapshotQueryEngine.QueryNativeMemoryLabels(sessionId, dummyParams),
                "native-types" => SnapshotQueryEngine.QueryNativeTypes(sessionId, dummyParams),
                "native-regions" => SnapshotQueryEngine.QueryNativeRegions(sessionId, dummyParams),
                "managed-types" => SnapshotQueryEngine.QueryManagedTypes(sessionId, dummyParams),
                "unity-object-types" => SnapshotQueryEngine.QueryUnityObjectTypes(sessionId, dummyParams),
                "allocation-sites" => SnapshotQueryEngine.QueryNativeAllocationSites(sessionId, dummyParams),
                _ => throw new ArgumentException($"Unknown diff domain '{domain}'")
            };
            return result.Rows;
        }

        static ulong ParseResident(string extra)
        {
            if (string.IsNullOrEmpty(extra)) return 0;
            const string prefix = "Resident:";
            int idx = extra.IndexOf(prefix);
            if (idx >= 0 && ulong.TryParse(extra.Substring(idx + prefix.Length), out ulong val))
                return val;
            return 0;
        }
    }
}
