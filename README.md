<p align="center">
  <a href="https://github.com/TrentBest/TheSingularityWorkshop.Visualize">
    <img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop" width="720" />
  </a>
</p>

# TheSingularityWorkshop.Benchmarks.DataWarehouse

[![Benchmarks](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/workflows/benchmark.yml/badge.svg?branch=development)](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/workflows/benchmark.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Last commit](https://img.shields.io/github/last-commit/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/development)](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/commits/development)

[![Sith Policy](assets/sith-policy.svg)](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/workflows/sith-policy.yml)

## Branch policy

This repository follows the two-branch Sith policy:

- **`development`** is the active integration branch for current source, dependency integration, builds, tests, and documentation.
- **`master`** is the release-aligned branch and preserves the last published/released state. It is not the place for ongoing development work.

Keep routine changes on `development`. Promotion to `master`, package publication, and external releases are separate governed actions. Site deployment, where configured, follows this repository's explicit workflow and does not change the roles of the two branches.

**[Enter the Memory Systems Deck](https://trentbest.github.io/TheSingularityWorkshop.Benchmarks.DataWarehouse/)** — explore the DataWarehouse benchmark families through a diegetic instrumentation console.

The experience is a catalog navigator, not live telemetry. The latest completed run is documented with source/harness provenance and explicit limitations; performance conclusions remain workload-specific.
**The performance laboratory for the Workshop's low-level DataWarehouse.**

## 00 Identity

This repository is the performance laboratory for the Workshop's low-level DataWarehouse library.

Its job is to make performance claims reproducible, workload-specific, and reviewable—not to produce a single flattering number.

## From question to evidence

```mermaid
flowchart LR
    Question["Performance question"]
    Identity["Stable benchmark ID"]
    Setup["Controlled setup"]
    Measure["BenchmarkDotNet measurement"]
    Report["Raw report artifact"]
    Review["Compare same workload and environment"]
    Question --> Identity --> Setup --> Measure --> Report --> Review
```

*Conceptual measurement workflow. The current CI workflow builds and runs the configured suite, fails if generated BenchmarkDotNet projects fail to build or no measurements execute, and uploads raw reports. It does not yet enforce performance thresholds or automatically validate cross-run comparability.*

## 01 What

The suite currently measures sequential reads and writes, slot allocation/reclamation, shared-lake page-run allocation/reuse, native-region creation/release, shelf capacity growth with live records, handle-state queries, dirty-slot-to-handle resolution, dirty-state transitions, and dirty-slot enumeration at controlled dirty densities. It uses BenchmarkDotNet in Release mode and preserves reports as workflow artifacts.

## 02 Why

A benchmark result is meaningful only when the operation, setup, baseline, environment, and measured work are clear. An array access is a useful lower-bound control, not a semantically identical replacement for a generation-checked handle and dirty-bit update.

Results describe the named workload on the recorded machine and runtime. They do not establish universal superiority.

## 03 How

- Keep benchmark IDs stable and specific so historical results remain attributable.
- Separate reads, writes, allocation, reclamation, dirty tracking, and scaling.
- Keep setup/teardown outside the measured operation unless setup cost is itself the subject.
- Use baselines only within comparable operation categories.
- Preserve reports; state the runtime, hardware, revision, and input scale when publishing conclusions.
- Treat performance regressions as evidence to investigate, not as unexplained noise or an automatic failure until thresholds are explicitly justified.

## 04 See it in a minute

Requires the .NET 10 SDK and both repositories checked out as sibling directories:

```text
workspace/
├── TheSingularityWorkshop.DataWarehouse/
└── TheSingularityWorkshop.Benchmarks.DataWarehouse/
```

Run the full suite:

```sh
dotnet run --project TheSingularityWorkshop.Benchmarks.DataWarehouse.csproj -c Release
```

Filter to a suite:

```sh
dotnet run --project TheSingularityWorkshop.Benchmarks.DataWarehouse.csproj -c Release -- --filter '*AccessReadBenchmarks*'
dotnet run --project TheSingularityWorkshop.Benchmarks.DataWarehouse.csproj -c Release -- --filter '*LifecycleBenchmarks*'
dotnet run --project TheSingularityWorkshop.Benchmarks.DataWarehouse.csproj -c Release -- --filter '*TrackingQueryBenchmarks*'
dotnet run --project TheSingularityWorkshop.Benchmarks.DataWarehouse.csproj -c Release -- --filter '*DirtyEnumerationBenchmarks*'
```

The project references the sibling source checkout intentionally while the library is under reconstruction. No NuGet package is published or required.

## 05 Available documentation and theory

- [Documentation inventory and diagram status](docs/DocumentationInventory.md)
- [Benchmark definitions](Benchmarks/)
- [Automated workflow](.github/workflows/benchmark.yml)
- [DataWarehouse implementation](https://github.com/TrentBest/TheSingularityWorkshop.DataWarehouse)
- [BenchmarkDotNet documentation](https://benchmarkdotnet.org/)

## Benchmark catalog

| Benchmark ID | What it measures | Current comparison |
|---|---|---|
| `DWH-ACCESS-READ-ARRAY` | Sequential record read control | Array lower bound |
| `DWH-ACCESS-READ-DICTIONARY` | Sequential record read | Dictionary lookup |
| `DWH-ACCESS-READ-DATASHELF` | Sequential record read | Validated DataShelf handle |
| `DWH-ACCESS-WRITE-ARRAY` | Sequential record write control | Array lower bound |
| `DWH-ACCESS-WRITE-DICTIONARY` | Sequential record write | Dictionary lookup/update |
| `DWH-ACCESS-WRITE-DATASHELF-DIRTY-ROUNDTRIP` | Record write plus dirty-bit set/clear | Validated handle and dirty-state round trip |
| `DWH-LIFECYCLE-ALLOCATE-FREE` | Slot allocation and reclamation | DataShelf free-stack path |
| `DWH-LIFECYCLE-DICTIONARY-ADD-REMOVE` | Add/remove lifecycle control | Dictionary |
| `DWH-LAKE-SHARED-SHELF-ALLOCATE-FREE` | Allocate/reclaim 1, 16, or 128 shelves from a retained shared region | Shared lake buddy allocator |
| `DWH-LAKE-REGION-CREATE-RELEASE` | Create and release a native backing region | Native region allocation lifecycle |
| `DWH-GROWTH-POPULATE-AND-ENSURE-CAPACITY` | Populate live records and grow shelf capacity | Page-run replacement and metadata/payload preservation |
| `DWH-TRACKING-IS-ALIVE` | Valid-handle liveness query | DataShelf liveness bitmap and handle validation |
| `DWH-TRACKING-IS-DIRTY` | Clean-handle dirty-state query | DataShelf dirty bitmap and handle validation |
| `DWH-TRACKING-TRY-GET-HANDLE` | Resolve a live slot index to its current generation-checked handle | DataShelf handle reconstruction from side-band generation state |
| `DWH-TRACKING-DIRTY-ROUNDTRIP` | Clean/dirty transition pair | Repeated dirty-bit transition on a valid handle |
| `DWH-TRACKING-COPY-DIRTY-SLOTS` | Dirty slot enumeration | 0%, 1%, 50%, and 100% dirty density, 65,536-slot shelf |

The access suite uses 65,536 pre-created records and cycles through them sequentially. Setup and teardown are outside the measured operations. For the DataShelf write case, each timed invocation writes through the validated handle (setting the dirty bit) and then marks it clean again. This deliberately measures the full dirty-bit transition round trip plus the record mutation, not an isolated pointer write. Read and write comparisons use separate lower-bound controls; they are not claimed to be semantically identical implementations.

## Last completed measured findings — historical source revision

[DataWarehouse Benchmark Findings — run 47474000462](docs/DATAWAREHOUSE_FINDINGS_2026-12-05_RUN_47474000462.md) records the completed shared-region allocator run against DataWarehouse source `8d6ca600f4854ec1fddc33a862d840c2846a9658`, including source/harness commits, runtime and hosted CPU environment, stable-ID measurements, memory accounting, interpretation limits, and next experiments. The current-source run [47722467513](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/runs/47722467513) completed against DataWarehouse development revision `53d18f33321ffbb6b0e3457e1c39c244ca4e6a71`; its raw artifact was reviewed. **Measurement-quality caveat:** raw BenchmarkDotNet logs show that several tiny-operation rows are dominated by harness overhead and collapse to implausible near-zero adjusted times. Do not use access/tracking/mutation microbenchmark rows from this run as performance claims. Longer dirty-enumeration, shared-region allocation, native-region lifecycle, and growth cases are retained as single-run exploratory observations, not stable regression baselines. See the [current-run evidence review](docs/DATAWAREHOUSE_FINDINGS_2026-12-07_RUN_47722467513.md) and [corrective benchmark issue #3](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/issues/3).

Selected results from this single exploratory run:
- DataShelf sequential read: **2.3607 ns**, versus dictionary read **2.7461 ns**.
- DataShelf write + dirty/clean round trip: **8.3546 ns**, versus dictionary write **10.6997 ns**.
- DataShelf allocate/free: **14.920 ns**; dictionary add/remove **7.417 ns**, but these operations do not have equivalent initialization, generation, or stale-handle semantics.
- Dirty enumeration over 65,536 slots: **843.8 ns** at 0% dirty, **1.331 μs** at 1%, **25.177 μs** at 50%, and **49.632 μs** at 100%.

These are workload-specific observations, not a universal database/dictionary comparison or a stable regression baseline. **They are measurements of the exact historical source SHA recorded in the report, not the current DataWarehouse HEAD.** The current production implementation includes an early return for empty destinations and fully clean shelves in `CopyDirtySlots`; therefore the 0%-dirty figure above does not describe the current clean-shelf path. The benchmark workflow is being advanced to the current exact DataWarehouse source revision, and the resulting run must complete before new current-source conclusions are published. The report identifies sparse dirty enumeration as the next experiment: test a small hierarchical summary bitmap, spending a little more memory to avoid scanning empty bitmap words, and measure both mutation and enumeration costs before changing production code.

The earlier [2026-11-06 findings](docs/DATAWAREHOUSE_FINDINGS_2026-11-06_RUN_42186813963.md) remain historical because they predate the shared-region allocator.

## Planned coverage—not results

1. Capacity scaling: 1, 64, 1K, 64K, and million-slot shelves.
2. Random versus sequential access; hot versus cold working sets.
3. Allocation/free churn and fragmentation behavior.
4. Broader dirty-bit state transitions, larger capacity sweeps, and density scaling beyond the initial 65,536-slot enumeration cases.
5. Page alignment and record-size effects.
6. Allocation count and managed bytes on the steady-state path.
7. Region fragmentation and random allocate/free interleavings.
8. Handle-validation overhead with direct pointer/index controls.
9. Multiple shelves and independent data types.

These are planned categories, not measured results. The current CI workflow confirms that the configured harness runs and produces artifacts; it does not yet establish a performance winner or enforce regression limits.

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>
