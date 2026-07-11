using System;
using System.IO;
using NUnit.Framework;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class DiffEngineTests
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
                Assert.Ignore("Test snapshot not available — skipping diff engine tests.");
        }

        [Test]
        public void DiffSummary_IdenticalSnapshots_HasZeroDeltas()
        {
            SkipIfNoSession();
            var result = SnapshotDiffEngine.Diff(m_SessionId, m_SessionId, "summary", new DiffParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0);
            foreach (var row in result.Rows)
            {
                Assert.AreEqual(0, row.CountDelta);
                Assert.AreEqual(0, row.ByteDelta);
                Assert.AreEqual(0, row.CommittedDelta);
                Assert.AreEqual(0, row.ResidentDelta);
            }
        }

        [Test]
        public void DiffNativeTypes_IdenticalSnapshots_HasZeroDeltas()
        {
            SkipIfNoSession();
            var result = SnapshotDiffEngine.Diff(m_SessionId, m_SessionId, "native-types", new DiffParams { Limit = 50 });
            Assert.Greater(result.TotalCount, 0);
            foreach (var row in result.Rows)
            {
                Assert.AreEqual(0, row.CountDelta);
                Assert.AreEqual(0, row.ByteDelta);
            }
        }

        [Test]
        public void Diff_InvalidSession_Throws()
        {
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() =>
            {
                SnapshotDiffEngine.Diff(m_SessionId, "invalid-after-session-id", "summary", new DiffParams { Limit = 10 });
            });
        }

        [Test]
        public void LabelFocusedDelta_ComparesSelectedLabelBetweenSnapshots()
        {
            SkipIfNoSession();
            var allLabels = SnapshotQueryEngine.QueryNativeMemoryLabels(m_SessionId, new QueryParams { Limit = 10 });
            if (allLabels.TotalCount == 0) Assert.Ignore("No memory labels found.");

            string targetLabel = allLabels.Rows[0].Name;

            var result = SnapshotDiffEngine.Diff(m_SessionId, m_SessionId, "allocation-sites", new DiffParams
            {
                LabelName = targetLabel,
                Limit = 50
            });

            Assert.IsNotNull(result);
            foreach (var row in result.Rows)
            {
                Assert.AreEqual(0, row.CountDelta);
                Assert.AreEqual(0, row.ByteDelta);
            }
        }
    }
}
