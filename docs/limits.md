# Limits

**English** | [العربية](ar/limits.md)

Vestige measures one thing well: shallow managed bytes grouped by type, root kind
and ownership group, compared between two captures. Everything below explains
where that measurement stops.

## Platform support

The supported platform is Linux x86_64 running a CoreCLR process on .NET 10. The
project targets `net10.0` and the test suite runs on Ubuntu 24.04 in CI. No other
operating system, architecture or runtime is claimed. The capture depends on the
CoreCLR diagnostics IPC channel and the `GCHeapSnapshot` EventPipe keyword, which
are CoreCLR features. A NativeAOT process does not expose that channel, so it is
not a capture target.

No RID-specific or NativeAOT build is configured for the tool itself. It is a
framework-dependent .NET tool.

## Process permissions

`capture --pid` connects to the target process's diagnostic endpoint. The calling
user must be able to reach that endpoint. On a normal Linux host that means the
same user as the target, or root. Containers add their own boundary: the target
PID must be visible and its diagnostic socket reachable from the container that
runs Vestige, which usually requires a shared PID namespace and a shared
temporary directory or an explicit diagnostic port.

Diagnostics can be disabled in the target with `DOTNET_EnableDiagnostics=0`, and
some hardened runtimes or sandboxes block the endpoint. Both cases surface as a
connection failure and exit code 2 with the runtime's message. Vestige does not
elevate privileges, inject code or change the target's configuration.

## Capture cost

Enabling the `GCHeapSnapshot` keyword triggers an induced non-concurrent
generation 2 garbage collection in the target process. That is how the runtime
produces a consistent heap. The pause is proportional to the live heap, and the
bulk node, edge, type and root events are proportional to the number of live
objects and references. On a large heap this is a visible stop-the-world event
and a large amount of EventPipe traffic.

Vestige keeps the session open for `--duration` (1000 ms by default, 5 minutes
maximum), then stops it and allows up to 30 seconds for the remaining events to
be processed. It is not a sampling profiler and it is not safe to run
continuously in a latency-sensitive production process.

The tool is not a zero-cost observer. Run it against a representative test
process, a canary, or a process that can tolerate the pause.

## Hard limits

| Limit | Value | Behaviour |
| --- | --- | --- |
| Capture duration | 1 ms to 5 minutes | Argument error below or above |
| Graph nodes | 500,000 | Capture fails with an invalid-graph error |
| Graph edges | 2,000,000 | Capture fails with an invalid-graph error |
| Snapshot input | 256 MiB | Diff rejects the file |
| Types per snapshot | 1,000,000 | Snapshot validation rejects the document |
| Ownership groups | 250,000 | Snapshot validation rejects the document |
| Type name length | 4096 characters | Capture or validation rejects the name |
| Evidence chain | 256 edges plus root and representative | Longer chains are truncated and marked |

A heap larger than the node or edge limit cannot be captured. The failure is
intentional: a truncated graph would produce a plausible snapshot with missing
objects, and every delta from it would be wrong.

## What a type-level diff hides

The `types` table aggregates every live object by type name and sums its shallow
size. That view answers "how many shallow bytes of this type are alive", not "why
are they alive". In particular it does not show:

- **Allocation sites or call stacks.** Vestige records no allocation events and
  no stacks.
- **Retention versus mere liveness.** A type can grow because a cache warmed up,
  a pool resized, or a one-time initialization ran. The report shows growth, not
  intent.
- **Deep or transitive size.** Only shallow bytes are counted. An object that
  owns a large graph is charged for its own header and fields, not for what it
  references.
- **Individual instances or identity.** There are no object IDs in the snapshot.
  Two captures of the same process contain different addresses, so the snapshot
  deliberately stores none.
- **Which instances are shared.** Root-kind and ownership totals are exclusive
  dominator retention. Objects shared by roots that no single root exclusively
  dominates are excluded, so those totals are a lower bound on reachable bytes.
- **Native memory, stacks, JIT code, thread stacks, handles and memory outside
  the managed heap.** None of it is in the graph.
- **Fragmentation, generation, LOH and POH placement.** The snapshot has no
  generation or segment data.
- **Finalization and weak references as separate categories.** Objects appear in
  the graph according to the root edges the runtime emits; the report does not
  interpret finalizer queues or weak handles for you.
- **Same-named types from different assemblies.** Aggregation is by the type name
  string emitted by the runtime. Two assemblies that define the same namespace
  and type name merge into one row.
- **Negative movement.** Only positive byte deltas are reported, and the gate
  total is the sum of those positive deltas. A type that shrank does not offset a
  type that grew. This is deliberate for a regression gate, but it means the
  printed total is not the net change in the heap.

## What the ownership chain is not

An ownership group records one observed chain: the shortest BFS parent chain from
a dominating root to one representative object of that type at the group's
minimum depth. It is a thread to pull on. It is not a census of every path, not a
proof that every retained object of that type follows that chain, and not
necessarily the collector's canonical dominator path. A change in the chain
between two captures is evidence about one representative, not about the whole
group.

Ownership groups are also shallow: a group's bytes are the shallow bytes of the
objects assigned to it, not the transitive size of everything they reference.

## Comparison assumptions

A capture triggers a full GC, so capturing the same live process twice is not a
no-op: the first capture changes the heap state the second one sees. Treat a
baseline and a candidate as two runs of the same workload, not as two readings of
one undisturbed process. Runtime version, environment variables, CPU count and
configuration should match between the runs, or the type table will reflect those
differences as well.

Type names can reveal internal class names and architecture. Snapshots contain
type names, root kinds and ownership paths, not string contents or field values,
but review a snapshot before publishing it.

## Not a replacement for a heap viewer

Vestige does not open `.gcdump` files, does not render a heap graph, does not
show retaining paths for an arbitrary object, and does not replace
`dotnet-gcdump`, PerfView, Visual Studio's memory tools or a full heap analyzer.
Its job is the narrow, repeatable gate: did exclusive retention for this type,
root kind or ownership group grow past the budget between these two runs.
