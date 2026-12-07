# DataWarehouse Benchmark Findings — run 47474000462

## Evidence identity

| Field | Value |
|---|---|
| Workflow | [DataWarehouse Benchmarks run #30](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/runs/47474000462) |
| Benchmark harness commit | `b56f44e87322f01ebb9ba829a4904e4e81258c98` |
| DataWarehouse source commit | `8d6ca600f4854ec1fddc33a862d840c2846a9658` |
| Runtime | .NET 10.0.15, x64 RyuJIT |
| SDK | .NET SDK 10.0.404 |
| Host | Ubuntu 26.04.1, AMD EPYC 9V74 hosted VM |
| CPU allocation | 1 CPU allocation; 2 physical / 4 logical cores reported by host |
| BenchmarkDotNet | 0.15.2 |
| Artifact | [Raw BenchmarkDotNet reports and environment manifest](https://github.com/TrentBest/TheSingularityWorkshop.Benchmarks.DataWarehouse/actions/runs/47474000462/artifacts/15913471160) |

This is the first completed run of the corrected harness against the shared-region allocator source. The workflow built the harness, executed all configured benchmark classes, validated that measurements and full JSON reports existed, and uploaded the artifact.

These are exploratory measurements from one hosted run, not a stable regression baseline. Hosted VM scheduling, CPU frequency, virtualization, runtime/JIT changes, and benchmark noise can affect results. Re-run before making release-level claims.

## Current-source applicability

This report is an immutable record of measurements against DataWarehouse source commit `8d6ca600f4854ec1fddc33a862d840c2846a9658`. Subsequent development added an early return in `DataShelf.CopyDirtySlots` when the destination is empty or `DirtyCount == 0`, with a dedicated regression test. The **0%-dirty enumeration measurement above does not represent that newer production path**. Treat every result in this report as historical evidence for its exact source/harness/environment tuple, not as a current-head baseline. The benchmark workflow has been advanced to DataWarehouse development revision `53d18f33321ffbb6b0e3457e1c39c244ca4e6a71`; its new run must complete and its raw artifact be reviewed before updating current performance conclusions.

## Selected measurements

### Access

| Operation | Mean | Relative to array control |
|---|---:|---:|
| Array sequential read | 0.2889 ns | 1.00x |
| Dictionary sequential read | 2.7461 ns | 9.51x |
| DataShelf validated-handle sequential read | 2.3607 ns | 8.17x |
| Array sequential write | 0.5587 ns | 1.00x |
| Dictionary sequential write | 10.6997 ns | 19.16x |
| DataShelf write + dirty transition + clean | 8.3546 ns | 14.96x |

The DataShelf read case is about 14% faster than this dictionary read case; the DataShelf write/dirty round trip is about 22% faster than this dictionary write case. Those comparisons are workload-specific and not semantically identical. The DataShelf path validates shelf identity, slot, generation, liveness and updates sideband state; the dictionary path performs a key lookup and value update. The array is a lower-bound control, not a substitute for those semantics.

Sub-nanosecond array-control measurements should be interpreted as a highly optimized tight-loop lower bound, not as a general end-to-end access latency.

### Lifecycle

| Operation | Mean |
|---|---:|
| DataShelf allocate + free | 14.920 ns |
| Dictionary add + remove | 7.417 ns |

This result does **not** prove the dictionary is a better lifecycle design. DataShelf allocation clears native payload bytes and updates alive/dirty counts and bitmaps, while the dictionary operation has different ownership, initialization, and stale-handle semantics. The next benchmark revision should add semantically aligned lifecycle cases and split initialization/clear cost from free-list and generation bookkeeping.

### Tracking and dirty enumeration

| Operation / dirty density | Mean |
|---|---:|
| IsAlive(valid handle) | 1.823 ns |
| IsDirty(clean handle) | 2.598 ns |
| TryGetHandle(live slot) | 1.324 ns |
| GetRef + MarkClean dirty round trip | 8.232 ns |
| CopyDirtySlots, 0% dirty, 65,536 slots | 843.8 ns |
| CopyDirtySlots, 1% dirty, 65,536 slots | 1,330.8 ns |
| CopyDirtySlots, 50% dirty, 65,536 slots | 25,177.1 ns |
| CopyDirtySlots, 100% dirty, 65,536 slots | 49,631.7 ns |

The current dirty enumeration scans the dirty bitmap words and visits set bits. Its time grows with both bitmap scan length and the number of dirty slots emitted. The empty and sparse cases expose an opportunity: a small hierarchical summary bitmap could let enumeration skip zero bitmap words. That spends a tiny amount of additional memory and adds work to dirty-state transitions, so it must be benchmarked against the current implementation at 0%, 1%, 10%, 50%, 90%, and 100% density before adoption.

### Shared region and growth

| Operation | Parameters | Mean | Allocated managed bytes |
|---|---|---:|---:|
| Shared-lake shelf allocate/free | 1 shelf | 722.1 ns | 2.41 KB |
| Shared-lake shelf allocate/free | 16 shelves | 8,008.8 ns | 38.63 KB |
| Shared-lake shelf allocate/free | 128 shelves | 65,785.4 ns | 309 KB |
| Native region create/release | one region/shelf | 695.3 ns | 3.15 KB |
| Populate + grow | 64 → 4,096 slots | 4.598 μs | 33.96 KB |
| Populate + grow | 64 → 65,536 slots | 250.208 μs | 529.07 KB |
| Populate + grow | 1,024 → 4,096 slots | 11.850 μs | 41.7 KB |
| Populate + grow | 1,024 → 65,536 slots | 261.649 μs | 536.8 KB |

The shared-lake benchmark retains the warehouse/region between invocations, but creates and disposes shelf objects and their managed sidecar arrays on every invocation. The measured allocation therefore includes managed shelf metadata and lifecycle costs; it is not simply the cost of carving bytes from a warm native region.

Growth is an end-to-end operation: it allocates replacement metadata and a replacement page run, copies the existing payload, commits the replacement and releases the old run. The measurements are useful as a starting point, but the benchmark should next isolate allocation, payload-copy, metadata-copy, and reclamation costs.

## Memory is a resource to spend deliberately

For the current four sidecar arrays, element storage is:

`MetadataBytes = 8 × Capacity + 16 × ceil(Capacity / 64)`

That is two 32-bit arrays (free slots and generations) plus two 64-bit bitmaps (alive and dirty), excluding CLR array/object headers and allocator metadata.

At 65,536 slots this is 540,672 bytes, or 8.25 bytes per slot, before payload storage and native buddy-block rounding. This is a transparent trade-off: extra sideband memory buys O(1) slot allocation, generation-safe handles, liveness checks, and dirty tracking without per-record managed objects or dictionary lookups.

The design target is not minimum bytes. It is minimum total work for the actual workload, with memory spent where it removes repeated scans, copies, allocations, synchronization, parsing, or indirection.

## Optimization decisions supported by this run

1. **Keep the current validated-handle access path as a promising candidate.** It beat the dictionary control in these sequential read/write cases, but repeat the run and broaden random/hot/cold access before generalizing.
2. **Investigate sparse dirty enumeration.** Prototype a hierarchical non-empty-word summary as a benchmark-only branch of the experiment, measure the added mutation cost, and retain it only if end-to-end workloads win.
3. **Decompose lifecycle cost.** Separate payload clearing, free-stack operations, generation advancement, bitmap updates, and handle creation. Do not optimize away required semantics merely to win an unfair comparison.
4. **Measure capacity and record-size scaling.** Add 1K, 64K, 1M and larger capacities, small and large unmanaged records, and explicit clear-on-allocation alternatives.
5. **Measure memory for throughput, not as an isolated minimization goal.** Report per-slot sidecar bytes, native reserved/allocated bytes, managed allocation, and the time saved by each added structure.
6. **Repeat on a less constrained runner and retain multiple samples.** Do not set CI thresholds from this one hosted VM run.

## Limitations

- One completed hosted run; no repeated-run confidence interval across independent machines.
- One sequential access pattern for the access comparison; random and hot/cold patterns are not yet present.
- Dictionary and DataShelf lifecycle operations do not perform identical semantics.
- Shared-shelf allocation includes managed object/sidecar-array allocation.
- The suite does not yet isolate all sub-costs of growth, clearing, or region allocation.
- No performance thresholds are enforced by CI.
- The source pin is `8d6ca600...`; the later DataWarehouse development HEAD `c1eec213...` contains documentation/root-README changes only, not a different implementation under test.

## Next experiment

Build a dirty-word summary benchmark without changing the production implementation first. Compare the existing full bitmap scan with a hierarchical summary at the same capacities and dirty densities. Include both enumeration-only and mutation-plus-enumeration workloads. This directly tests whether spending a few extra bytes can save elapsed time in sparse-change workloads.
