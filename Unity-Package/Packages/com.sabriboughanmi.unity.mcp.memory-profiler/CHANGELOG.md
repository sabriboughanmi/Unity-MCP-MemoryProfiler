# Changelog

All notable changes to this project will be documented in this file.

## [0.2.0] - 2026-07-11
### Added
- Memory node identity model (`MemoryNodeId` and `MemoryNodeKind`).
- Individual native Unity object queries (`unityObjects` domain) with session-scoped `NodeId`.
- Individual managed GC heap object queries (`managedObjects` domain) with session-scoped `NodeId`.
- Stage 9 automated EditMode unit tests (27 new test cases covering round-trips, sorting, pagination, and filters).
- Updated `memoryprofiler-capabilities` to advertise `unityObjects` and `managedObjects` domains.

## [0.1.0] - 2026-07-11
### Added
- Initial package structure for Unity MCP Memory Profiler.
- Configured Editor assembly SabriBoughanmi.UnityMCP.MemoryProfiler.Editor.
- Added package-version EditMode unit test.
- Added package metadata constants.