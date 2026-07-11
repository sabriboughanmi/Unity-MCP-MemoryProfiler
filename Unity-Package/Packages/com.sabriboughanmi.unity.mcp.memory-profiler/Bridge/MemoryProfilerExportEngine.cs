using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Unity.MemoryProfiler.Editor;
using Unity.MemoryProfiler.Editor.Format.QueriedSnapshot;

namespace SabriBoughanmi.UnityMCP.MemoryProfiler.Bridge
{
    public static class MemoryProfilerExportEngine
    {
        public static string ExportProfile(string sessionId, string mode, string outputPath, bool overwrite, ExportLimitsDto limits)
        {
            var session = SnapshotSessionManager.GetSession(sessionId);
            if (session == null)
                throw new KeyNotFoundException($"Session '{sessionId}' not found.");

            var cs = session.Snapshot;
            var meta = cs.MetaData;

            if (string.IsNullOrEmpty(outputPath))
            {
                string folder = Path.Combine(Directory.GetCurrentDirectory(), "MemoryProfilerExports");
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                    // Create local .gitignore to ignore everything except .meta
                    File.WriteAllText(Path.Combine(folder, ".gitignore"), "*\n!.gitignore\n");
                }
                outputPath = Path.Combine(folder, $"MemoryProfiler_Profile_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json");
            }
            else
            {
                outputPath = Path.GetFullPath(outputPath);
                string dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }

            if (File.Exists(outputPath) && !overwrite)
            {
                throw new IOException($"File already exists at '{outputPath}' and overwrite is disabled.");
            }

            if (limits == null)
            {
                limits = new ExportLimitsDto();
            }

            var jsonDto = new MemoryProfileJsonDto
            {
                schemaVersion = "1.0.0",
                profileId = Guid.NewGuid().ToString(),
                generatedAtUtc = DateTime.UtcNow.ToString("o"),
                snapshotFilename = Path.GetFileName(session.FilePath),
                unityVersion = meta?.UnityVersion ?? "Unknown",
                targetPlatform = $"{meta?.Platform} {meta?.PlatformExtra}".Trim(),
                requestedProfileMode = mode,
                limits = limits,
                domainCompleteness = new DomainCompletenessDto(),
                identityResolutionContext = new IdentityResolutionContextDto
                {
                    assetDatabaseAvailable = true,
                    projectName = UnityEngine.Application.productName,
                    identityResolutionPerformed = (mode == "Detailed")
                }
            };

            // 1. Summary
            if (mode == "Summary" || mode == "ComparisonBaseline" || mode == "Detailed")
            {
                var summaryRes = SnapshotQueryEngine.QuerySummary(sessionId, new QueryParams { Limit = 999999 });
                jsonDto.summary = ConvertRows(summaryRes.Rows);
                jsonDto.domainCompleteness.summary = "Complete";
            }
            else
            {
                jsonDto.domainCompleteness.summary = "NotRequested";
            }

            // 2. ComparisonBaseline and Detailed domains
            if (mode == "ComparisonBaseline" || mode == "Detailed")
            {
                // Native Memory Labels
                var labelsRes = SnapshotQueryEngine.QueryNativeMemoryLabels(sessionId, new QueryParams { Limit = 999999 });
                jsonDto.nativeLabels = ConvertRows(labelsRes.Rows);
                jsonDto.domainCompleteness.nativeLabels = "Complete";

                // Native Types
                var nativeTypesRes = SnapshotQueryEngine.QueryNativeTypes(sessionId, new QueryParams { Limit = 999999 });
                jsonDto.nativeTypes = ConvertRows(nativeTypesRes.Rows);
                jsonDto.domainCompleteness.nativeTypes = "Complete";

                // Native Regions
                var regionsRes = SnapshotQueryEngine.QueryNativeRegions(sessionId, new QueryParams { Limit = 999999 });
                jsonDto.nativeRegions = ConvertRows(regionsRes.Rows);
                jsonDto.domainCompleteness.nativeRegions = "Complete";

                // Managed Types
                var managedTypesRes = SnapshotQueryEngine.QueryManagedTypes(sessionId, new QueryParams { Limit = 999999 });
                jsonDto.managedTypes = ConvertRows(managedTypesRes.Rows);
                jsonDto.domainCompleteness.managedTypes = "Complete";

                // Unity Object Types
                var unityObjectTypesRes = SnapshotQueryEngine.QueryUnityObjectTypes(sessionId, new QueryParams { Limit = 999999 });
                jsonDto.unityObjectTypes = ConvertRows(unityObjectTypesRes.Rows);
                jsonDto.domainCompleteness.unityObjectTypes = "Complete";

                // Allocation Sites
                if (limits.includeAllocationSites)
                {
                    var sitesRes = SnapshotQueryEngine.QueryNativeAllocationSites(sessionId, new QueryParams { Limit = 999999 });
                    if (sitesRes.Rows != null && sitesRes.Rows.Count > 0)
                    {
                        jsonDto.allocationSites = ConvertRows(sitesRes.Rows);
                        jsonDto.domainCompleteness.allocationSites = "Complete";
                    }
                    else
                    {
                        jsonDto.domainCompleteness.allocationSites = "Unavailable";
                    }
                }
                else
                {
                    jsonDto.domainCompleteness.allocationSites = "NotRequested";
                }
            }
            else
            {
                jsonDto.domainCompleteness.nativeLabels = "NotRequested";
                jsonDto.domainCompleteness.nativeTypes = "NotRequested";
                jsonDto.domainCompleteness.nativeRegions = "NotRequested";
                jsonDto.domainCompleteness.managedTypes = "NotRequested";
                jsonDto.domainCompleteness.unityObjectTypes = "NotRequested";
                jsonDto.domainCompleteness.allocationSites = "NotRequested";
            }

            // 3. Detailed individual objects
            if (mode == "Detailed")
            {
                // Unity Objects
                if (limits.includeUnityObjects)
                {
                    var uRes = SnapshotQueryEngine.QueryUnityObjects(sessionId, new QueryParams { Limit = limits.maxObjectsPerDomain });
                    jsonDto.unityObjects = new List<DetailedObjectJsonDto>();
                    foreach (var row in uRes.Rows)
                    {
                        if (row.Size < limits.minimumObjectSizeBytes) continue;

                        var detailObj = new DetailedObjectJsonDto
                        {
                            nodeId = row.NodeId,
                            name = row.Name,
                            size = row.Size,
                            type = row.Assembly,
                            address = row.Address
                        };

                        // Resolve asset identity on main thread (which we are on)
                        if (MemoryNodeId.TryParse(row.NodeId, out var nodeId))
                        {
                            if (nodeId.Kind == MemoryNodeKind.UnityObject)
                            {
                                int instanceId = 0;
                                if (!string.IsNullOrEmpty(row.Extra) && row.Extra.StartsWith("InstanceId:"))
                                {
                                    int.TryParse(row.Extra.Substring("InstanceId:".Length), out instanceId);
                                }
                                if (instanceId != 0)
                                {
                                    var identity = ResolveAssetIdentity(instanceId);
                                    detailObj.guid = identity.guid;
                                    detailObj.localFileId = identity.localFileId;
                                    detailObj.path = identity.path;
                                    detailObj.identitySource = identity.identitySource;
                                    detailObj.isPersistent = identity.isPersistent;
                                    detailObj.type = identity.type ?? detailObj.type;
                                }
                            }
                        }

                        jsonDto.unityObjects.Add(detailObj);
                    }
                    jsonDto.domainCompleteness.unityObjects = uRes.Rows.Count >= limits.maxObjectsPerDomain ? "Truncated" : "Complete";
                }
                else
                {
                    jsonDto.domainCompleteness.unityObjects = "NotRequested";
                }

                // Managed Objects
                if (limits.includeManagedObjects)
                {
                    var mRes = SnapshotQueryEngine.QueryManagedObjects(sessionId, new QueryParams { Limit = limits.maxObjectsPerDomain });
                    jsonDto.managedObjects = new List<DetailedManagedObjectJsonDto>();
                    foreach (var row in mRes.Rows)
                    {
                        if (row.Size < limits.minimumObjectSizeBytes) continue;

                        jsonDto.managedObjects.Add(new DetailedManagedObjectJsonDto
                        {
                            nodeId = row.NodeId,
                            type = row.Assembly,
                            size = row.Size,
                            address = row.Address
                        });
                    }
                    jsonDto.domainCompleteness.managedObjects = mRes.Rows.Count >= limits.maxObjectsPerDomain ? "Truncated" : "Complete";
                }
                else
                {
                    jsonDto.domainCompleteness.managedObjects = "NotRequested";
                }
            }
            else
            {
                jsonDto.domainCompleteness.unityObjects = "NotRequested";
                jsonDto.domainCompleteness.managedObjects = "NotRequested";
            }

            string json = JsonUtility.ToJson(jsonDto, true);
            File.WriteAllText(outputPath, json, System.Text.Encoding.UTF8);

            return outputPath;
        }

        private static List<ProfileRowJsonDto> ConvertRows(List<QueryRowDto> rows)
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

        public struct AssetIdentityDto
        {
            public string guid;
            public string localFileId;
            public string path;
            public string type;
            public string identitySource;
            public bool isPersistent;
        }

        public static AssetIdentityDto ResolveAssetIdentity(int instanceId)
        {
            var result = new AssetIdentityDto();
            if (instanceId == 0) return result;

            // Must run on main thread
            var obj = UnityEditor.EditorUtility.InstanceIDToObject(instanceId);
            if (obj == null) return result;

            result.isPersistent = UnityEditor.EditorUtility.IsPersistent(obj);
            if (result.isPersistent)
            {
                if (UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long localId))
                {
                    result.guid = guid;
                    result.localFileId = localId.ToString();
                    result.identitySource = "AssetDatabase";
                }
                result.path = UnityEditor.AssetDatabase.GetAssetPath(obj);
                result.type = obj.GetType().FullName;
            }

            return result;
        }
    }

    [Serializable]
    public class MemoryProfileJsonDto
    {
        public string schemaVersion;
        public string profileId;
        public string generatedAtUtc;
        public string snapshotFilename;
        public string unityVersion;
        public string targetPlatform;
        public string requestedProfileMode;
        public ExportLimitsDto limits;
        public DomainCompletenessDto domainCompleteness;
        public IdentityResolutionContextDto identityResolutionContext;

        public List<ProfileRowJsonDto> summary;
        public List<ProfileRowJsonDto> nativeLabels;
        public List<ProfileRowJsonDto> nativeTypes;
        public List<ProfileRowJsonDto> nativeRegions;
        public List<ProfileRowJsonDto> managedTypes;
        public List<ProfileRowJsonDto> unityObjectTypes;
        public List<ProfileRowJsonDto> allocationSites;

        public List<DetailedObjectJsonDto> unityObjects;
        public List<DetailedManagedObjectJsonDto> managedObjects;
    }

    [Serializable]
    public class DomainCompletenessDto
    {
        public string summary;
        public string nativeLabels;
        public string nativeTypes;
        public string nativeRegions;
        public string managedTypes;
        public string unityObjectTypes;
        public string allocationSites;
        public string unityObjects;
        public string managedObjects;
    }

    [Serializable]
    public class IdentityResolutionContextDto
    {
        public bool assetDatabaseAvailable;
        public bool identityResolutionPerformed;
        public string projectName;
    }

    [Serializable]
    public class ExportLimitsDto
    {
        public bool includeUnityObjects = true;
        public bool includeManagedObjects = true;
        public bool includeAllocationSites = true;
        public ulong minimumObjectSizeBytes = 0;
        public int maxObjectsPerDomain = 10000;
    }

    [Serializable]
    public class ProfileRowJsonDto
    {
        public string Key;
        public long Count;
        public ulong Size;
        public ulong CommittedSize;
        public ulong ResidentSize;
        public string Extra;
    }

    [Serializable]
    public class DetailedObjectJsonDto
    {
        public string nodeId;
        public string name;
        public ulong size;
        public string type;
        public string address;
        public string guid;
        public string localFileId;
        public string path;
        public string identitySource;
        public bool isPersistent;
    }

    [Serializable]
    public class DetailedManagedObjectJsonDto
    {
        public string nodeId;
        public string type;
        public ulong size;
        public string address;
    }
}
