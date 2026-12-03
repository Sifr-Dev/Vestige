# Architecture

**English** | [العربية](ar/architecture.md)

Vestige has two commands. `capture` attaches to a live .NET process, collects the GC
heap through EventPipe, and writes a versioned JSON snapshot. `diff` reads two
snapshots, computes positive retention deltas by type, root kind and ownership
group, prints them, and maps the result to an exit code. There is no server, no
database and no state between runs.

## Capture path

`HeapCapture.CaptureAsync` opens a `DiagnosticsClient` session for the target
process ID and starts one EventPipe session with the CLR provider enabled at
`EventLevel.Informational` for the `GCHeapSnapshot` keyword. Rundown is disabled.
The session is bounded by `--duration` (default 1000 ms, maximum 5 minutes):
after the delay the session is stopped, event processing is awaited for up to 30
seconds, and the graph is completed.

`HeapGraphBuilder` subscribes to four CLR events:

- `TypeBulkType` registers type IDs to type names.
- `GCBulkNode` records address, type ID, shallow size and outgoing edge count.
- `GCBulkEdge` queues target and field for each outgoing reference.
- `GCBulkRootEdge` records the rooted node address, GC root kind, root flags and
  root ID.

The bulk edge stream has no source address. Edges arrive in the same order as the
nodes that own them, so `CompleteGraph` walks the recorded nodes and dequeues
exactly `EdgeCount` references for each one. A short or long stream is an error,
not a partial graph.

The builder enforces fixed limits: 500,000 nodes and 2,000,000 edges. A process
whose live heap exceeds either limit fails the capture instead of producing a
truncated snapshot. Type names longer than 4096 characters are rejected.

The type table in the snapshot aggregates every captured node by type name and
sums shallow bytes. This is the all-live-object view, independent of
reachability. Root-kind and ownership retention are computed separately from the
same graph.

## Root retention

`RetentionGraph` builds outgoing and incoming adjacency from the edge list, then
computes:

1. **Reachability.** A breadth-first traversal starts at every rooted node,
   visits edges ordered by target address and then field, and records the first
   parent and depth of each reachable object.
2. **Immediate dominators.** A virtual root numbered zero dominates every
   reachable object. A depth-first postorder numbers the graph. Dominators are
   solved iteratively with the standard intersect operation until no label
   changes. Non-convergence throws instead of returning an approximation.
3. **Exclusive retention.** The dominator tree is expanded below each root
   object. Objects that no single root exclusively dominates belong to the
   virtual root and are excluded. Each object is counted at most once because
   root subtrees are disjoint. The result is a lower bound on root-reachable
   bytes whenever roots share objects.
4. **Ownership groups.** Each root's dominated set is split by the type name of
   the retained object. Group bytes and counts therefore sum exactly to the
   root-kind totals of the same graph. The group records the number of roots
   that contributed to it.

Ownership evidence is one chain per (root kind, retained type) group. The
representative object is one of the objects at the group's minimum BFS depth,
chosen by first walking every candidate's parent chain, rendering each chain as
type names with the root kind as the first hop, and keeping the shortest then
ordinally smallest chain. The representative is deterministic for a graph.
Chains deeper than 256 edges keep a prefix and set `truncated`. The chain
follows BFS parent links, not the collector's canonical dominator path, and it is
evidence for one object, not a census of every path.

## Snapshot format

A snapshot is one JSON object with camelCase properties, written indented through
a source-generated serializer.

```json
{
  "version": 3,
  "types": [{ "name": "A", "retainedBytes": 10, "objectCount": 1 }],
  "rootKindRetention": [{ "kind": 2, "retainedBytes": 100, "objectCount": 1 }],
  "ownershipRetention": [
    {
      "kind": 2,
      "type": "A",
      "retainedBytes": 100,
      "objectCount": 1,
      "rootCount": 1,
      "evidence": { "path": ["Handle", "A"], "depth": 0, "truncated": false }
    }
  ]
}
```

Version 1 stores `types` only. Version 2 adds `rootKindRetention`. Version 3 adds
`ownershipRetention`. A version-3 snapshot keeps every earlier field with its
earlier meaning, so older readers can still use the fields they know.

Reading is strict. Supported versions are 1 through 3. Version 2 and later must
declare `rootKindRetention`; version 1 must not. Version 3 must declare
`ownershipRetention`; earlier versions must not. The reader then validates:

- type names are non-empty, at most 4096 characters, unique after ordinal
  sorting, at most 1,000,000 in total
- retained bytes and object counts are non-negative
- root kinds are unique and non-negative
- ownership groups are unique by (kind, type), at most 250,000 in total
- a group retains at least one object and has between 1 and `objectCount` roots
- an evidence path has a known root-kind name as its first hop and at least one
  object hop, each hop at most 4096 characters
- an untruncated chain has `depth` equal to its edge count; a truncated chain is
  deeper than the prefix it kept
- each root kind's ownership groups sum exactly to its root-kind bytes and object
  count, and every group kind has a root-kind total

The input file is capped at 256 MiB. Inconsistent documents are rejected, never
repaired.

## Diff path

`DiffReport.Compare` takes the union of type names in both snapshots and creates
a delta for each. Missing types are treated as zero on that side. Only positive
byte deltas are kept, ordered by byte delta descending, then object delta
descending, then type name ordinal. `TotalByteDelta` is the sum of the kept
positive deltas. It is not `candidate total - baseline total`: a type that shrank
is absent from the report and does not offset a type that grew. `--allow <type>`
removes a type from both sides before comparing.

Root-kind comparison uses the union of root kinds and the same growth-only rule.
Ownership comparison uses the union of (root kind, type) keys, keeps keys with
positive retained-byte growth, and attaches the candidate's evidence chain. A
group that shrank or disappeared has no candidate evidence and is not reported.
Ownership requires version-3 snapshots on both sides; asking for it with an older
snapshot exits 2 instead of reporting a false zero.

Budgets are inclusive of the boundary: `--fail-over N`, `--fail-over-root-kind N`
and `--fail-over-ownership N` fail only when the corresponding positive total is
strictly greater than `N`.

Exit codes are fixed:

| Code | Meaning |
| --- | --- |
| 0 | Comparison completed and no configured budget was exceeded |
| 1 | At least one configured budget was exceeded |
| 2 | Invalid arguments, unreadable or invalid snapshot, incompatible snapshot version, or a failed capture |

## Determinism

Snapshots are written in ordinal type-name order and ordinal ownership order.
Reports sort by delta size and break ties by name, kind or path. The ownership
chain is chosen from a canonical candidate order and compared by content, not by
heap address, so two captures of the same workload can produce the same chain.
The diff itself is a pure function of the two input documents.

## Source map

```text
src/Vestige
  Program.cs             argument parsing, command dispatch, exit codes
  HeapCapture.cs         EventPipe session, bounded collection, root analysis
  HeapGraphBuilder.cs    type table, nodes, edges and roots from CLR events
  RetentionGraph.cs      reachability, dominators, root and ownership retention
  RootKinds.cs           pinned GC root kind mapping
  HeapSnapshot.cs        snapshot model, versioning and validation
  DiffReport.cs          type, root-kind and ownership comparisons
  ReportFormat.cs        signed delta and root-delta rendering
tests/Vestige.Tests        unit, validation and live-capture suites
samples/AllocationWorkload bounded workload used by the capture tests
samples/RetentionLeak      workload with a controllable custom leak
```
