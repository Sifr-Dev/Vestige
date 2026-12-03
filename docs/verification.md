# Verification

**English** | [العربية](ar/verification.md)

This page records what was run, on which machine, and what came back. The
numbers below are from one session on 2 December 2026.

Environment:

```text
Linux 7.3.6-zen1-1-zen x86_64
Arch Linux
.NET SDK 10.0.114
```

The CI workflow runs the same test and package commands on Ubuntu 24.04 with the
`10.0.x` SDK.

## Build

```sh
dotnet restore tests/Vestige.Tests/Vestige.Tests.csproj --locked-mode
dotnet build src/Vestige/Vestige.csproj --no-restore -c Release --nologo
```

```text
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Release/net10.0/vestige.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.74
```

The build treats warnings as errors through `Directory.Build.props`, so zero
warnings is enforced rather than incidental.

## Tests

```sh
dotnet test tests/Vestige.Tests/Vestige.Tests.csproj --no-restore --nologo
```

```text
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Debug/net10.0/vestige.dll
  Vestige.Tests -> /home/sifr/Workspaces/sifr/repos/Vestige/tests/Vestige.Tests/bin/Debug/net10.0/Vestige.Tests.dll
Test run for /home/sifr/Workspaces/sifr/repos/Vestige/tests/Vestige.Tests/bin/Debug/net10.0/Vestige.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    47, Skipped:     0, Total:    47, Duration: 11 s - Vestige.Tests.dll (net10.0)
```

The 47 cases come from five suites:

- `CaptureIntegrationTests` runs three live EventPipe captures of
  `samples/AllocationWorkload`: a version-1 capture, a version-2 capture with
  root analysis, and a version-3 capture with ownership paths. It checks the
  written JSON, the collected type and root data, and the diff. These tests
  return early on a non-Unix host or when the sample cannot be built, so an
  offline unit run passes without exercising the capture path.
- `DiffReportTests` covers positive-only type deltas, stable ordering, the
  strict budget boundary, allowlisting, version-1/2/3 round trips, incompatible
  version gates, and rejection of malformed or inconsistent documents.
- `HeapGraphBuilderTests` covers edge association, the truncated-edge failure,
  and shallow-byte aggregation by type name.
- `OwnershipRetentionTests` covers group sums against root-kind totals, the
  type split, evidence construction and truncation, determinism, shared-object
  exclusion, candidate-only evidence on growth, and impossible group counts.
- `RetentionGraphTests` covers reachability across shared references, exclusive
  dominator retention, unrooted objects, root-kind partition and determinism.

## Package

```sh
dotnet pack src/Vestige/Vestige.csproj --no-restore -c Release -o artifacts --nologo
```

```text
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Release/net10.0/vestige.dll
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Release/net10.0/publish/
  Successfully created package '/home/sifr/.cache/vestige-tmp/artifacts/vestige-cli.0.2.0.nupkg'.
```

The package is 5,571,016 bytes and contains the tool settings, the assembly, the
README and the licence:

```text
vestige-cli.nuspec
tools/net10.0/any/DotnetToolSettings.xml
tools/net10.0/any/vestige.dll
README.md
LICENSE
```

The nuspec declares `<license type="expression">MIT</license>` and
`Copyright (c) 2026 Mohamed Salahy`, so the package metadata matches the
repository licence.

It installs from a local source into a fresh tool manifest:

```sh
cd /home/sifr/.cache/vestige-tmp/tool-final-1836410
dotnet new tool-manifest --force
dotnet tool install vestige-cli --version 0.2.0 --add-source /home/sifr/Workspaces/sifr/repos/Vestige/artifacts --ignore-failed-sources
dotnet vestige --help
```

```text
You can invoke the tool from this directory using the following commands: 'dotnet tool run vestige' or 'dotnet vestige'.
Tool 'vestige-cli' (version '0.2.0') was successfully installed. Entry is added to the manifest file /home/sifr/.cache/vestige-tmp/tool-final-1836410/dotnet-tools.json.
Usage: vestige diff <baseline.json> <candidate.json> [--fail-over <bytes>] [--allow <type>] [--by-root-kind [--fail-over-root-kind <bytes>]] [--by-ownership [--fail-over-ownership <bytes>]]
       vestige capture --pid <process-id> --output <snapshot.json> [--duration <milliseconds>] [--root-analysis] [--ownership-paths]
Compare retained bytes and object counts by type. Exit 1 when the budget is exceeded.
--by-ownership also reports which retained type grew under which root kind, with an observed ownership path.
```

## End-to-end capture and diff

The fixture is `samples/RetentionLeak`. It allocates one array of
`RetentionLeak.RetainedRecord` and stores it in a static field, which makes the
array a normal GC root. Each record is 64 bytes, so 65,536 records are
4,194,304 bytes of payload.

The baseline process holds no records. The candidate process holds 65,536. They
are separate runs, as a regression gate should be.

```sh
V=/home/sifr/Workspaces/sifr/repos/Vestige
D=/home/sifr/.cache/vestige-tmp/demo
mkdir -p "$D"
cd "$D"

"$V/samples/RetentionLeak/bin/Release/net10.0/RetentionLeak" --records 0 --hold 120 &
baseline=$!
sleep 1
"$V/src/Vestige/bin/Release/net10.0/vestige" capture \
  --pid "$baseline" --output baseline.json --duration 2000 --ownership-paths
kill "$baseline"

"$V/samples/RetentionLeak/bin/Release/net10.0/RetentionLeak" --records 65536 --hold 120 &
candidate=$!
sleep 1
"$V/src/Vestige/bin/Release/net10.0/vestige" capture \
  --pid "$candidate" --output candidate.json --duration 2000 --ownership-paths
kill "$candidate"
```

```text
baseline workload: RetentionLeak PID 1806639, records 0
Wrote heap snapshot to baseline.json
baseline capture exit=0
candidate workload: RetentionLeak PID 1806713, records 65536
Wrote heap snapshot to candidate.json
candidate capture exit=0
```

Both snapshots are version 3. The baseline has 109 types, 3 root kinds and 90
ownership groups. The candidate has 111 types, 3 root kinds and 92 ownership
groups. The candidate contains this type and group:

```json
{ "name": "RetentionLeak.RetainedRecord[]", "retainedBytes": 4194328, "objectCount": 1 }
```

```json
{
  "kind": 0,
  "type": "RetentionLeak.RetainedRecord[]",
  "retainedBytes": 4194328,
  "objectCount": 1,
  "rootCount": 1,
  "evidence": {
    "path": ["Stack", "System.Object[]", "RetentionLeak.RetainedRecord[]"],
    "depth": 1,
    "truncated": false
  }
}
```

The byte total is 65,536 times 64 plus 24 bytes of array header. The baseline
snapshot has no `RetentionLeak.RetainedRecord[]` type at all, so the diff can
attribute the whole array to a new root-reachable object.

The failing gate:

```sh
"$V/src/Vestige/bin/Release/net10.0/vestige" diff baseline.json candidate.json --by-ownership --fail-over 4194304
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
Retention budget exceeded: 4194400 > 4194304 bytes.
exit=1
```

The passing gate, with a budget above the measured total:

```sh
"$V/src/Vestige/bin/Release/net10.0/vestige" diff baseline.json candidate.json --by-ownership --fail-over 8388608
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

The root-kind gate sees the same growth:

```sh
"$V/src/Vestige/bin/Release/net10.0/vestige" diff baseline.json candidate.json --by-root-kind --fail-over-root-kind 4194304
```

```text
Type | Before bytes | After bytes | Delta bytes | Delta objects
RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1
System.TimeSpan | 0 | 72 | +72 | +3
Retained-byte increase: 4194400; object-count increase: 4
Root kind | Before bytes | After bytes | Delta bytes | Delta objects
Stack | 53346 | 4247746 | +4194400 | +4
Exclusive root-kind retention increase: 4194400; object-count increase: 4
Root-kind retention budget exceeded: 4194400 > 4194304 bytes.
exit=1
```

The `System.TimeSpan` row and the Stack root-kind baseline of 53,346 bytes are
runtime state that differs slightly between two processes. They are real
measurements, not injected values. The 4,194,328-byte array delta is the known
leak, and it is the first row in every report.

The totals can move by a few hundred bytes between runs because the runtime
allocates different internal objects on different runs. The leaked type does
not. A gate should set its budget with that noise in mind, or filter known
runtime types with `--allow`.

## What this evidence does not prove

The sample proves that a custom array type with a known size is captured,
identified by name, attributed to a Stack root with an ownership chain, and
gated by a strict byte budget. It does not prove that every heap shape or every
runtime version produces the same runtime noise, and it does not exercise heaps
near the 500,000-node limit. The unit suite covers the graph algorithms on small
hand-built graphs; the live tests cover the capture path on a small real
process. Large production heaps remain outside the tested range.
