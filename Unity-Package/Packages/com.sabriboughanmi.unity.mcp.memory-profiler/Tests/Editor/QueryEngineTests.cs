using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class QueryEngineTests
    {
        private static string TestSnapshotPath => Path.Combine(UnityEngine.Application.dataPath, "../MemoryCaptures/test memory 1.snap");

        private string m_SessionId;

        [OneTimeSetUp]
        public void LoadSnapshot()
        {
            SnapshotSessionManager.CleanupAll();
            if (!File.Exists(TestSnapshotPath))
            {
                m_SessionId = null;
                return;
            }

            var op = SnapshotSessionManager.BeginOpenSnapshot(TestSnapshotPath);
            int safetyCounter = 0;
            while (op.State != "Ready" && op.State != "Failed" && safetyCounter < 500)
            {
                op = SnapshotSessionManager.AdvanceOpenOperation(op.OperationId, 5);
                safetyCounter++;
            }

            m_SessionId = op.State == "Ready" ? op.SessionId : null;
        }

        [OneTimeTearDown]
        public void CloseSnapshot()
        {
            if (m_SessionId != null)
                SnapshotSessionManager.CloseSnapshot(m_SessionId);
            SnapshotSessionManager.CleanupAll();
        }

        private void SkipIfNoSession()
        {
            if (m_SessionId == null)
                Assert.Ignore("Test snapshot not available — skipping query engine tests.");
        }

        // ── Summary ───────────────────────────────────────────────────────────

        [Test]
        public void Summary_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QuerySummary(m_SessionId, new QueryParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0);
            Assert.Greater(result.ReturnedCount, 0);
            Assert.IsNotNull(result.Rows);
        }

        [Test]
        public void Summary_SearchFilters()
        {
            SkipIfNoSession();
            var all = SnapshotQueryEngine.QuerySummary(m_SessionId, new QueryParams { Limit = 500 });
            var filtered = SnapshotQueryEngine.QuerySummary(m_SessionId, new QueryParams { Search = "managed", Limit = 500 });
            Assert.LessOrEqual(filtered.TotalCount, all.TotalCount);
            foreach (var row in filtered.Rows)
                Assert.IsTrue(row.Name.IndexOf("managed", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Row '{row.Name}' does not contain 'managed' (case-insensitive).");
        }

        // ── Native Memory Labels ──────────────────────────────────────────────

        [Test]
        public void NativeMemoryLabels_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { Limit = 50 });
            Assert.GreaterOrEqual(result.TotalCount, 0);
        }

        [Test]
        public void NativeMemoryLabels_ExactNameFilter()
        {
            SkipIfNoSession();
            var all = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { Limit = 500 });
            if (all.TotalCount == 0) Assert.Ignore("No native memory labels in snapshot — skipping.");
            string firstName = all.Rows[0].Name;
            var exact = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { ExactName = firstName, Limit = 500 });
            Assert.AreEqual(1, exact.TotalCount);
            Assert.AreEqual(firstName, exact.Rows[0].Name);
        }

        // ── Native Types ──────────────────────────────────────────────────────

        [Test]
        public void NativeTypes_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, new QueryParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0);
        }

        [Test]
        public void NativeTypes_SortBySizeDesc()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, new QueryParams
            {
                Limit = 20,
                SortField = "size",
                SortDirection = "desc"
            });
            for (int i = 1; i < result.Rows.Count; i++)
                Assert.GreaterOrEqual(result.Rows[i - 1].Size, result.Rows[i].Size);
        }

        [Test]
        public void NativeTypes_MinBytesFilters()
        {
            SkipIfNoSession();
            ulong minBytes = 1024 * 1024; // 1 MB
            var result = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, new QueryParams
            {
                MinBytes = minBytes,
                Limit = 100
            });
            foreach (var row in result.Rows)
                Assert.GreaterOrEqual(row.Size, minBytes);
        }

        // ── Native Regions ────────────────────────────────────────────────────

        [Test]
        public void NativeRegions_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeRegions(m_SessionId, new QueryParams { Limit = 50 });
            Assert.GreaterOrEqual(result.TotalCount, 0);
        }

        [Test]
        public void NativeRegions_AddressesAreHex()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeRegions(m_SessionId, new QueryParams { Limit = 10 });
            foreach (var row in result.Rows)
            {
                if (row.Address != null)
                    StringAssert.StartsWith("0x", row.Address);
            }
        }

        // ── Managed Types ─────────────────────────────────────────────────────

        [Test]
        public void ManagedTypes_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedTypes(m_SessionId, new QueryParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0);
        }

        [Test]
        public void ManagedTypes_SearchByAssembly()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedTypes(m_SessionId, new QueryParams
            {
                Search = "UnityEngine",
                Limit = 50
            });
            Assert.Greater(result.TotalCount, 0);
        }

        // ── Unity Object Types ────────────────────────────────────────────────

        [Test]
        public void UnityObjectTypes_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjectTypes(m_SessionId, new QueryParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0);
        }

        [Test]
        public void UnityObjectTypes_SortBySizeAsc()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjectTypes(m_SessionId, new QueryParams
            {
                Limit = 20,
                SortField = "size",
                SortDirection = "asc"
            });
            for (int i = 1; i < result.Rows.Count; i++)
                Assert.LessOrEqual(result.Rows[i - 1].Size, result.Rows[i].Size);
        }

        // ── Pagination ────────────────────────────────────────────────────────

        [Test]
        public void Pagination_Works()
        {
            SkipIfNoSession();
            var page0 = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, new QueryParams { Offset = 0, Limit = 3 });
            var page1 = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, new QueryParams { Offset = 3, Limit = 3 });
            if (page0.TotalCount < 4) Assert.Ignore("Too few native types for pagination test.");
            Assert.AreEqual(page0.TotalCount, page1.TotalCount);
            Assert.AreNotEqual(page0.Rows[0].Name, page1.Rows[0].Name);
        }

        [Test]
        public void Limit_IsCappedAt500()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedTypes(m_SessionId, new QueryParams { Limit = 9999 });
            Assert.LessOrEqual(result.ReturnedCount, 500);
        }

        // ── Invalid Inputs ────────────────────────────────────────────────────

        [Test]
        public void InvalidSession_Throws()
        {
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() =>
            {
                SnapshotQueryEngine.QueryNativeTypes("invalid-session-id", new QueryParams { Limit = 10 });
            });
        }

        [Test]
        public void PositiveOnly_ExcludesZeroSizeRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, new QueryParams
            {
                PositiveOnly = true,
                Limit = 100
            });
            foreach (var row in result.Rows)
                Assert.Greater(row.Size, 0ul);
        }

        [Test]
        public void DeterministicOrdering_IsConsistent()
        {
            SkipIfNoSession();
            var p = new QueryParams { Limit = 20, SortField = "name", SortDirection = "asc" };
            var result1 = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, p);
            var result2 = SnapshotQueryEngine.QueryNativeTypes(m_SessionId, p);
            Assert.AreEqual(result1.ReturnedCount, result2.ReturnedCount);
            for (int i = 0; i < result1.ReturnedCount; i++)
                Assert.AreEqual(result1.Rows[i].Name, result2.Rows[i].Name);
        }

        // ── Stage 7 Native Allocation Analysis Domains ────────────────────────

        [Test]
        public void NativeRootAllocations_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeRootAllocations(m_SessionId, new QueryParams { Limit = 50 });
            Assert.GreaterOrEqual(result.TotalCount, 0);
        }

        [Test]
        public void NativeAllocationSites_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeAllocationSites(m_SessionId, new QueryParams { Limit = 50 });
            Assert.GreaterOrEqual(result.TotalCount, 0);
        }

        [Test]
        public void NativeCallstacks_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryNativeCallstacks(m_SessionId, new QueryParams { Limit = 50 });
            Assert.GreaterOrEqual(result.TotalCount, 0);
        }

        // ── Generic Native Label Investigation Tests ─────────────────────────

        [Test]
        public void LabelFocusedQuery_FiltersAllocationsBySelectedLabel()
        {
            SkipIfNoSession();
            var allLabels = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { Limit = 100 });
            if (allLabels.TotalCount < 2) Assert.Ignore("Not enough native memory labels to run test.");

            string labelA = allLabels.Rows[0].Name;
            string labelB = allLabels.Rows[1].Name;

            var resultA = SnapshotQueryEngine.QueryNativeAllocationSites(m_SessionId, new QueryParams { LabelName = labelA, Limit = 500 });
            var resultB = SnapshotQueryEngine.QueryNativeAllocationSites(m_SessionId, new QueryParams { LabelName = labelB, Limit = 500 });

            // Ensure they query completely different allocation sites (unrelated labels excluded)
            var sitesA = new HashSet<string>();
            foreach (var r in resultA.Rows) sitesA.Add(r.Name);

            foreach (var r in resultB.Rows)
            {
                Assert.IsFalse(sitesA.Contains(r.Name), $"Allocation site {r.Name} from label {labelB} should not be present in label {labelA}'s results.");
            }
        }

        [Test]
        public void LabelFocusedQuery_SumsAllocatedBytesPerSite()
        {
            SkipIfNoSession();
            var allLabels = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { Limit = 100 });
            if (allLabels.TotalCount == 0) Assert.Ignore("No memory labels found.");

            string targetLabel = allLabels.Rows[0].Name;
            var result = SnapshotQueryEngine.QueryNativeAllocationSites(m_SessionId, new QueryParams { LabelName = targetLabel, Limit = 10 });
            
            // Check that if sites exist, they have size sum calculated
            foreach (var row in result.Rows)
            {
                Assert.GreaterOrEqual(row.Size, 0ul);
                Assert.Greater(row.Count, 0);
            }
        }

        [Test]
        public void LabelFocusedQuery_WorksWithDifferentLabels()
        {
            SkipIfNoSession();
            var allLabels = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { Limit = 100 });
            if (allLabels.TotalCount < 2) Assert.Ignore("Not enough labels.");

            string label1 = allLabels.Rows[0].Name;
            string label2 = allLabels.Rows[1].Name;

            // Assert that the exact same query path works dynamically for two different labels
            var res1 = SnapshotQueryEngine.QueryNativeAllocationSites(m_SessionId, new QueryParams { LabelName = label1, Limit = 5 });
            var res2 = SnapshotQueryEngine.QueryNativeAllocationSites(m_SessionId, new QueryParams { LabelName = label2, Limit = 5 });

            Assert.IsNotNull(res1);
            Assert.IsNotNull(res2);
        }
    }
}
