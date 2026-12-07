# DataWarehouse current-source benchmark evidence review — run 47722467513

## Evidence identity

| Field | Value |
|---|---|
| Workflow | [DataWarehouse Benchmarks run 47722467513](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/runs/47722467513) |
| Benchmark harness commit | `afa8d8e1f193ee7a45064981fa5293129587c1fa` |
| DataWarehouse source commit | `53d18f33321ffbb6b0e3457e1c39c244ca4e6a71` |
| Runtime | .NET 10.0.15, x64 RyuJIT |
| SDK | .NET SDK 10.0.404 |
| Host | Ubuntu 26.04, AMD EPYC 9V45 hosted runner |
| CPU allocation | 1 CPU allocation; host reports 2 physical / 4 logical cores |
| BenchmarkDotNet | 0.15.2 |
| Artifact | [Raw BenchmarkDotNet reports and environment manifest](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/runs/47722467513) |

The workflow built and executed the configured benchmark suite and uploaded its raw artifact. The manifest confirms that the benchmark harness consumed the exact DataWarehouse source SHA shown above.

## Measurement-quality finding

**This run is not a valid microbenchmark baseline.** The raw BenchmarkDotNet logs show workload samples at approximately the same duration as the harness-overhead samples. After overhead subtraction, some measurements collapse to zero or implausible sub-nanosecond values. For example, the array read control has a reported mean of 0.0104 ns; the 0%-dirty `CopyDirtySlots` case reports 0.0283 ns; and the dirty-word mutation prototype reports values near zero. These cannot be interpreted as physical operation latency.

The log also contains repeated zero-duration adjusted workload samples for the array control. The issue is not a failed build or a missing artifact: it is inadequate separation between tiny operations and the benchmark harness. A green benchmark workflow confirms execution, not measurement validity.

Do not use the AccessRead, AccessWrite, TrackingQuery, Lifecycle, 0%-dirty enumeration, or DirtyWordSummaryMutation rows from this run to claim per-operation speed or compare implementations. They need batched operations per invocation, declared `OperationsPerInvoke`, observable non-constant results, and raw-log quality review. The corrective work is tracked in [benchmark issue #3](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/issues/3).

## Longer-duration exploratory observations

The following cases are materially longer than the observed overhead floor and are retained as **single-run exploratory measurements**, not stable regression thresholds:

### Dirty-slot enumeration

| Dirty density | Mean | Interpretation |
|---:|---:|---|
| 0% | 0.0283 ns | Invalid; overhead-dominated early-return path |
| 1% | 928.4711 ns | Exploratory sparse enumeration observation |
| 50% | 18,498.5793 ns | Exploratory enumeration observation |
| 100% | 36,518.3769 ns | Exploratory dense enumeration observation |

The current implementation has an early return when the destination is empty or `DirtyCount == 0`. The 0%-dirty result is not a credible latency measurement of that branch and must be re-measured in a batch. The other densities enumerate actual dirty slots and are longer-running, but still require repeat runs and controlled comparability before regression use.

### Shared-lake allocation and growth

| Workload | Parameters | Mean | Allocated managed bytes |
|---|---|---:|---:|
| Shared-lake shelf allocate/free | 1 shelf | 351.5 ns | 2.41 KB |
| Shared-lake shelf allocate/free | 16 shelves | 5,079.3 ns | 38.63 KB |
| Shared-lake shelf allocate/free | 128 shelves | 49,724.1 ns | 309 KB |
| Native region create/release | one region/shelf | 516.5 ns | 3.15 KB |
| Populate + grow | 64 → 4,096 slots | 2.685 μs | 33.96 KB |
| Populate + grow | 64 → 65,536 slots | 219.789 μs | 529.07 KB |
| Populate + grow | 1,024 → 4,096 slots | 7.625 μs | 41.7 KB |
| Populate + grow | 1,024 → 65,536 slots | 234.421 μs | 536.8 KB |

These methods include managed shelf/sidecar creation and disposal as described by their harness source. They are end-to-end workload timings, not isolated allocator instruction costs. The shared-lake benchmark retains the warehouse/region between invocations; the native-region benchmark creates and disposes a fresh warehouse/region.

### Dirty-word summary prototype

The benchmark-only prototype compares scanning all dirty bitmap words with a second-level summary bitmap. It does not modify production DataWarehouse code. The summary bitmap uses 128 bytes for the 65,536-slot case.

The longer enumeration cases show that a summary can help some sparse/clustered distributions but does not consistently beat the full scan across all distributions and densities. The separate mutation microbenchmark is overhead-dominated and cannot quantify the cost of maintaining the summary. Therefore **do not adopt the summary bitmap in production from this evidence**. Rework the batch methodology and measure both mutation and enumeration before deciding.

## Required next benchmark pass

1. Batch many operations inside each invocation and set `OperationsPerInvoke` so method/loop overhead is amortized.
2. Make every batch return an observable checksum or use a BenchmarkDotNet consumer; inspect generated code when results are suspicious.
3. Keep no-op/empty-path cases as explicitly named branch-cost experiments, not as generic enumeration latency.
4. Inspect raw workload and overhead samples; reject any result that collapses to zero or remains too close to the overhead floor.
5. Repeat the corrected suite against the same DataWarehouse source SHA where possible, then retain the full raw artifact and environment manifest.
6. Keep the benchmark-only dirty-word prototype separate from production code until both mutation and enumeration costs are validly measured.

## Interpretation boundary

This report records what happened in one hosted run. It does not establish universal performance, a stable baseline, or a release claim. The earlier [2026-12-05 findings](DATAWAREHOUSE_FINDINGS_2026-12-05_RUN_47474000462.md) remain historical measurements against their own earlier source SHA. Neither report authorizes production optimization without comparable evidence.

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>