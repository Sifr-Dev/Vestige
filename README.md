<p align="center"><img src="https://raw.githubusercontent.com/Sifr-Dev/vestige/main/.github/banner.svg" alt="Vestige" width="72" height="72"></p>

# Vestige

**English** | [العربية](README.ar.md)

[![.NET](https://img.shields.io/badge/.NET-10-512bd4?style=for-the-badge&logo=dotnet&logoColor=white&labelColor=1b1f27)](https://dotnet.microsoft.com/)
[![Linux](https://img.shields.io/badge/LINUX-x86__64-58a6ff?style=for-the-badge&logo=linux&logoColor=0b0d10&labelColor=1b1f27)](#platform-and-runtime)
[![CI](https://github.com/Sifr-Dev/Vestige/actions/workflows/ci.yml/badge.svg)](https://github.com/Sifr-Dev/Vestige/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/LICENSE-MIT-c5d1d2?style=for-the-badge&labelColor=1b1f27)](LICENSE)

Vestige finds managed heap retention regressions in .NET processes on Linux. It
attaches to a running CoreCLR process through EventPipe, captures a heap snapshot,
and compares two snapshots by shallow retained bytes and object count. A budget
you set decides whether the comparison passes. When a budget fails, the report
names the type that grew and, with root analysis enabled, the GC root kind and an
observed ownership chain that reaches it.

It complements `dotnet-gcdump`. It does not replace it.

## Who it is for

Vestige is for .NET engineers who need a repeatable memory gate in CI, or a fast
answer to "which type grew between these two runs?" without opening a full heap
viewer.

- Platform and service teams running .NET 10 on Linux who want a build to fail
  when a known workload retains more than its budget.
- Maintainers triaging a suspected leak who have two snapshots and need the
  growing type, its root kind and a starting ownership path before reaching for
  a full heap analyzer.
- Tooling authors who want a text JSON snapshot with a documented schema instead
  of a binary dump.

## Platform and runtime

Linux x86_64 with a CoreCLR process on .NET 10. The tool targets `net10.0`; the
SDK is pinned by `global.json` at `10.0.100` with `latestFeature`. The capture
uses the CoreCLR diagnostics IPC channel, so a NativeAOT process or a process
with diagnostics disabled is not a capture target. Other operating systems,
architectures and runtimes are not claimed.

## Install from source

```sh
git clone https://github.com/Sifr-Dev/Vestige.git
cd Vestige
dotnet restore tests/Vestige.Tests/Vestige.Tests.csproj --locked-mode
dotnet build src/Vestige/Vestige.csproj -c Release
```

Run it from the build output:

```sh
./src/Vestige/bin/Release/net10.0/vestige --help
```

The packed tool is also verified. It installs into a local tool manifest and
exposes the `vestige` command:

```sh
dotnet pack src/Vestige/Vestige.csproj -c Release -o artifacts
dotnet new tool-manifest
dotnet tool install vestige-cli --version 0.2.0 --add-source ./artifacts --ignore-failed-sources
dotnet vestige --help
```

The package embeds this README and the MIT licence. It is not published to
NuGet; a local package source is the install path.

## Quick start

The repository ships `samples/RetentionLeak`, a process that can hold a known
number of wide records in a rooted array. Build both projects, capture a
baseline with no records, capture a candidate with 65,536 records, and compare.

```sh
dotnet build src/Vestige/Vestige.csproj -c Release
dotnet build samples/RetentionLeak/RetentionLeak.csproj -c Release

samples/RetentionLeak/bin/Release/net10.0/RetentionLeak --records 0 --hold 120 &
baseline=$!
sleep 1
./src/Vestige/bin/Release/net10.0/vestige capture \
  --pid "$baseline" --output baseline.json --duration 2000 --ownership-paths
kill "$baseline"

samples/RetentionLeak/bin/Release/net10.0/RetentionLeak --records 65536 --hold 120 &
candidate=$!
sleep 1
./src/Vestige/bin/Release/net10.0/vestige capture \
  --pid "$candidate" --output candidate.json --duration 2000 --ownership-paths
kill "$candidate"

./src/Vestige/bin/Release/net10.0/vestige diff baseline.json candidate.json \
  --by-ownership --fail-over 4194304
echo "exit $?"
```

`capture` prints reachability and root analysis to stderr and writes the snapshot
to the output file. The diff is what decides the gate. On this repository the
four-mebibyte budget fails by 96 bytes:

```text
Type | Before bytes | After bytes | Delta bytes | Delta objects
RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1
System.TimeSpan | 0 | 72 | +72 | +3
Retained-byte increase: 4194400; object-count increase: 4
Ownership | Root kind | Type | Before bytes | After bytes | Delta bytes | Delta objects | Delta roots | Evidence path
Ownership | Stack | RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1 | +1 | depth 1 | Stack -> System.Object[] -> RetentionLeak.RetainedRecord[]
Ownership | Stack | System.TimeSpan | 0 | 72 | +72 | +3 | +1 | depth 1 | Stack -> System.Object[] -> System.TimeSpan
Exclusive ownership retention increase: 4194400; object-count increase: 4
Retention budget exceeded: 4194400 > 4194304 bytes.
exit=1
```

Raise the budget above the measured increase and the same comparison passes:

```sh
./src/Vestige/bin/Release/net10.0/vestige diff baseline.json candidate.json \
  --by-ownership --fail-over 8388608
echo "exit $?"
```

```text
Type | Before bytes | After bytes | Delta bytes | Delta objects
RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1
System.TimeSpan | 0 | 72 | +72 | +3
Retained-byte increase: 4194400; object-count increase: 4
Ownership | Root kind | Type | Before bytes | After bytes | Delta bytes | Delta objects | Delta roots | Evidence path
Ownership | Stack | RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1 | +1 | depth 1 | Stack -> System.Object[] -> RetentionLeak.RetainedRecord[]
Ownership | Stack | System.TimeSpan | 0 | 72 | +72 | +3 | +1 | depth 1 | Stack -> System.Object[] -> System.TimeSpan
Exclusive ownership retention increase: 4194400; object-count increase: 4
exit=0
```

The `System.TimeSpan` row is runtime noise from two separate processes. The
leaked array is the row the tool is meant to find: the type, the root kind and
the chain are all named.

## What the comparison means

Each type row covers a type present in either snapshot. `Before bytes` and
`After bytes` are the sum of shallow sizes of every live object of that type.
Only positive byte deltas are printed, ordered by byte delta and then by name.
`Retained-byte increase` is the sum of those positive deltas. A type that shrank
is absent and does not offset a type that grew, so the printed total is a
regression total, not the net change in the heap.

`--fail-over N` exits 1 only when `Retained-byte increase` is strictly greater
than `N`. Equal to the budget passes. `--allow <type>` removes a type from both
sides before comparing.

The root-kind table applies the same growth rule to exclusive dominator
retention: the shallow bytes that roots of one GC root kind exclusively dominate.
Objects shared by roots that no single root exclusively dominates are excluded,
so root-kind totals are a lower bound on reachable bytes.

The ownership table splits that retention by root kind and retained type and
attaches the candidate's shortest observed ownership chain. The chain is one
piece of evidence from one representative, not a census of every path.
`--by-ownership` requires version-3 snapshots. `--by-root-kind` requires
version-2 or later. A version-1 snapshot exits 2 instead of reporting a false
zero.

A snapshot is versioned. `capture` writes version 1 by default, version 2 with
`--root-analysis`, and version 3 with `--ownership-paths`. Every later version
keeps the earlier fields with their earlier meaning.

Exit codes are fixed:

| Code | Meaning |
| --- | --- |
| 0 | Comparison completed and no configured budget was exceeded |
| 1 | At least one configured budget was exceeded |
| 2 | Invalid arguments, unreadable or invalid snapshot, incompatible snapshot version, or a failed capture |

## What it does not do

- It does not profile allocations. There are no allocation events, allocation
  sites or call stacks.
- It does not tell you how to tune the garbage collector. It reports retention,
  not GC configuration advice.
- It does not compute deep or transitive size. Bytes are shallow.
- It does not identify individual objects or compare addresses between captures.
- It does not see native memory, thread stacks, JIT code, handles or memory
  outside the managed heap.
- It does not parse `.gcdump` files or render a heap graph.
- It does not support or test Windows, macOS, ARM or other non-x86_64 targets.
- It does not capture NativeAOT processes or processes where diagnostics are
  disabled.
- It does not create baseline snapshots for you in CI. You capture a baseline
  and a candidate and pass the two files to `diff`.

## Limits

Capturing enables the `GCHeapSnapshot` keyword, which triggers an induced full
generation 2 garbage collection in the target. The pause and the event volume
grow with the live heap. The graph is capped at 500,000 nodes and 2,000,000
edges, and an oversized heap fails the capture rather than producing a truncated
snapshot. Snapshot input is capped at 256 MiB. Capturing the same live process
twice is not idempotent; compare two runs of the same workload.

The full list, including permission requirements and what a type-level diff
hides, is in [docs/limits.md](docs/limits.md).

## Documentation

- [Architecture](docs/architecture.md): EventPipe session, snapshot format and
  diff algorithm.
- [Verification](docs/verification.md): the test suite, the sample evidence and
  the package check.
- [Limits](docs/limits.md): platform support, permissions, capture cost and what
  the report cannot see.
- [Documentation in Arabic](docs/ar/): the same deep documents, translated.

## Verification

`dotnet test` runs 47 tests: 0 failed, 0 skipped, 11 seconds on .NET SDK
10.0.114, Linux x86_64. The suite includes unit tests for the dominator and
ownership algorithms, snapshot validation and version round trips, plus three
live EventPipe captures of `samples/AllocationWorkload`. A Release build reports
0 warnings and 0 errors. The packed `vestige-cli.0.2.0.nupkg` installs into a
local tool manifest and exposes `vestige`. The transcript for all of it is in
[docs/verification.md](docs/verification.md).

<p align="center"><picture><source media="(prefers-color-scheme: light)" srcset="assets/brand/lockup-horizontal-light.svg"><img src="assets/brand/lockup-horizontal-dark.svg" alt="Sifr" width="240"></picture><br><sub><a href="https://sifr.is-a.dev/p/vestige/">Vestige</a> · part of <a href="https://sifr.is-a.dev">Sifr</a></sub></p>

## License

MIT. See [LICENSE](LICENSE).

Copyright (c) 2026 Mohamed Salahy.
