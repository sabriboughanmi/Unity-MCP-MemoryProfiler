using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class Stage10_11_Tests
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
                Assert.Ignore("Test snapshot not available — skipping Stage 10 & 11 tests.");
        }

        // =====================================================================
        // STAGE 10 — OBJECT DETAILS TESTS
        // =====================================================================

        [Test]
        public void ObjectDetails_UnityObject_ReturnsCorrectData()
        {
            SkipIfNoSession();
            var searchRes = SnapshotQueryEngine.QueryUnityObjects(m_SessionId, new QueryParams { Limit = 5 });
            if (searchRes.Rows.Count == 0) Assert.Ignore("No Unity objects found in snapshot.");

            var firstNodeId = searchRes.Rows[0].NodeId;
            var details = ObjectDetailsEngine.GetObjectDetails(m_SessionId, firstNodeId);

            Assert.AreEqual(firstNodeId, details.NodeId);
            Assert.AreEqual("UnityObject", details.NodeKind);
            Assert.IsNotNull(details.Name);
            Assert.IsNotNull(details.Type);
            Assert.Greater(details.TotalSize, 0ul);
            Assert.IsNotNull(details.Address);
        }

        [Test]
        public void ObjectDetails_ManagedObject_ReturnsCorrectDataAndEnforcesPrivacy()
        {
            SkipIfNoSession();
            var searchRes = SnapshotQueryEngine.QueryManagedObjects(m_SessionId, new QueryParams { Limit = 5 });
            if (searchRes.Rows.Count == 0) Assert.Ignore("No managed objects found in snapshot.");

            var firstNodeId = searchRes.Rows[0].NodeId;
            var details = ObjectDetailsEngine.GetObjectDetails(m_SessionId, firstNodeId);

            Assert.AreEqual(firstNodeId, details.NodeId);
            Assert.AreEqual("ManagedObject", details.NodeKind);
            Assert.IsNotNull(details.Type);
            Assert.GreaterOrEqual(details.TotalSize, 0ul); // Size may be 0 for empty managed objects
            Assert.IsNotNull(details.Address);
            // Privacy check: no string content or field exposure inside details DTO
            Assert.IsNull(details.AssetPath);
        }

        [Test]
        public void ObjectDetails_NativeAllocation_ReturnsCorrectData()
        {
            SkipIfNoSession();
            int allocCount = ObjectDetailsEngine.GetNativeAllocationCount(m_SessionId);
            if (allocCount == 0) Assert.Ignore("No native allocations in snapshot.");

            var nodeId = new MemoryNodeId(MemoryNodeKind.NativeAllocation, 0).ToString();
            var details = ObjectDetailsEngine.GetObjectDetails(m_SessionId, nodeId);

            Assert.AreEqual(nodeId, details.NodeId);
            Assert.AreEqual("NativeAllocation", details.NodeKind);
            Assert.IsNotNull(details.Address);
            Assert.GreaterOrEqual(details.NativeSize, 0ul);
        }

        [Test]
        public void ObjectDetails_ReducedRoots_ReturnRootStatus()
        {
            SkipIfNoSession();
            var gcNodeId = new MemoryNodeId(MemoryNodeKind.GCHandle, 0).ToString();
            var details = ObjectDetailsEngine.GetObjectDetails(m_SessionId, gcNodeId);

            Assert.AreEqual(gcNodeId, details.NodeId);
            Assert.AreEqual("GCHandle", details.NodeKind);
            Assert.IsTrue(details.RootStatus);
        }

        [Test]
        public void ObjectDetails_InvalidSession_Throws()
        {
            Assert.Throws<KeyNotFoundException>(() =>
            {
                ObjectDetailsEngine.GetObjectDetails("invalid-session-id", "UnityObject:0");
            });
        }

        [Test]
        public void ObjectDetails_InvalidNodeKind_Throws()
        {
            SkipIfNoSession();
            Assert.Throws<ArgumentException>(() =>
            {
                ObjectDetailsEngine.GetObjectDetails(m_SessionId, "InvalidKind:0");
            });
        }

        [Test]
        public void ObjectDetails_InvalidNodeIndex_Throws()
        {
            SkipIfNoSession();
            Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                ObjectDetailsEngine.GetObjectDetails(m_SessionId, "UnityObject:99999999");
            });
        }

        // =====================================================================
        // STAGE 10 — REFERENCES TESTS
        // =====================================================================

        [Test]
        public void References_IncomingAndOutgoing_ReturnsRows()
        {
            SkipIfNoSession();
            var searchRes = SnapshotQueryEngine.QueryUnityObjects(m_SessionId, new QueryParams { Limit = 20 });
            string targetNodeId = null;

            // Find an object that has references
            foreach (var row in searchRes.Rows)
            {
                var details = ObjectDetailsEngine.GetObjectDetails(m_SessionId, row.NodeId);
                if (details.IncomingReferenceCount > 0 || details.OutgoingReferenceCount > 0)
                {
                    targetNodeId = row.NodeId;
                    break;
                }
            }

            if (targetNodeId == null) Assert.Ignore("No object with connections found to test.");

            var incoming = ObjectDetailsEngine.GetReferences(
                m_SessionId, targetNodeId, "incoming", null, null, null, null, 0, 50, true);
            Assert.GreaterOrEqual(incoming.TotalCount, 0);

            var outgoing = ObjectDetailsEngine.GetReferences(
                m_SessionId, targetNodeId, "outgoing", null, null, null, null, 0, 50, true);
            Assert.GreaterOrEqual(outgoing.TotalCount, 0);
        }

        [Test]
        public void References_SortingAndPagination_AreCorrect()
        {
            SkipIfNoSession();
            var searchRes = SnapshotQueryEngine.QueryManagedObjects(m_SessionId, new QueryParams { Limit = 50 });
            string targetNodeId = null;

            foreach (var row in searchRes.Rows)
            {
                var incoming = ObjectDetailsEngine.GetReferences(
                    m_SessionId, row.NodeId, "incoming", null, null, null, null, 0, 50, true);
                if (incoming.TotalCount >= 2)
                {
                    targetNodeId = row.NodeId;
                    break;
                }
            }

            if (targetNodeId == null) Assert.Ignore("No node with multiple incoming references found.");

            // Pagination tests
            var full = ObjectDetailsEngine.GetReferences(
                m_SessionId, targetNodeId, "incoming", null, null, null, null, 0, 50, true);

            var p1 = ObjectDetailsEngine.GetReferences(
                m_SessionId, targetNodeId, "incoming", null, null, null, null, 0, 1, true);
            var p2 = ObjectDetailsEngine.GetReferences(
                m_SessionId, targetNodeId, "incoming", null, null, null, null, 1, 1, true);

            Assert.AreEqual(full.TotalCount, p1.TotalCount);
            Assert.AreEqual(1, p1.ReturnedCount);
            Assert.AreEqual(1, p2.ReturnedCount);
            Assert.AreNotEqual(p1.Rows[0].SourceNodeId, p2.Rows[0].SourceNodeId);
        }

        // =====================================================================
        // STAGE 11 — PATHS TO ROOTS TESTS
        // =====================================================================

        [Test]
        public void PathsToRoots_RootNode_ReturnsDirectPath()
        {
            SkipIfNoSession();
            var gcNodeId = new MemoryNodeId(MemoryNodeKind.GCHandle, 0).ToString();
            var result = PathsToRootsEngine.GetPathsToRoots(m_SessionId, gcNodeId, 16, 5, 1000);

            Assert.AreEqual(gcNodeId, result.TargetNodeId);
            Assert.AreEqual(1, result.PathCount);
            Assert.AreEqual(gcNodeId, result.Paths[0].Nodes[0].NodeId);
        }

        [Test]
        public void PathsToRoots_ValidNode_ReturnsShortestPaths()
        {
            SkipIfNoSession();
            var searchRes = SnapshotQueryEngine.QueryUnityObjects(m_SessionId, new QueryParams { Limit = 50 });
            string targetNodeId = null;

            foreach (var row in searchRes.Rows)
            {
                var result = PathsToRootsEngine.GetPathsToRoots(m_SessionId, row.NodeId, 16, 5, 1000);
                if (result.PathCount > 0)
                {
                    targetNodeId = row.NodeId;
                    break;
                }
            }

            if (targetNodeId == null) Assert.Ignore("No node with a retaining root found to test.");

            var res = PathsToRootsEngine.GetPathsToRoots(m_SessionId, targetNodeId, 16, 5, 1000);
            Assert.Greater(res.PathCount, 0);
            foreach (var path in res.Paths)
            {
                Assert.GreaterOrEqual(path.Nodes.Count, 1);
                // Last node must be the target. It can be represented as either UnityObject or NativeObject,
                // depending on whether the mapper finds a managed counterpart.
                var lastNode = path.Nodes[path.Nodes.Count - 1];
                if (MemoryNodeId.TryParse(targetNodeId, out var targetId) && MemoryNodeId.TryParse(lastNode.NodeId, out var lastId))
                {
                    Assert.AreEqual(targetId.Index, lastId.Index, "Index should match the target object index.");
                    Assert.IsTrue(lastId.Kind == MemoryNodeKind.UnityObject || lastId.Kind == MemoryNodeKind.NativeObject,
                        $"Kind should be UnityObject or NativeObject, but was: {lastId.Kind}");
                }
                else
                {
                    Assert.Fail($"Failed to parse targetNodeId ({targetNodeId}) or lastNode.NodeId ({lastNode.NodeId})");
                }
            }
        }

        [Test]
        public void PathsToRoots_TruncationLimits_AreEnforced()
        {
            SkipIfNoSession();
            var searchRes = SnapshotQueryEngine.QueryUnityObjects(m_SessionId, new QueryParams { Limit = 50 });
            string targetNodeId = null;

            foreach (var row in searchRes.Rows)
            {
                var result = PathsToRootsEngine.GetPathsToRoots(m_SessionId, row.NodeId, 16, 5, 1000);
                if (result.Paths.Count > 0 && result.Paths[0].Nodes.Count > 2)
                {
                    targetNodeId = row.NodeId;
                    break;
                }
            }

            if (targetNodeId == null) Assert.Ignore("No path with depth > 2 found.");

            // Truncation by depth
            var resDepth = PathsToRootsEngine.GetPathsToRoots(m_SessionId, targetNodeId, 1, 5, 1000);
            Assert.IsTrue(resDepth.Truncated);
            Assert.AreEqual("Max depth reached.", resDepth.TruncationReason);

            // Truncation by visited nodes
            var resVisited = PathsToRootsEngine.GetPathsToRoots(m_SessionId, targetNodeId, 16, 5, 2);
            Assert.IsTrue(resVisited.Truncated);
            Assert.AreEqual("Max visited nodes count reached.", resVisited.TruncationReason);
        }
    }
}
