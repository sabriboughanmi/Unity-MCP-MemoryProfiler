using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.Tests
{
    public class Stage12_Tests
    {
        private static string TestSnapshotPath => Path.Combine(UnityEngine.Application.dataPath, "../MemoryCaptures/test memory 1.snap");
        private string m_SessionId;
        private string m_TempFolder;

        [OneTimeSetUp]
        public void LoadSnapshot()
        {
            m_TempFolder = Path.Combine(Directory.GetCurrentDirectory(), "TempMemoryProfilerTests");
            if (!Directory.Exists(m_TempFolder))
                Directory.CreateDirectory(m_TempFolder);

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

            if (Directory.Exists(m_TempFolder))
            {
                Directory.Delete(m_TempFolder, true);
            }
        }

        private void SkipIfNoSession()
        {
            if (m_SessionId == null)
                Assert.Ignore("Test snapshot not available — skipping Stage 12 tests.");
        }

        [Test]
        public void Export_SummaryMode_SavesCompactSchemaAndValidates()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "summary_profile.json");
            if (File.Exists(path)) File.Delete(path);

            var limits = new ExportLimitsDto();
            string actualPath = MemoryProfilerExportEngine.ExportProfile(m_SessionId, "Summary", path, false, limits);

            Assert.AreEqual(path, actualPath);
            Assert.IsTrue(File.Exists(path));

            string json = File.ReadAllText(path);
            var dto = JsonUtility.FromJson<MemoryProfileJsonDto>(json);

            Assert.IsNotNull(dto);
            Assert.AreEqual("1.0.0", dto.schemaVersion);
            Assert.AreEqual("Summary", dto.requestedProfileMode);
            Assert.IsNotNull(dto.profileId);
            Assert.IsNotNull(dto.generatedAtUtc);
            Assert.IsNotNull(dto.snapshotFilename);
            Assert.IsNotNull(dto.unityVersion);
            Assert.IsNotNull(dto.targetPlatform);

            Assert.AreEqual("Complete", dto.domainCompleteness.summary);
            Assert.AreEqual("NotRequested", dto.domainCompleteness.nativeLabels);
            Assert.AreEqual("NotRequested", dto.domainCompleteness.nativeTypes);

            Assert.IsNotNull(dto.summary);
            Assert.Greater(dto.summary.Count, 0);

            Assert.IsTrue(dto.nativeLabels == null || dto.nativeLabels.Count == 0);
            Assert.IsTrue(dto.unityObjects == null || dto.unityObjects.Count == 0);
        }

        [Test]
        public void Export_ComparisonBaselineMode_SavesRequiredDomains()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "baseline_profile.json");
            if (File.Exists(path)) File.Delete(path);

            var limits = new ExportLimitsDto();
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "ComparisonBaseline", path, false, limits);

            string json = File.ReadAllText(path);
            var dto = JsonUtility.FromJson<MemoryProfileJsonDto>(json);

            Assert.IsNotNull(dto);
            Assert.AreEqual("ComparisonBaseline", dto.requestedProfileMode);
            Assert.AreEqual("Complete", dto.domainCompleteness.summary);
            Assert.AreEqual("Complete", dto.domainCompleteness.nativeLabels);
            Assert.AreEqual("Complete", dto.domainCompleteness.nativeTypes);
            Assert.AreEqual("Complete", dto.domainCompleteness.nativeRegions);
            Assert.AreEqual("Complete", dto.domainCompleteness.managedTypes);
            Assert.AreEqual("Complete", dto.domainCompleteness.unityObjectTypes);

            Assert.IsNotNull(dto.nativeLabels);
            Assert.Greater(dto.nativeLabels.Count, 0);
            Assert.IsNotNull(dto.nativeTypes);
            Assert.Greater(dto.nativeTypes.Count, 0);
            Assert.IsNotNull(dto.nativeRegions);
            Assert.Greater(dto.nativeRegions.Count, 0);
            Assert.IsNotNull(dto.managedTypes);
            Assert.Greater(dto.managedTypes.Count, 0);
            Assert.IsNotNull(dto.unityObjectTypes);
            Assert.Greater(dto.unityObjectTypes.Count, 0);

            Assert.IsTrue(dto.unityObjects == null || dto.unityObjects.Count == 0);
        }

        [Test]
        public void Export_DetailedMode_EnforcesLimitsAndPrivacy()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "detailed_profile.json");
            if (File.Exists(path)) File.Delete(path);

            var limits = new ExportLimitsDto
            {
                includeUnityObjects = true,
                includeManagedObjects = true,
                maxObjectsPerDomain = 10,
                minimumObjectSizeBytes = 100
            };

            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "Detailed", path, false, limits);

            string json = File.ReadAllText(path);
            var dto = JsonUtility.FromJson<MemoryProfileJsonDto>(json);

            Assert.IsNotNull(dto);
            Assert.AreEqual("Detailed", dto.requestedProfileMode);

            // Bounded unityObjects check
            Assert.IsNotNull(dto.unityObjects);
            Assert.LessOrEqual(dto.unityObjects.Count, 10);
            foreach (var obj in dto.unityObjects)
            {
                Assert.GreaterOrEqual(obj.size, 100ul);
                Assert.IsNotNull(obj.nodeId);
                Assert.IsNotNull(obj.name);
                Assert.IsNotNull(obj.type);
            }

            // Bounded managedObjects check
            Assert.IsNotNull(dto.managedObjects);
            Assert.LessOrEqual(dto.managedObjects.Count, 10);
            foreach (var m in dto.managedObjects)
            {
                Assert.GreaterOrEqual(m.size, 100ul);
                Assert.IsNotNull(m.nodeId);
                Assert.IsNotNull(m.type);
            }
        }

        [Test]
        public void Export_OverwriteDisabled_ThrowsIOException()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "overwrite_test.json");
            if (File.Exists(path)) File.Delete(path);

            File.WriteAllText(path, "dummy data");
            Assert.Throws<IOException>(() =>
            {
                MemoryProfilerExportEngine.ExportProfile(m_SessionId, "Summary", path, false, new ExportLimitsDto());
            });
        }

        [Test]
        public void Export_OverwriteEnabled_SavesSuccessfully()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "overwrite_test.json");
            if (File.Exists(path)) File.Delete(path);

            File.WriteAllText(path, "dummy data");
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "Summary", path, true, new ExportLimitsDto());

            string content = File.ReadAllText(path);
            Assert.AreNotEqual("dummy data", content);
        }

        [Test]
        public void Diff_ProfileFileToProfileFile_Works()
        {
            SkipIfNoSession();
            string path1 = Path.Combine(m_TempFolder, "diff1.json");
            string path2 = Path.Combine(m_TempFolder, "diff2.json");

            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "ComparisonBaseline", path1, true, new ExportLimitsDto());
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "ComparisonBaseline", path2, true, new ExportLimitsDto());

            var p = new DiffParams { Limit = 50 };
            var result = SnapshotDiffEngine.Diff(path1, path2, "native-memory-labels", p);

            Assert.IsNotNull(result);
            Assert.Greater(result.TotalCount, 0);
            foreach (var row in result.Rows)
            {
                Assert.AreEqual(0, row.CountDelta);
                Assert.AreEqual(0, row.ByteDelta);
            }
        }

        [Test]
        public void Diff_ProfileFileToSession_Works()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "diff_session.json");
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "ComparisonBaseline", path, true, new ExportLimitsDto());

            var p = new DiffParams { Limit = 50 };
            var result = SnapshotDiffEngine.Diff(path, m_SessionId, "native-memory-labels", p);

            Assert.IsNotNull(result);
            Assert.Greater(result.TotalCount, 0);
        }

        [Test]
        public void Diff_SessionToProfileFile_Works()
        {
            SkipIfNoSession();
            string path = Path.Combine(m_TempFolder, "diff_session.json");
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "ComparisonBaseline", path, true, new ExportLimitsDto());

            var p = new DiffParams { Limit = 50 };
            var result = SnapshotDiffEngine.Diff(m_SessionId, path, "native-memory-labels", p);

            Assert.IsNotNull(result);
            Assert.Greater(result.TotalCount, 0);
        }

        [Test]
        public void Diff_UnityObjects_AssetMatching_Works()
        {
            SkipIfNoSession();
            string path1 = Path.Combine(m_TempFolder, "obj_diff1.json");
            string path2 = Path.Combine(m_TempFolder, "obj_diff2.json");

            var limits = new ExportLimitsDto { includeUnityObjects = true, maxObjectsPerDomain = 100 };
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "Detailed", path1, true, limits);
            MemoryProfilerExportEngine.ExportProfile(m_SessionId, "Detailed", path2, true, limits);

            var p = new DiffParams { Limit = 100 };
            var result = SnapshotDiffEngine.Diff(path1, path2, "unityObjects", p);

            Assert.IsNotNull(result);
            foreach (var row in result.Rows)
            {
                Assert.IsNotNull(row.MatchMethod);
                Assert.IsNotNull(row.MatchConfidence);
                Assert.AreEqual(0, row.ByteDelta);
            }
        }
    }
}
