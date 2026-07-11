using System.IO;
using NUnit.Framework;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class SnapshotLifecycleTests
    {
        private static string TestSnapshotPath => Path.Combine(UnityEngine.Application.dataPath, "../MemoryCaptures/test memory 1.snap");
        private static string DummyTextFilePath => Path.Combine(UnityEngine.Application.dataPath, "../Packages/com.sabriboughanmi.unity.mcp.memory-profiler/package.json");

        [SetUp]
        public void SetUp()
        {
            SnapshotSessionManager.CleanupAll();
        }

        [TearDown]
        public void TearDown()
        {
            SnapshotSessionManager.CleanupAll();
        }

        [Test]
        public void Load_WithInvalidPath_ReturnsFailedStatus()
        {
            var op = SnapshotSessionManager.BeginOpenSnapshot("/invalid/path/to/nothing.snap");
            Assert.AreEqual("Failed", op.State);
            Assert.IsTrue(op.ErrorMessage.Contains("File does not exist"));
        }

        [Test]
        public void Load_WithUnsupportedFileFormat_ReturnsFailedStatus()
        {
            var op = SnapshotSessionManager.BeginOpenSnapshot(DummyTextFilePath);
            Assert.AreEqual("Failed", op.State);
            Assert.IsTrue(op.ErrorMessage.Contains("Failed to open snapshot"));
        }

        [Test]
        public void Snapshot_FullLifecycle_LoadsMetadataAndSummaryThenCloses()
        {
            if (!File.Exists(TestSnapshotPath))
            {
                Assert.Ignore($"Test snapshot not found at '{TestSnapshotPath}', skipping lifecycle test.");
                return;
            }

            // 1. Begin Load
            var op = SnapshotSessionManager.BeginOpenSnapshot(TestSnapshotPath);
            Assert.AreNotEqual("Failed", op.State);
            Assert.AreNotEqual("Cancelled", op.State);
            string opId = op.OperationId;

            // 2. Advance Incremental Processing
            int safetyCounter = 0;
            float lastProgress = -1f;
            while (op.State != "Ready" && op.State != "Failed" && safetyCounter < 500)
            {
                op = SnapshotSessionManager.AdvanceOpenOperation(opId, 5);
                Assert.GreaterOrEqual(op.Progress, lastProgress, "Progress should increase or stay same.");
                lastProgress = op.Progress;
                safetyCounter++;
            }

            Assert.AreEqual("Ready", op.State, $"Loading snapshot failed: {op.ErrorMessage}");
            string sessionId = op.SessionId;
            Assert.IsNotNull(sessionId);

            // Verify active session list
            var sessions = SnapshotSessionManager.ListSessions();
            Assert.AreEqual(1, sessions.Count);
            Assert.AreEqual(sessionId, sessions[0].SessionId);
            Assert.AreEqual(TestSnapshotPath, sessions[0].FilePath);

            // 3. Verify Metadata
            var meta = SnapshotSessionManager.GetSnapshotMetadata(sessionId);
            Assert.IsFalse(string.IsNullOrEmpty(meta.UnityVersion));
            Assert.IsFalse(string.IsNullOrEmpty(meta.ProductName));

            // 4. Verify Summary
            var summary = SnapshotSessionManager.GetBasicSummary(sessionId);
            Assert.Greater(summary.Count, 0, "Summary should contain breakdown rows.");
            
            bool hasTotalMemory = false;
            foreach (var row in summary)
            {
                if (row.Committed > 0) hasTotalMemory = true;
            }
            Assert.IsTrue(hasTotalMemory, "Snapshot summary should have committed memory sizes.");

            // 5. Close Session
            SnapshotSessionManager.CloseSnapshot(sessionId);
            sessions = SnapshotSessionManager.ListSessions();
            Assert.AreEqual(0, sessions.Count);
        }

        [Test]
        public void Load_CanBeCancelled()
        {
            if (!File.Exists(TestSnapshotPath))
            {
                Assert.Ignore("Test snapshot not found, skipping cancellation test.");
                return;
            }

            var op = SnapshotSessionManager.BeginOpenSnapshot(TestSnapshotPath);
            string opId = op.OperationId;
            Assert.AreEqual("Opening", op.State);

            // Advance one step
            op = SnapshotSessionManager.AdvanceOpenOperation(opId, 1);
            Assert.AreEqual("Processing", op.State);

            // Cancel
            SnapshotSessionManager.CancelOpenOperation(opId);
            
            // Check status
            var status = SnapshotSessionManager.GetOpenOperationStatus(opId);
            Assert.AreEqual("Failed", status.State, "Cancelled operations should return Failed or Not Found when checked.");
        }

        [Test]
        public void Rejects_ThirdSimultaneousSession()
        {
            if (!File.Exists(TestSnapshotPath))
            {
                Assert.Ignore("Test snapshot not found, skipping 3-session limit test.");
                return;
            }

            // Load Session 1
            var op1 = SnapshotSessionManager.BeginOpenSnapshot(TestSnapshotPath);
            while (op1.State != "Ready" && op1.State != "Failed")
            {
                op1 = SnapshotSessionManager.AdvanceOpenOperation(op1.OperationId, 5);
            }
            Assert.AreEqual("Ready", op1.State);

            // Load Session 2
            var op2 = SnapshotSessionManager.BeginOpenSnapshot(TestSnapshotPath);
            while (op2.State != "Ready" && op2.State != "Failed")
            {
                op2 = SnapshotSessionManager.AdvanceOpenOperation(op2.OperationId, 5);
            }
            Assert.AreEqual("Ready", op2.State);

            // Try to load Session 3
            var op3 = SnapshotSessionManager.BeginOpenSnapshot(TestSnapshotPath);
            Assert.AreEqual("Failed", op3.State);
            Assert.IsTrue(op3.ErrorMessage.Contains("Maximum of 2 active sessions reached."));
        }
    }
}
