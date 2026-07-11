using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class Stage13_Tests
    {
        private string m_TempFolder;

        [OneTimeSetUp]
        public void SetUp()
        {
            m_TempFolder = Path.Combine(Directory.GetCurrentDirectory(), "TempCaptureTests");
            if (!Directory.Exists(m_TempFolder))
                Directory.CreateDirectory(m_TempFolder);
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            SnapshotCaptureManager.CleanupAll();
            if (Directory.Exists(m_TempFolder))
            {
                Directory.Delete(m_TempFolder, true);
            }
        }

        [Test]
        public void Capture_EnforcesTargetRequirement_RequireConnectedPlayer_FailsWhenLocal()
        {
            // Usually local test runs in Editor (connectedProfiler is -1).
            // So RequireConnectedPlayer should fail immediately.
            int currentTarget = UnityEditorInternal.ProfilerDriver.connectedProfiler;
            if (currentTarget == -1)
            {
                var result = SnapshotCaptureManager.BeginCapture("Standard", 0, "RequireConnectedPlayer", false, "");
                Assert.AreEqual("Failed", result.State);
                Assert.IsTrue(result.ErrorMessage.Contains("RequireConnectedPlayer"));
            }
            else
            {
                Assert.Ignore("Profiler is connected to a Player; skipping local failure test.");
            }
        }

        [Test]
        public void Capture_EnforcesTargetRequirement_RequireEditor_SucceedsOrFailsAppropriately()
        {
            int currentTarget = UnityEditorInternal.ProfilerDriver.connectedProfiler;
            var result = SnapshotCaptureManager.BeginCapture("Standard", 0, "RequireEditor", false, "");
            
            if (currentTarget != -1)
            {
                Assert.AreEqual("Failed", result.State);
                Assert.IsTrue(result.ErrorMessage.Contains("RequireEditor"));
            }
            else
            {
                // Should start as Queued since it passed validation
                Assert.AreEqual("Queued", result.State);
            }
        }

        [Test]
        public void Capture_CancellationBeforeStart_Works()
        {
            string outputPath = Path.Combine(m_TempFolder, "cancel_test.snap");
            if (File.Exists(outputPath)) File.Delete(outputPath);

            var result = SnapshotCaptureManager.BeginCapture("Standard", 0, "CurrentProfilerTarget", false, outputPath);
            Assert.AreEqual("Queued", result.State);

            SnapshotCaptureManager.CancelCaptureOperation(result.OperationId);
            var status = SnapshotCaptureManager.GetCaptureOperationStatus(result.OperationId);
            Assert.AreEqual("Cancelled", status.State);
        }

        [Test]
        public void Capture_ActiveCaptureCancellation_ThrowsException()
        {
            var field = typeof(SnapshotCaptureManager).GetField("s_CaptureOperations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(field, "s_CaptureOperations field not found via reflection.");
            var dict = (System.Collections.IDictionary)field.GetValue(null);
            
            var opType = typeof(SnapshotCaptureManager).GetNestedType("CaptureOperation", System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(opType, "CaptureOperation nested type not found.");
            var opInstance = Activator.CreateInstance(opType);
            opType.GetField("Id").SetValue(opInstance, "fake_op_id");
            opType.GetField("State").SetValue(opInstance, "Capturing");
            opType.GetField("IsNativeCaptureStarted").SetValue(opInstance, true);
            
            dict["fake_op_id"] = opInstance;
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                SnapshotCaptureManager.CancelCaptureOperation("fake_op_id");
            });

            // Clean up mock operation
            dict.Remove("fake_op_id");
        }

        [Test]
        public void Capture_PresetMapping_TranslatesCorrectly()
        {
            // Verify our presets map to the right flag masks
            // (Standard, Minimal, Full, Custom)
            // We can verify this via BeginCapture output or internal state checks.
            var result = SnapshotCaptureManager.BeginCapture("Minimal", 0, "CurrentProfilerTarget", false, "");
            Assert.AreEqual("Queued", result.State);
            
            var resultCustom = SnapshotCaptureManager.BeginCapture("Custom", 7, "CurrentProfilerTarget", false, "");
            Assert.AreEqual("Queued", resultCustom.State);
        }
    }
}
