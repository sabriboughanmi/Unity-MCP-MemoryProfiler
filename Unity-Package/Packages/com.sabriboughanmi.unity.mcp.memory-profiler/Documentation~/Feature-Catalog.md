# Unity MCP Memory Profiler — Feature Catalog

This document explains the features currently implemented in the **Unity MCP Memory Profiler** package and the features planned for the next development stages.

The package is designed for **AI-assisted memory investigation** through IvanMurzak Unity-MCP. Its goal is not to recreate Unity's Memory Profiler interface. Instead, it gives an AI agent fast, structured access to `.snap` files so it can search, compare, drill into suspicious memory areas, and generate useful conclusions.

---

## Status legend

| Status | Meaning |
|---|---|
| ✅ Implemented | Available in the current package |
| 🧪 Implemented and tested | Available and covered by automated or live MCP tests |
| 🚧 Planned | Defined in the implementation plan but not yet implemented |
| 🔬 Capability-dependent | Available only when the snapshot contains the required data |
| 💡 Optional | Useful future addition, but not required for the first complete release |

---

## Current package status

| Item | Current value |
|---|---|
| Package | `com.sabriboughanmi.unity.mcp.memory-profiler` |
| Package version | `0.3.0` |
| Unity version used for development | `6000.3.19f1` |
| Unity Memory Profiler version | `1.1.12` |
| Ivan Unity-MCP version | `0.83.0` |
| Completed implementation stages | 0–13 |
| Automated tests | 90 passing |
| Main purpose | Fast AI-driven snapshot inspection and comparison |

---

# Implemented features

## 1. Memory Profiler capability detection — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature tells the AI what the installed package and the currently opened snapshot are capable of providing.

It can report information such as:

- Installed Memory Profiler package version
- Installed Unity version
- Whether snapshot parsing is available
- Whether native allocations are present
- Whether native allocation sites are present
- Whether native call stacks were captured
- Whether resident-memory information exists
- Whether the snapshot is ready to query

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Not every snapshot contains every type of memory data.

For example:

- A snapshot might contain native allocations but no call stacks.
- An Editor snapshot might contain data that a Player snapshot does not.
- Resident-page information might be unavailable on a specific platform.
- A capture might omit allocation sites because of its capture flags.

The capability tool lets the AI check what is available before asking for unsupported information. This prevents misleading answers and unnecessary errors.

</details>

<details>
<summary><strong>Example questions</strong></summary>

- Does this snapshot contain native call stacks?
- Can resident memory be analyzed?
- Is managed heap data available?
- Which query domains can I use on this snapshot?

</details>

---

## 2. Opening existing `.snap` files — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can open an existing Unity Memory Profiler `.snap` file and process it using Unity's own Memory Profiler implementation.

Internally, the package uses Unity's snapshot pipeline rather than implementing a separate binary parser.

The general flow is:

```text
.snap file
→ Unity FileReader
→ CachedSnapshot
→ post-processing
→ managed heap crawling
→ native-memory processing
→ ready-to-query session
```

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This allows the AI to inspect snapshots that were already captured from:

- The Unity Editor
- Windows builds
- Xbox builds
- Development builds
- Different game states
- Before-and-after test scenarios

You can point the AI to a snapshot path and then ask questions about its contents.

</details>

<details>
<summary><strong>Why is this important?</strong></summary>

AnkleBreaker's Memory Profiler integration can trigger a snapshot, but it does not deeply open and query the resulting `.snap` file.

This package treats the snapshot as a reusable data source that the AI can inspect repeatedly.

</details>

---

## 3. Incremental snapshot processing — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Snapshot processing is performed incrementally rather than in one long blocking loop.

Opening a snapshot can require:

- Reading large native tables
- Crawling the managed heap
- Building object connections
- Building memory-region maps
- Calculating roots and ownership information
- Processing resident pages

The package advances this processing over Editor updates instead of freezing the Unity Editor until the work is finished.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

It keeps the Unity Editor responsive while large snapshots are loading.

The AI receives an operation ID and can poll the operation until the snapshot is ready.

</details>

<details>
<summary><strong>Typical workflow</strong></summary>

```text
Open snapshot
→ receive operation ID
→ check operation status
→ wait until Ready
→ receive session ID
→ run queries
```

</details>

---

## 4. Snapshot operation status — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Every long-running snapshot-open operation has a tracked state.

Possible states include:

- Queued
- Opening
- Processing
- Ready
- Failed
- Cancelled
- Disposed

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

It allows the AI to understand whether a snapshot:

- Is still loading
- Is ready
- Failed to open
- Was cancelled
- Was already disposed

This is especially useful for large snapshots that take more time to process.

</details>

---

## 5. Cancelling snapshot operations — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

A snapshot-opening operation can be cancelled before it finishes.

The package stops the operation, disposes temporary resources, and prevents the unfinished snapshot from becoming an active session.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Cancellation is useful when:

- The wrong snapshot was selected
- A very large snapshot is taking too long
- The Editor is approaching unsafe memory usage
- The user needs to stop the analysis
- The operation becomes unnecessary

</details>

---

## 6. Reusable snapshot sessions — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

After a snapshot finishes processing, it remains open as a reusable session.

Each session has a unique session ID.

The snapshot is processed once and can then be queried many times without reopening or reparsing the file.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This makes AI investigation much faster.

For example, the AI can use the same session to:

1. Read the summary
2. Search memory labels
3. Inspect allocations
4. Group allocations by region
5. Inspect allocation sites
6. Compare it with another snapshot

</details>

<details>
<summary><strong>Safety behavior</strong></summary>

The current design limits the number of active sessions to protect the Editor from excessive memory usage.

A session is closed through the package's **close-snapshot MCP tool**.

Typical flow:

```text
1. Open a snapshot.
2. Wait until the open operation becomes Ready.
3. Save the returned session ID.
4. Run any required queries using that session ID.
5. Call the close-snapshot MCP tool with the same session ID.
6. List active sessions and confirm that the session is gone.
```

Example request shape:

```json
{
  "sessionId": "snapshot-session-id"
}
```

The exact registered tool identifier should be taken from the current MCP tool list or package source. In this package it is the tool described as **Close Snapshot** / **Close Snapshot Session**.

Closing the session disposes Unity Memory Profiler's cached snapshot data and releases the native resources associated with that session.

The package also attempts automatic cleanup during assembly reload, Editor shutdown, failed loading, and cancelled operations. Automatic cleanup is a safety net, not a replacement for closing sessions deliberately after an investigation.

</details>

---

## 7. Listing active sessions — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can return all currently open snapshot sessions.

For each session, it can expose useful state such as:

- Session ID
- Snapshot path
- Readiness state
- Basic metadata
- Whether it is still valid

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This allows the AI and user to know:

- Which snapshots are currently open
- Which session belongs to which file
- Whether two snapshots are ready for comparison
- Whether stale sessions need to be closed

</details>

---

## 8. Closing and disposing snapshot sessions — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can explicitly close a snapshot session and dispose the resources allocated by Unity's Memory Profiler parser.

This includes persistent native collections and cached processed data.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Parsed snapshots can consume a large amount of memory.

Closing sessions is essential to:

- Release native allocations
- Avoid Editor memory leaks
- Prevent out-of-memory crashes
- Allow other snapshots to be opened
- Keep long analysis sessions stable

To close a session:

```text
1. Obtain the session ID from the open-snapshot result,
   the operation-status result, or the list-sessions tool.

2. Call the close-snapshot MCP tool with that session ID.

3. Call the list-sessions tool and verify that the closed
   session no longer appears.
```

Example request:

```json
{
  "sessionId": "snapshot-session-id"
}
```

Example AI instruction:

```text
Close the snapshot session with ID snapshot-session-id,
then list the remaining open sessions.
```

After a successful close, further queries using that session ID should return a structured `SessionNotFound` error.

</details>

<details>
<summary><strong>Additional cleanup behavior</strong></summary>

The package also includes cleanup safeguards for situations such as:

- Assembly reload
- Unity Editor shutdown
- Failed snapshot loading
- Cancelled operations

</details>

---

## 9. Snapshot metadata queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can read descriptive information stored in the snapshot.

Depending on snapshot contents, metadata can include:

- Unity version
- Target platform
- Capture date
- Product or project information
- Virtual machine information
- Snapshot file path
- Data-availability flags

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Metadata helps confirm that the correct snapshot is being analyzed.

It is particularly useful when comparing snapshots from:

- Different Unity versions
- Different platforms
- Different builds
- Different profiling sessions
- Editor versus Player

</details>

---

## 10. Snapshot memory summary — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can return a high-level summary of memory represented in the snapshot.

The summary can include available totals for areas such as:

- Native memory
- Managed memory
- Unity objects
- Graphics-related memory
- Reserved memory
- Committed memory
- Resident memory
- Object and allocation counts

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

The summary is the fastest way to understand the overall state of a snapshot before investigating details.

It can answer questions such as:

- What is consuming the most memory?
- Is most memory native or managed?
- Is committed memory much larger than resident memory?
- Is this snapshot significantly larger than another one?

</details>

---

## 11. Generic snapshot search engine — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package contains a reusable search engine that queries multiple types of snapshot data through one structured interface.

Supported controls include:

- Text search
- Exact-name filtering
- Minimum-size filtering
- Sorting
- Sort direction
- Offset
- Limit
- Result-size protection

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

The search engine lets the AI ask focused questions without loading an entire table into the conversation.

For example:

- Find native labels containing `Serialization`
- Return the largest 20 native regions
- Show managed types larger than 10 MB
- List native types sorted by allocation size
- Return the next 50 results

</details>

<details>
<summary><strong>Why pagination matters</strong></summary>

A snapshot can contain thousands or millions of records.

Pagination prevents:

- Huge MCP responses
- Excessive token usage
- Slow AI processing
- Accidental export of sensitive heap data

</details>

---

## 12. Native memory-label queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Unity assigns labels to many native-memory allocations.

Examples can include engine systems, caches, rendering memory, serialization systems, and other native subsystems.

The package can list and search these labels.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Memory labels provide a useful high-level explanation of where native memory belongs.

The AI can use them to answer questions such as:

- Which labels consume the most memory?
- Is a specific Unity subsystem growing?
- Which label increased most between two snapshots?
- How much memory is attributed to `SerializationCommandCache`?

</details>

---

## 13. Native allocation queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can inspect individual native allocations recorded in the snapshot.

Depending on the captured data, an allocation can contain:

- Allocation size
- Address
- Memory-label association
- Region association
- Root allocation
- Allocation-site ID
- Resident-memory information

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This is used when a high-level memory label is not enough.

The AI can drill down and inspect:

- How many allocations make up a label
- Whether the memory comes from one large allocation or many small ones
- Which regions contain the allocations
- Which allocation sites created them
- Whether the allocations are resident

</details>

---

## 14. Native-type queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can query native types recorded in the snapshot.

Native types represent Unity engine-side object or system types.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This helps identify which Unity-native types are responsible for memory use.

It can be used to answer questions such as:

- Which native object types have the highest count?
- Which native types use the most memory?
- Did a specific native type increase between snapshots?

</details>

---

## 15. Native memory-region queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can inspect native and system memory regions represented in the snapshot.

A region can describe an address range and may include:

- Reserved size
- Committed size
- Resident size
- Region name or category
- Address range
- Associated allocations

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Regions help explain how memory is laid out and whether a large value represents:

- Reserved address space
- Committed pages
- Actually resident physical memory
- A specific allocator or native heap region

This is useful when a category appears very large but not all of it is physically resident.

</details>

---

## 16. Managed-type queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can group managed objects by their C# or managed runtime type.

Results can include:

- Type name
- Object count
- Total managed size
- Sorting and filtering data

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This helps locate managed-memory growth without examining individual objects immediately.

Example questions:

- Which managed types use the most heap memory?
- Did a collection type grow between snapshots?
- Are there unexpectedly many instances of a particular class?
- Which types should be investigated for leaks?

</details>

---

## 17. Unity object-type queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can group Unity objects by Unity object type.

Examples include categories such as:

- Texture types
- Mesh types
- Materials
- Audio-related objects
- Components
- ScriptableObjects
- Other UnityEngine.Object-derived types

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This provides a fast type-level view of Unity object memory.

The AI can identify:

- Object categories with unusually high counts
- Unity object types that grew between snapshots
- Types that should be investigated at object level later

</details>

---

## 18. Native root-allocation analysis — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Native allocations can belong to larger root allocations or owning native systems.

The package can query and group data by these root allocations when the snapshot contains the required information.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

A memory label tells you what category an allocation belongs to.

A root allocation can provide more context about ownership.

This helps answer:

- Which native owner retains this memory?
- Are many allocations grouped under one root?
- Did a particular root allocation grow between snapshots?

</details>

---

## 19. Native allocation-site analysis — ✅ 🧪 🔬

<details>
<summary><strong>What is it?</strong></summary>

When allocation-site data was captured, the package can group native allocations by the site that created them.

An allocation site can connect allocations to a particular native code location or call-stack identity.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This helps move from:

```text
A memory category is large
```

to:

```text
These specific native allocation sites created the memory
```

It is useful when multiple engine paths allocate memory under the same label.

</details>

<details>
<summary><strong>Availability limitation</strong></summary>

Allocation sites are available only if the original snapshot was captured with the required native allocation-site data and the target platform supports it.

The package reports the feature as unavailable rather than inventing information.

</details>

---

## 20. Native call-stack analysis — ✅ 🧪 🔬

<details>
<summary><strong>What is it?</strong></summary>

When native stack traces and symbols are present, the package can resolve allocation sites into native call-stack information.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Call stacks can show the sequence of native engine functions that led to an allocation.

This can help identify:

- Which Unity subsystem performed an allocation
- Whether allocations came from preload, serialization, rendering, or another path
- Whether different allocations under the same label came from different call paths

</details>

<details>
<summary><strong>Availability limitation</strong></summary>

Native call stacks depend on:

- Capture flags
- Build configuration
- Platform support
- Available symbols
- Snapshot contents

A missing stack does not mean the allocation does not exist. It means the stack was not captured or could not be resolved.

</details>

---

## 21. Focused native memory-label investigation — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can investigate any captured native memory label dynamically by supplying its label name or label index. 

Example native memory labels can include:
- `SerializationCommandCache`
- `Texture`
- `AssetBundle`
- `Shader`
- `AudioClip`
- Any other native label captured by Unity

No dedicated MCP tools or hard-coded special paths are used for specific labels. The investigation system remains fully generic.

</details>

<details>
<summary><strong>What can it tell us?</strong></summary>

Depending on the snapshot contents, for any selected memory label it can report:
- Total allocation count and total allocated bytes
- Grouped allocations by native memory region
- Grouped allocations by root allocation
- Grouped allocations by allocation site
- Summed allocated bytes per allocation site (without dividing the total across individual frames)
- Complete resolved call stacks for each site when captured
- Before/after differences for the selected label between snapshots

</details>

<details>
<summary><strong>What can it not tell us directly?</strong></summary>

The tool cannot automatically decode the internal C++ semantic structures or arbitrary memory payloads of native Unity objects or caches (such as the C++ serialization-command queue).

It cannot reliably list every asset or bundle represented inside a private native cache unless Unity's snapshot explicitly provides such a relationship.

To prove that a specific asset-loading workflow caused memory growth, snapshot metadata should be correlated with:
- Addressables load logs
- Asset/bundle names
- Profiler markers
- Controlled before/after captures
- Build configuration changes

</details>

---

## 22. Snapshot delta comparison — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package can compare two open snapshot sessions and calculate their differences.

The current comparison engine supports stable grouped domains such as:

- Summary categories
- Native memory labels
- Native types
- Native regions
- Managed types
- Unity object types
- Allocation sites

</details>

<details>
<summary><strong>What values can be compared?</strong></summary>

A delta result can include:

- Before count
- After count
- Count difference
- Before bytes
- After bytes
- Byte difference
- Before committed memory
- After committed memory
- Committed-memory difference
- Before resident memory
- After resident memory
- Resident-memory difference

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Delta analysis is one of the fastest ways to identify a memory problem.

Example workflow:

```text
Snapshot_A.snap
vs
Snapshot_B.snap
```

The AI can show:

- The 20 largest memory increases
- New categories
- Removed categories
- Increased native labels
- Increased managed types
- `SerializationCommandCache` growth

</details>

<details>
<summary><strong>Current limitation</strong></summary>

The implemented delta engine focuses on stable grouped keys.

Exact individual-object matching is planned later because object addresses and identifiers can change between captures.

</details>

---

## 23. Structured error handling — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package returns structured errors rather than only throwing generic exceptions.

Examples include:

- Invalid path
- File not found
- Unsupported snapshot
- Operation not found
- Session not found
- Session limit reached
- Snapshot not ready
- Capability unavailable
- Invalid query
- Query limit exceeded
- Internal error

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

Structured errors help AI agents understand what failed and what action to take next.

For example:

- Retry after the snapshot becomes ready
- Correct the file path
- Close an existing session
- Reduce the requested result limit
- Avoid requesting call stacks when they were not captured

</details>

---

## 24. Result pagination, filtering, and sorting — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Large snapshot queries are constrained through a shared result-control system.

The current implementation supports:

- Offset
- Limit
- Search text
- Sorting
- Sort direction
- Domain-specific filters
- Maximum result limits

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This allows the AI to explore large snapshots efficiently.

Instead of returning every native allocation, the AI can request:

- The largest 20 allocations
- Results 20–40
- Only names containing a keyword
- Only records over a size threshold
- Results sorted by resident memory

</details>

---

## 25. Ivan Unity-MCP integration — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package is integrated as an extension of IvanMurzak Unity-MCP.

Its tools are discovered by Ivan's assembly-scanning system and can be called by compatible MCP clients such as Antigravity, Claude Code, or other connected AI tools.

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

This is what makes the Memory Profiler data accessible to AI.

The AI does not need to manually operate Unity's Memory Profiler window.

It can call structured tools to:

- Open snapshots
- Poll status
- Query data
- Compare snapshots
- Close sessions

</details>

---

## 26. Automated test coverage — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The current package reports 32 passing Unity EditMode tests.

The tests cover the implemented areas through Stage 8, including:

- Package integration
- `.asmref` bridge behavior
- Snapshot lifecycle
- Query engine behavior
- Native allocation analysis
- Snapshot delta logic
- MCP integration behavior

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

The tests help prevent regressions when:

- Internal Memory Profiler APIs are wrapped
- Query behavior changes
- New domains are added
- Sorting and pagination logic is modified
- The package is upgraded

</details>

---

# Current MCP tool set

The implementation state reports 10 registered Memory Profiler MCP tools.

| Tool | Status | Main purpose |
|---|---|---|
| `memoryprofiler-capabilities` | ✅ | Report package and snapshot capabilities |
| Open snapshot tool | ✅ | Start incremental snapshot loading |
| Operation-status tool | ✅ | Poll loading state |
| Cancel-operation tool | ✅ | Stop a loading operation |
| List-sessions tool | ✅ | Show active snapshot sessions |
| Metadata tool | ✅ | Read snapshot metadata |
| Summary tool | ✅ | Return high-level memory totals |
| Search tool | ✅ | Query supported snapshot domains |
| Close-snapshot tool | ✅ | Dispose an active session |
| `memoryprofiler-diff` | ✅ | Compare two snapshot sessions |

> Exact tool identifiers other than the confirmed names above should be taken from the current package source and generated tool documentation.

---

# Planned features

## 27. Individual Unity object queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature allows the AI to inspect individual Unity objects stored in a snapshot instead of only grouped object types. Querying is done via the `memoryprofiler-search` tool with the `unityObjects` domain.

Each returned row includes:
- **NodeId**: Stable bridge session-scoped object ID (`UnityObject:Index`)
- **Name**: The Unity object's name (falls back to type name if empty)
- **Size**: The object's native memory size in bytes
- **Address**: The object's native memory address formatted as a hex string
- **Assembly**: The C++ native type name
- **Extra**: The Unity `InstanceId` metadata

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

It allows questions such as:
- Which specific textures consume the most memory?
- Which mesh is unusually large?
- Is this object an asset, scene object, or runtime-created object?
- What are the instance IDs of the largest materials?

</details>

---

## 28. Individual managed object queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature exposes individual managed objects crawled from the GC heap. Querying is done via the `memoryprofiler-search` tool with the `managedObjects` domain.

Each returned row includes:
- **NodeId**: Stable bridge session-scoped object ID (`ManagedObject:Index`)
- **Name**: The fully qualified managed type name
- **Size**: The object's size on the GC heap in bytes
- **Address**: The object's GC heap memory address formatted as a hex string
- **Assembly**: The assembly name containing the type
- **Extra**: Always `null` (raw field values are deliberately excluded for privacy)

</details>

<details>
<summary><strong>What is it used for?</strong></summary>

It helps investigate:
- Large arrays and collections
- Unexpected object counts of specific classes
- General managed heap fragmentation
- High-level layout of the GC heap

</details>

<details>
<summary><strong>Privacy consideration</strong></summary>

Managed heap snapshots can contain application data stored inside object fields.

To satisfy privacy requirements, raw managed values, string contents, and field data are strictly excluded from queries. The `Extra` field for all managed objects is always set to `null`.

</details>

---

## 29. Detailed object inspection — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature will return a detailed view of a selected native, managed, or Unity object.

It may combine:

- Object identity
- Type
- Size breakdown
- Address
- Native/managed relationship
- Root information
- Scene or asset context
- Reference counts
- Graphics memory where available

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Once the AI finds a suspicious grouped result, it can drill into one object to understand exactly what it represents.

</details>

---

## 30. Incoming reference queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature will list objects that reference the selected object.

It will use Unity Memory Profiler's existing object-connection data.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Incoming references help answer:

- What is keeping this object alive?
- Which manager, collection, static field, or Unity object points to it?
- Why was this object not released after unloading a scene or bundle?

</details>

---

## 31. Outgoing reference queries — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature will list objects referenced by the selected object.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Outgoing references show what an object retains.

They can help identify:

- Large object graphs
- Collections holding many objects
- Assets referenced by a manager
- Managed-to-native relationships
- Native-to-managed relationships

</details>

---

## 32. Paths to roots — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

This feature will find one or more paths from a selected object to a root that keeps it alive.

Possible roots include:

- GC handles
- Static fields
- Native roots
- Unity subsystems
- Scene roots
- Persistent managers

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Paths to roots are one of the most useful tools for memory-leak investigation.

They can explain:

- Why an object remains in memory
- Which ownership chain prevents collection
- Whether an object is held by a static reference
- Whether an unloaded asset is still referenced

</details>

---

## 33. JSON export — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package will export a filtered query, comparison, or focused investigation as JSON.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

JSON is useful for:

- Automated processing
- Sharing machine-readable results
- Feeding results into another analysis tool
- Storing structured MCP output
- Re-running analysis without returning all data through chat

</details>

---

## 34. Markdown report export — 💡 Optional / Postponed

<details>
<summary><strong>What will it be?</strong></summary>

The package will generate readable Markdown reports containing selected snapshot findings.

A report may include:

- Snapshot metadata
- Summary values
- Top memory categories
- Delta results
- `SerializationCommandCache` findings
- Allocation-site information
- Limitations and unavailable data

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Markdown reports are useful for:

- Technical investigations
- Slack or email summaries
- Git-tracked profiling reports
- Sharing findings with a team
- Preserving an AI-assisted analysis session

</details>

---

## 35. CSV export — 💡 Optional / Postponed

<details>
<summary><strong>What will it be?</strong></summary>

The package will export tabular query or comparison results as CSV.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

CSV is useful for:

- Spreadsheet analysis
- Sorting and filtering large result sets
- Creating charts
- Sharing raw comparison data
- Importing data into external tools

</details>

---

## 36. SQLite export — 💡

<details>
<summary><strong>What could it be?</strong></summary>

SQLite could store large filtered or indexed snapshot results in a local queryable database.

</details>

<details>
<summary><strong>What would it be used for?</strong></summary>

It would be especially useful for very large snapshots because the AI could query the database without returning millions of rows through MCP.

Potential uses include:

- Repeated offline queries
- Complex grouping
- Cross-snapshot history
- Large allocation datasets
- Long-term profiling archives

</details>

<details>
<summary><strong>Why is it optional?</strong></summary>

It introduces an additional dependency and should be added only if JSON, Markdown, and CSV are insufficient.

</details>

---

## 37. Snapshot capture — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

The package will use Unity's public Memory Profiler API to capture new snapshots.

It will support operation-based capture rather than returning success before Unity confirms completion.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

The AI will be able to:

1. Capture a snapshot
2. Wait for completion
3. Open the resulting `.snap`
4. Query it
5. Compare it with another snapshot

This creates a complete automated profiling workflow.

</details>

---

## 38. Snapshot capture presets — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Capture presets will provide simple choices for snapshot detail level.

Planned presets include:

- Minimal
- Standard
- Full
- Custom

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Different investigations require different capture costs.

For example:

- Minimal can reduce capture time and file size.
- Standard can provide normal object and allocation analysis.
- Full can include allocation sites and native call stacks when supported.
- Custom can allow explicit capture flags.

</details>

---

## 39. Reliable capture completion and failure status — ✅ 🧪

<details>
<summary><strong>What is it?</strong></summary>

Snapshot capture will return an operation ID and will not report success until Unity's completion callback confirms the result.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

This prevents false success messages.

The AI will know whether:

- The capture is still running
- The snapshot was created successfully
- The capture failed
- The output path was invalid
- The target disconnected

</details>

---

## 40. Large-snapshot robustness — 🚧

<details>
<summary><strong>What will it be?</strong></summary>

The package will be validated with realistic large snapshots, including files in the 1–3 GB range.

Testing will measure:

- Open duration
- Processing duration
- Editor memory before loading
- Peak Editor memory
- Memory after closing
- Query speed
- Delta speed
- Cancellation behavior

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

Small test snapshots can pass while large production snapshots still cause:

- Out-of-memory crashes
- Editor freezes
- Long MCP timeouts
- Slow cleanup
- Excessive comparison memory

This stage ensures the tool is safe for real profiling work.

</details>

---

## 41. Secondary batch-mode analysis process — 💡

<details>
<summary><strong>What could it be?</strong></summary>

If large snapshot parsing is unsafe inside the active Unity Editor, the package may start a controlled secondary Unity Editor process in batch mode.

That process would:

1. Open the snapshot
2. Process and query it
3. Write compact results
4. Exit
5. Return the result to the main project

</details>

<details>
<summary><strong>What would it be used for?</strong></summary>

It would isolate:

- Memory pressure
- Parser crashes
- Large native allocations
- Long-running analysis

from the developer's active Unity workspace.

</details>

---

## 42. Package hardening and clean-project validation — 🚧

<details>
<summary><strong>What will it be?</strong></summary>

The final hardening stage will verify that the package is ready for reliable internal use.

It includes:

- Clean installation testing
- Complete documentation
- Supported-version documentation
- Troubleshooting information
- Privacy warnings
- Removal of unnecessary temporary tools
- Full automated test pass
- Final MCP workflow validation

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

This ensures the package is not only functional in the original test project but can also be installed and used predictably in another Unity project.

</details>

---

## 43. Version-compatibility guards — 🚧

<details>
<summary><strong>What will it be?</strong></summary>

The package currently targets Unity Memory Profiler `1.1.12`.

Compatibility guards will clearly reject or warn about unsupported internal API versions.

</details>

<details>
<summary><strong>What will it be used for?</strong></summary>

The package relies on internal Memory Profiler classes.

A future package update could rename or change:

- Cache fields
- Constructors
- Model builders
- Enums
- Processing methods

Version guards make this failure clear instead of producing incorrect results.

</details>

---

# Planned complete AI workflow

When all planned features are finished, an AI agent should be able to perform this entire workflow:

<details>
<summary><strong>Open the complete workflow</strong></summary>

1. Check Memory Profiler capabilities.
2. Capture snapshot A or open an existing snapshot.
3. Wait until it is ready.
4. Capture snapshot B or open an existing snapshot.
5. Wait until it is ready.
6. Read metadata and summaries.
7. Show the largest memory increases.
8. Group increases by native memory label.
9. Search for `SerializationCommandCache`.
10. Show its before, after, and delta values.
11. Group its allocations by region.
12. Group its allocations by allocation site.
13. Show call stacks when available.
14. Search Unity objects.
15. Search managed objects.
16. Inspect a selected object.
17. Find incoming references.
18. Find outgoing references.
19. Find paths to roots.
20. Export a focused Markdown, JSON, or CSV report.
21. Close both snapshots.
22. Confirm no active sessions or operations remain.
23. Confirm memory was released.

</details>

---

# Important limitations

## Snapshot contents determine available information

<details>
<summary><strong>Why can some data be unavailable?</strong></summary>

The tool can only query information that exists in the snapshot.

Availability depends on:

- Capture flags
- Unity version
- Memory Profiler version
- Target platform
- Build configuration
- Symbol availability
- Snapshot format

For example, native call stacks cannot be reconstructed if they were not captured.

</details>

---

## Native memory labels cannot be semantically decoded

<details>
<summary><strong>What does this limitation mean?</strong></summary>

The package can analyze memory allocated under any native memory label (such as `SerializationCommandCache`).

It can inspect:
- Size
- Count
- Regions
- Roots
- Allocation sites
- Call stacks
- Snapshot deltas

It cannot automatically decode Unity's private C++ memory layouts or cache structures into a list of exact bundles, assets, or serialization commands.

That deeper conclusion usually requires correlation with Addressables logs, bundle-load timing, and controlled tests.

</details>

---

## Exact object matching between snapshots can be uncertain

<details>
<summary><strong>Why?</strong></summary>

Addresses and identifiers can change between snapshots.

Grouped comparisons by type, label, site, or region are stable.

Exact object-to-object matching requires carefully selected identity rules and may not always prove that two records represent the same runtime object.

</details>

---

# Summary

| Area | Current status |
|---|---|
| Snapshot opening and processing | ✅ Implemented |
| Session lifecycle | ✅ Implemented |
| Metadata and summary | ✅ Implemented |
| Search, filtering, sorting, pagination | ✅ Implemented |
| Native labels and allocations | ✅ Implemented |
| Native regions, roots, sites, and stacks | ✅ Implemented |
| Managed and Unity type aggregation | ✅ Implemented |
| Snapshot delta | ✅ Implemented |
| Focused analysis of any native memory label | ✅ Implemented |
| Individual Unity objects | ✅ Implemented |
| Individual managed objects | ✅ Implemented |
| References and paths to roots | 🚧 Planned |
| JSON, Markdown, and CSV export | 🚧 Planned |
| Snapshot capture | 🚧 Planned |
| Large-snapshot production validation | 🚧 Planned |
| Clean-project release hardening | 🚧 Planned |

