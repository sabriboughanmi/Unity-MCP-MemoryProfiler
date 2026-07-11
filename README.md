# Unity AI Memory Profiler

[![MCP](https://badge.mcpx.dev "MCP Server")](https://modelcontextprotocol.io/introduction)
[![Unity Editor](https://img.shields.io/badge/Unity-6000.3%2B-black?logo=unity)](https://unity.com/releases/editor/archive)
[![Stars](https://img.shields.io/github/stars/sabriboughanmi/Unity-MCP-MemoryProfiler)](https://github.com/sabriboughanmi/Unity-MCP-MemoryProfiler/stargazers)
[![License](https://img.shields.io/github/license/sabriboughanmi/Unity-MCP-MemoryProfiler)](LICENSE)

AI-powered tools for the Unity Memory Profiler workflow. Open, inspect, search, and compare Unity Memory Profiler `.snap` files directly through natural-language commands.

Analyze memory summaries, native memory labels, native allocations, memory regions, root allocations, managed types, Unity object types, allocation sites, and native call stacks without manually navigating large snapshot tables.

Ideal for investigating memory growth, comparing before-and-after captures, identifying expensive native allocation paths, and assisting with Unity memory optimization.

Built on top of [Unity-MCP / AI Game Developer](https://github.com/IvanMurzak/Unity-MCP) and Unity's official [Memory Profiler](https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.1/manual/index.html) package.

---

## What can it do?

| Capability           | Description                                                          |
| -------------------- | -------------------------------------------------------------------- |
| Open snapshots       | Open existing Unity Memory Profiler `.snap` files                    |
| Reusable sessions    | Process a snapshot once and query it repeatedly                      |
| Memory summaries     | Inspect high-level native, managed, committed, and resident memory   |
| Native memory labels | Find and analyze memory assigned to Unity native labels              |
| Native allocations   | Filter and inspect allocations by size, label, region, root, or site |
| Allocation sites     | Calculate allocation counts and allocated bytes per native call path |
| Native call stacks   | Resolve captured native call stacks when symbols are available       |
| Managed types        | Group managed heap usage by managed type                             |
| Unity object types   | Group Unity object memory by type                                    |
| Snapshot comparison  | Compare two snapshots and find the largest increases or decreases    |
| Query controls       | Search, filter, sort, and paginate large snapshot datasets           |
| Safe lifecycle       | List, cancel, and close snapshot sessions and operations             |

---

## Example AI requests

* `Open the snapshot at "Assets/MemoryCaptures/Gameplay.snap" and show me its memory summary.`
* `Show the 20 largest native memory labels in this snapshot.`
* `Investigate the native memory label "Texture" and group its allocations by allocation site.`
* `For each allocation site of label "Shader", show the allocation count, total allocated bytes, and native call stack when available.`
* `Compare MainMenu.snap and Gameplay.snap and show the largest memory increases.`
* `Close all snapshot sessions after the investigation.`

---

## How it works

```text
.snap file
    ↓
Open and process snapshot (incrementally to avoid blocking the Editor)
    ↓
Receive a reusable session ID
    ↓
Run focused queries or comparisons
    ↓
Close the session and release its resources
```

Large snapshots are processed incrementally to keep the Unity Editor responsive. Once loaded, the session ID is returned to the AI client and supplied to all subsequent query and comparison tools.

### Closing a session
To free native memory when an investigation is done:
1. Ask the AI or query active sessions to get the session ID.
2. Invoke the close-snapshot tool with that ID.
3. List active sessions to confirm the session has been disposed.

---

## Memory Profiler MCP tools

| MCP tool | Purpose |
| --- | --- |
| `memoryprofiler-capabilities` | List all available Memory Profiler MCP tools, query domains, and structured error codes. |
| `memoryprofiler-begin-open-snapshot` | Initiate opening a memory snapshot file (.snap) asynchronously. |
| `memoryprofiler-advance-open-operation` | Advance the incremental post-processing of an open snapshot operation. |
| `memoryprofiler-get-open-operation-status` | Check the loading state and progress of an active snapshot open operation. |
| `memoryprofiler-cancel-open-operation` | Cancel a pending snapshot load and release resources. |
| `memoryprofiler-list-sessions` | List all active/loaded snapshot sessions. |
| `memoryprofiler-get-snapshot-metadata` | Get target info and memory overview metadata for a loaded snapshot. |
| `memoryprofiler-get-basic-summary` | Get the primary memory breakdown summary (committed, resident size, count) by category. |
| `memoryprofiler-search` | Search memory data within a loaded snapshot by domain with pagination, sorting, and filters. |
| `memoryprofiler-diff` | Compare two loaded memory snapshot sessions or exported JSON profiles (before/after) and return deltas for a specific domain. |
| `memoryprofiler-object-details` | Get detailed information for a specific memory object (UnityObject, ManagedObject, NativeObject, NativeAllocation, etc.) using its NodeId. |
| `memoryprofiler-references` | Get incoming or outgoing references (one-hop connections) for a specific memory object. |
| `memoryprofiler-paths-to-roots` | Find paths from retaining roots (GC handles, static fields, native roots) to a target memory object using bounded traversal. |
| `memoryprofiler-export` | Export a versioned, compact JSON memory profile from a snapshot session for long-term storage or build comparison. |
| `memoryprofiler-capture` | Capture a new memory snapshot asynchronously using Unity's public MemoryProfiler API. |
| `memoryprofiler-close-snapshot` | Close and unload a loaded snapshot session, freeing native memory. |

---

## Supported query domains

The `memoryprofiler-search` and `memoryprofiler-diff` tools support the following query domains:

* `summary` — category-level totals (Native, Managed, Graphics, etc.)
* `native-memory-labels` — named native allocator label buckets
* `native-allocations` — individual native heap allocations
* `native-types` — aggregated size/count per native C++ type
* `native-regions` — native memory regions with base address and allocation count
* `managed-types` — all managed .NET types with assembly info
* `unity-object-types` — aggregated size/count per Unity object type
* `native-root-allocations` — allocation sizes aggregated by root reference
* `native-allocation-sites` — allocation sites index mapped to memory label
* `native-callstacks` — call stack symbols and stack traces
* `unityObjects` — individual native Unity objects (Texture2D, Mesh, Material, etc.) with session-scoped NodeId
* `managedObjects` — individual managed GC heap objects with session-scoped NodeId

*Note: Some domains (such as allocation-sites and native call stacks) depend on whether they were enabled and captured during snapshot recording.*

---

## Investigating a native memory label

Any captured native memory label (e.g., `SerializationCommandCache`, `Texture`, `Shader`) can be investigated dynamically using the generic search and filter parameters:

```text
Select label
    ↓
Filter matching allocations
    ↓
Calculate count and total bytes
    ↓
Group allocations by region
    ↓
Group allocations by root allocation
    ↓
Group allocations by allocation site
    ↓
Calculate bytes per allocation site
    ↓
Resolve call stacks (if captured)
    ↓
Compare between snapshots
```

> **Note on Aggregation**: The reported total allocated memory belongs to the complete allocation site or call path. It is not divided between individual frames in the call stack.

---

## Stability status

| Unity version | EditMode tests | PlayMode | Standalone |
| --- | ---: | --- | --- |
| `6000.3.19f1` | 90 passing | Editor-only | Editor-only |

The package runs inside the Unity Editor, but it can analyze compatible .snap files captured from the Editor, Play Mode, or a connected Player running on a desktop, mobile device, or supported console.

---

## Requirements

* **Unity Editor**: `6000.3.19f1` (or compatible Unity 6000+ versions)
* **Unity Memory Profiler**: `1.1.12`
* **Unity-MCP / AI Game Developer**: `0.83.0`

---

## Installation

### Option 1 — Unity Package Manager Git URL
1. Open Unity.
2. Open **Window > Package Manager**.
3. Click the **+** icon in the top left and select **Add package from git URL...**.
4. Paste the URL:
   ```text
   https://github.com/sabriboughanmi/Unity-MCP-MemoryProfiler.git?path=/Unity-Package/Packages/com.sabriboughanmi.unity.mcp.memory-profiler
   ```
5. Click **Add**.

### Option 2 — `manifest.json`
Add the following entry under `dependencies` in your project's `Packages/manifest.json`:
```json
"com.sabriboughanmi.unity.mcp.memory-profiler": "https://github.com/sabriboughanmi/Unity-MCP-MemoryProfiler.git?path=/Unity-Package/Packages/com.sabriboughanmi.unity.mcp.memory-profiler"
```

---

## How to use

1. Install and configure [Unity-MCP](https://github.com/IvanMurzak/Unity-MCP?tab=readme-ov-file#step-2-install-mcp-client).
2. Install this package.
3. Connect a supported AI coding assistant client.
4. Ask the AI assistant to open a `.snap` file.
5. Query or compare the returned session.
6. Always close the snapshot session after you finish the investigation.

---

## Important limitations

* **Captured Data Only**: The package can only inspect metadata and structures captured in the `.snap` file itself.
* **No Payload Decoding**: The package does not decode arbitrary raw native memory contents or private C++ object payloads.
* **No Auto-mapping**: A native memory label describes what engine system allocated the memory; it does not automatically resolve allocations to exact high-level asset names unless recorded.
* **Memory Constraints**: Loading and processing large snapshots requires substantial Editor memory.
* **Resource Release**: Snapshot sessions remain in memory until explicitly closed. Always call `memoryprofiler-close-snapshot` when done.

---

## Documentation

* [Complete Feature Catalog](Unity-Package/Packages/com.sabriboughanmi.unity.mcp.memory-profiler/Documentation~/Feature-Catalog.md)
* [Changelog](Unity-Package/Packages/com.sabriboughanmi.unity.mcp.memory-profiler/CHANGELOG.md)
* [License](LICENSE)

---

## About

MCP tools for Unity Memory Profiler — inspect, search, and compare memory snapshots with AI.

---

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
