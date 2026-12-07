using BenchmarkDotNet.Attributes;
using TheSingularityWorkshop.DataWarehouse;
using Warehouse = TheSingularityWorkshop.DataWarehouse.DataWarehouse;

namespace TheSingularityWorkshop.Benchmarks.DataWarehouse.Benchmarks;

/// <summary>
/// Isolates handle liveness and dirty-state queries from record payload access.
/// Setup is excluded from measurement; the queried handle remains valid throughout each run.
/// </summary>
[MemoryDiagnoser]
public class TrackingQueryBenchmarks
{
    private const int RecordCount = 65_536;
    private const int BatchSize = 4096;
    private Warehouse _warehouse = null!;
    private DataShelf<int> _shelf = null!;
    private DataHandle[] _handles = null!;
    private int _cursor;

    [GlobalSetup]
    public void Setup()
    {
        _warehouse = new Warehouse();
        _shelf = _warehouse.CreateShelf<int>(RecordCount);
        _handles = new DataHandle[RecordCount];

        for (var i = 0; i < RecordCount; i++)
        {
            if (!_shelf.TryAllocate(out _handles[i]))
                throw new InvalidOperationException("Unexpected shelf exhaustion during setup.");
            _shelf.GetRef(_handles[i]) = i;
        }

        // Make every record clean so IsDirty measures a stable false result.
        for (var i = 0; i < RecordCount; i++)
            _shelf.MarkClean(_handles[i]);
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-TRACKING-IS-ALIVE")]
    public int IsAliveValidHandle()
    {
        var matches = 0;
        for (var i = 0; i < BatchSize; i++)
            if (_shelf.IsAlive(NextHandle())) matches++;
        return matches;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-TRACKING-IS-DIRTY")]
    public int IsDirtyCleanHandle()
    {
        var matches = 0;
        for (var i = 0; i < BatchSize; i++)
            if (_shelf.IsDirty(NextHandle())) matches++;
        return matches;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-TRACKING-TRY-GET-HANDLE")]
    public int TryGetCurrentHandle()
    {
        var matches = 0;
        for (var i = 0; i < BatchSize; i++)
            if (_shelf.TryGetHandle(NextHandle().Slot, out _)) matches++;
        return matches;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-TRACKING-DIRTY-ROUNDTRIP")]
    public int MarkCleanAndRedirty()
    {
        var acknowledged = 0;
        for (var i = 0; i < BatchSize; i++)
        {
            var handle = NextHandle();
            var value = _shelf.Read(handle);
            _shelf.GetRef(handle) = value;
            if (_shelf.MarkClean(handle)) acknowledged++;
        }
        return acknowledged;
    }

    [GlobalCleanup]
    public void Cleanup() => _warehouse.Dispose();

    private DataHandle NextHandle()
    {
        var index = _cursor++;
        if (_cursor == RecordCount) _cursor = 0;
        return _handles[index];
    }
}

/// <summary>
/// Measures dirty-slot enumeration at controlled dirty densities.
/// The output buffer is allocated before measurement and is large enough for all dirty slots.
/// </summary>
[MemoryDiagnoser]
public class DirtyEnumerationBenchmarks
{
    private const int RecordCount = 65_536;
    private const int BatchSize = 64;
    private Warehouse _warehouse = null!;
    private DataShelf<int> _shelf = null!;
    private int[] _destination = null!;

    [Params(0, 1, 50, 100)]
    public int DirtyPercent { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _warehouse = new Warehouse();
        _shelf = _warehouse.CreateShelf<int>(RecordCount);
        _destination = new int[RecordCount];
        var handles = new DataHandle[RecordCount];

        for (var i = 0; i < RecordCount; i++)
        {
            if (!_shelf.TryAllocate(out handles[i]))
                throw new InvalidOperationException("Unexpected shelf exhaustion during setup.");
            _shelf.GetRef(handles[i]) = i;
        }

        var dirtyCount = RecordCount * DirtyPercent / 100;
        for (var i = dirtyCount; i < RecordCount; i++)
            _shelf.MarkClean(handles[i]);
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-TRACKING-COPY-DIRTY-SLOTS")]
    public int CopyDirtySlots()
    {
        var totalCopied = 0;
        for (var i = 0; i < BatchSize; i++)
            totalCopied += _shelf.CopyDirtySlots(_destination);
        return totalCopied;
    }

    [GlobalCleanup]
    public void Cleanup() => _warehouse.Dispose();
}
