# Changelog

All notable changes to this project will be documented in this file.

## [0.3.0] - 2026-07-11
### Added
- `memoryprofiler-object-details` tool to inspect detailed properties of individual native, managed, and allocation nodes.
- `memoryprofiler-references` tool to trace incoming and outgoing references for nodes with pagination and sorting.
- `memoryprofiler-paths-to-roots` tool to compute shortest paths to retaining roots using bounded BFS traversal with cycle detection.
- `memoryprofiler-export` tool to serialize snapshot sessions into versioned JSON memory profiles (Summary, ComparisonBaseline, and Detailed modes).
- Extended `memoryprofiler-diff` tool to support arbitrary combinations of SnapshotSession and ProfileFile inputs, and added the detailed `unityObjects` matching diff domain with 4-pass asset matching.
- `memoryprofiler-capture` tool to asynchronously capture new memory snapshots via Unity's public API, supporting preset flags and profiler target validation.
- Stage 10, 11, 12, and 13 automated EditMode unit tests (26 new test cases).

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