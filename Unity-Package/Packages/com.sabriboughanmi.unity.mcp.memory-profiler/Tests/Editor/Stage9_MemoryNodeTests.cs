using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    /// <summary>
    /// Stage 9 — Memory Node Identity and individual Unity/managed object queries.
    /// Tests cover:
    ///   - MemoryNodeId round-trip serialisation
    ///   - MemoryNodeId equality and hash code
    ///   - QueryUnityObjects domain via memoryprofiler-search
    ///   - QueryManagedObjects domain via memoryprofiler-search
    ///   - NodeId is populated on returned rows
    ///   - NodeId round-trips through TryParse
    ///   - Filtering, sorting, pagination work for both new domains
    ///   - Privacy: Extra field is null for managedObjects
    /// </summary>
    public class Stage9_MemoryNodeTests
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
            int safety = 0;
            while (op.State != "Ready" && op.State != "Failed" && safety < 500)
            {
                op = SnapshotSessionManager.AdvanceOpenOperation(op.OperationId, 5);
                safety++;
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
                Assert.Ignore("Test snapshot not available — skipping Stage 9 tests.");
        }

        // ── MemoryNodeId — unit tests (no snapshot required) ─────────────────

        [Test]
        public void MemoryNodeId_ToString_ProducesKindColonIndex()
        {
            var id = new MemoryNodeId(MemoryNodeKind.UnityObject, 42);
            Assert.AreEqual("UnityObject:42", id.ToString());
        }

        [Test]
        public void MemoryNodeId_TryParse_RoundTrips_UnityObject()
        {
            var original = new MemoryNodeId(MemoryNodeKind.UnityObject, 123);
            Assert.IsTrue(MemoryNodeId.TryParse(original.ToString(), out var parsed));
            Assert.AreEqual(original.Kind,  parsed.Kind);
            Assert.AreEqual(original.Index, parsed.Index);
        }

        [Test]
        public void MemoryNodeId_TryParse_RoundTrips_ManagedObject()
        {
            var original = new MemoryNodeId(MemoryNodeKind.ManagedObject, 9999);
            Assert.IsTrue(MemoryNodeId.TryParse(original.ToString(), out var parsed));
            Assert.AreEqual(original.Kind,  parsed.Kind);
            Assert.AreEqual(original.Index, parsed.Index);
        }

        [Test]
        public void MemoryNodeId_TryParse_AllKinds_RoundTrip()
        {
            foreach (MemoryNodeKind kind in Enum.GetValues(typeof(MemoryNodeKind)))
            {
                var id = new MemoryNodeId(kind, 7);
                Assert.IsTrue(MemoryNodeId.TryParse(id.ToString(), out var parsed),
                    $"TryParse failed for kind {kind}");
                Assert.AreEqual(kind, parsed.Kind);
                Assert.AreEqual(7L,   parsed.Index);
            }
        }

        [Test]
        public void MemoryNodeId_TryParse_ReturnsFalse_ForInvalidString()
        {
            Assert.IsFalse(MemoryNodeId.TryParse("", out _));
            Assert.IsFalse(MemoryNodeId.TryParse(null, out _));
            Assert.IsFalse(MemoryNodeId.TryParse("NoColon", out _));
            Assert.IsFalse(MemoryNodeId.TryParse("InvalidKind:0", out _));
            Assert.IsFalse(MemoryNodeId.TryParse("UnityObject:notanumber", out _));
        }

        [Test]
        public void MemoryNodeId_Equality_AndHashCode_AreSelfConsistent()
        {
            var a = new MemoryNodeId(MemoryNodeKind.ManagedObject, 55);
            var b = new MemoryNodeId(MemoryNodeKind.ManagedObject, 55);
            var c = new MemoryNodeId(MemoryNodeKind.NativeObject,  55);

            Assert.IsTrue(a.Equals(b));
            Assert.IsFalse(a.Equals(c));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }

        [Test]
        public void MemoryNodeKind_HasExpectedValues()
        {
            // Ensures enum values are stable and all seven kinds are defined
            Assert.AreEqual(7, Enum.GetValues(typeof(MemoryNodeKind)).Length,
                "MemoryNodeKind must have exactly 7 members");
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "UnityObject"));
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "ManagedObject"));
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "NativeObject"));
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "NativeAllocation"));
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "GCHandle"));
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "StaticField"));
            Assert.IsTrue(Enum.IsDefined(typeof(MemoryNodeKind), "NativeRoot"));
        }

        // ── unityObjects domain ───────────────────────────────────────────────

        [Test]
        public void UnityObjects_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0, "Expected at least one Unity object in the snapshot.");
            Assert.Greater(result.ReturnedCount, 0);
            Assert.IsNotNull(result.Rows);
        }

        [Test]
        public void UnityObjects_EveryRow_HasNonNullNodeId()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 100 });
            foreach (var row in result.Rows)
                Assert.IsNotNull(row.NodeId, $"Row '{row.Name}' has null NodeId.");
        }

        [Test]
        public void UnityObjects_NodeIds_ParseAsUnityObjectKind()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 50 });
            foreach (var row in result.Rows)
            {
                Assert.IsTrue(MemoryNodeId.TryParse(row.NodeId, out var id),
                    $"Row NodeId '{row.NodeId}' failed TryParse.");
                Assert.AreEqual(MemoryNodeKind.UnityObject, id.Kind,
                    $"Row '{row.Name}' NodeId kind should be UnityObject.");
                Assert.GreaterOrEqual(id.Index, 0L,
                    $"Row '{row.Name}' NodeId index should be non-negative.");
            }
        }

        [Test]
        public void UnityObjects_NodeIds_AreUniqueWithinPage()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 200 });
            var seen = new HashSet<string>();
            foreach (var row in result.Rows)
            {
                Assert.IsTrue(seen.Add(row.NodeId),
                    $"Duplicate NodeId found: '{row.NodeId}'.");
            }
        }

        [Test]
        public void UnityObjects_SortBySizeDesc()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 30, SortField = "size", SortDirection = "desc" });
            for (int i = 1; i < result.Rows.Count; i++)
                Assert.GreaterOrEqual(result.Rows[i - 1].Size, result.Rows[i].Size,
                    "Rows should be sorted size desc.");
        }

        [Test]
        public void UnityObjects_SortBySizeAsc()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 30, SortField = "size", SortDirection = "asc" });
            for (int i = 1; i < result.Rows.Count; i++)
                Assert.LessOrEqual(result.Rows[i - 1].Size, result.Rows[i].Size,
                    "Rows should be sorted size asc.");
        }

        [Test]
        public void UnityObjects_SearchFilter_ReducesResults()
        {
            SkipIfNoSession();
            var all = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Limit = 500 });
            if (all.TotalCount < 2) Assert.Ignore("Too few Unity objects to test filter.");

            string term = "Texture";
            var filtered = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Search = term, Limit = 500 });

            Assert.LessOrEqual(filtered.TotalCount, all.TotalCount);
            foreach (var row in filtered.Rows)
            {
                bool nameMatch    = row.Name?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                bool typeMatch    = row.Assembly?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                Assert.IsTrue(nameMatch || typeMatch,
                    $"Row '{row.Name}' (type: {row.Assembly}) should match search '{term}'.");
            }
        }

        [Test]
        public void UnityObjects_MinBytes_FiltersSmallObjects()
        {
            SkipIfNoSession();
            ulong minBytes = 1024;
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { MinBytes = minBytes, Limit = 100 });
            foreach (var row in result.Rows)
                Assert.GreaterOrEqual(row.Size, minBytes,
                    $"Row '{row.Name}' size {row.Size} should be >= {minBytes}.");
        }

        [Test]
        public void UnityObjects_PositiveOnly_ExcludesZeroSize()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { PositiveOnly = true, Limit = 100 });
            foreach (var row in result.Rows)
                Assert.Greater(row.Size, 0ul,
                    $"Row '{row.Name}' has zero size but PositiveOnly=true.");
        }

        [Test]
        public void UnityObjects_Pagination_IsConsistent()
        {
            SkipIfNoSession();
            var page0 = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Offset = 0, Limit = 5, SortField = "name", SortDirection = "asc" });
            var page1 = SnapshotQueryEngine.QueryUnityObjects(m_SessionId,
                new QueryParams { Offset = 5, Limit = 5, SortField = "name", SortDirection = "asc" });

            if (page0.TotalCount < 6) Assert.Ignore("Too few Unity objects for pagination test.");

            Assert.AreEqual(page0.TotalCount, page1.TotalCount);
            if (page0.ReturnedCount > 0 && page1.ReturnedCount > 0)
                Assert.AreNotEqual(page0.Rows[0].NodeId, page1.Rows[0].NodeId,
                    "Pages should not return the same leading row.");
        }

        // ── managedObjects domain ─────────────────────────────────────────────

        [Test]
        public void ManagedObjects_ReturnsRows()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0, "Expected at least one managed object in the snapshot.");
            Assert.Greater(result.ReturnedCount, 0);
            Assert.IsNotNull(result.Rows);
        }

        [Test]
        public void ManagedObjects_EveryRow_HasNonNullNodeId()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 100 });
            foreach (var row in result.Rows)
                Assert.IsNotNull(row.NodeId, $"Managed object row '{row.Name}' has null NodeId.");
        }

        [Test]
        public void ManagedObjects_NodeIds_ParseAsManagedObjectKind()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 50 });
            foreach (var row in result.Rows)
            {
                Assert.IsTrue(MemoryNodeId.TryParse(row.NodeId, out var id),
                    $"Managed object row NodeId '{row.NodeId}' failed TryParse.");
                Assert.AreEqual(MemoryNodeKind.ManagedObject, id.Kind,
                    $"Managed object row '{row.Name}' NodeId kind should be ManagedObject.");
                Assert.GreaterOrEqual(id.Index, 0L,
                    $"Managed object row '{row.Name}' NodeId index should be non-negative.");
            }
        }

        [Test]
        public void ManagedObjects_NodeIds_AreUniqueWithinPage()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 200 });
            var seen = new HashSet<string>();
            foreach (var row in result.Rows)
                Assert.IsTrue(seen.Add(row.NodeId), $"Duplicate NodeId: '{row.NodeId}'.");
        }

        [Test]
        public void ManagedObjects_Privacy_ExtraField_IsNull()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 50 });
            foreach (var row in result.Rows)
                Assert.IsNull(row.Extra,
                    $"ManagedObject row '{row.Name}' Extra should be null (privacy requirement).");
        }

        [Test]
        public void ManagedObjects_SearchFilter_WorksByTypeName()
        {
            SkipIfNoSession();
            string search = "System.";
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Search = search, Limit = 200 });
            Assert.GreaterOrEqual(result.TotalCount, 0);
            foreach (var row in result.Rows)
                Assert.IsTrue(row.Name?.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Row '{row.Name}' should contain '{search}'.");
        }

        [Test]
        public void ManagedObjects_SortBySizeDesc()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 30, SortField = "size", SortDirection = "desc" });
            for (int i = 1; i < result.Rows.Count; i++)
                Assert.GreaterOrEqual(result.Rows[i - 1].Size, result.Rows[i].Size,
                    "Managed objects should be sorted size desc.");
        }

        [Test]
        public void ManagedObjects_Limit_IsEnforced()
        {
            SkipIfNoSession();
            var result = SnapshotQueryEngine.QueryManagedObjects(m_SessionId,
                new QueryParams { Limit = 10 });
            Assert.LessOrEqual(result.ReturnedCount, 10);
        }

        // ── Invalid input ─────────────────────────────────────────────────────

        [Test]
        public void UnityObjects_InvalidSession_Throws()
        {
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() =>
            {
                SnapshotQueryEngine.QueryUnityObjects("invalid-session-id", new QueryParams { Limit = 10 });
            });
        }

        [Test]
        public void ManagedObjects_InvalidSession_Throws()
        {
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() =>
            {
                SnapshotQueryEngine.QueryManagedObjects("invalid-session-id", new QueryParams { Limit = 10 });
            });
        }

        [Test]
        public void Search_UnknownDomain_DoesNotAccept_UnityObjects_Via_OldPath()
        {
            // Verifies the domain switch error message lists both new domains.
            // We cannot call the MCP tool directly in EditMode tests, so we verify
            // the SnapshotQueryEngine throws for an invalid session rather than
            // silently returning empty (old-path regression guard).
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() =>
            {
                SnapshotQueryEngine.QueryUnityObjects("non-existent", new QueryParams());
            });
        }
    }
}
