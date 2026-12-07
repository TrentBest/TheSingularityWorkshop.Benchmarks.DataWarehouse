using BenchmarkDotNet.Attributes;
using TheSingularityWorkshop.DataWarehouse;
using Warehouse = TheSingularityWorkshop.DataWarehouse.DataWarehouse;

namespace TheSingularityWorkshop.Benchmarks.DataWarehouse.Benchmarks;

[MemoryDiagnoser]
public class AccessReadBenchmarks
{
    private const int RecordCount = 65_536;
    private const int BatchSize = 4096;
    private Payload[] _array = null!;
    private Dictionary<int, Payload> _dictionary = null!;
    private Warehouse _warehouse = null!;
    private DataShelf<Payload> _shelf = null!;
    private DataHandle[] _handles = null!;
    private int _cursor;

    [GlobalSetup]
    public void Setup()
    {
        _array = new Payload[RecordCount];
        _dictionary = new Dictionary<int, Payload>(RecordCount);
        _warehouse = new Warehouse();
        _shelf = _warehouse.CreateShelf<Payload>(RecordCount);
        _handles = new DataHandle[RecordCount];

        for (var i = 0; i < RecordCount; i++)
        {
            var value = new Payload { A = i * 17L, B = i * 31L, State = i };
            _array[i] = value;
            _dictionary.Add(i, value);
            if (!_shelf.TryAllocate(out _handles[i]))
                throw new InvalidOperationException("Unexpected shelf exhaustion during setup.");
            _shelf.GetRef(_handles[i]) = value;
            _shelf.MarkClean(_handles[i]);
        }
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = BatchSize, Description = "DWH-ACCESS-READ-ARRAY")]
    public long ArrayRead()
    {
        long checksum = 0;
        for (var i = 0; i < BatchSize; i++)
            checksum += _array[NextIndex()].A;
        return checksum;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-ACCESS-READ-DICTIONARY")]
    public long DictionaryRead()
    {
        long checksum = 0;
        for (var i = 0; i < BatchSize; i++)
            checksum += _dictionary[NextIndex()].A;
        return checksum;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-ACCESS-READ-DATASHELF")]
    public long DataShelfRead()
    {
        long checksum = 0;
        for (var i = 0; i < BatchSize; i++)
            checksum += _shelf.Read(_handles[NextIndex()]).A;
        return checksum;
    }

    [GlobalCleanup]
    public void Cleanup() => _warehouse.Dispose();

    private int NextIndex()
    {
        var index = _cursor++;
        if (_cursor == RecordCount) _cursor = 0;
        return index;
    }

    public struct Payload
    {
        public long A;
        public long B;
        public int State;
    }
}

[MemoryDiagnoser]
public class AccessWriteBenchmarks
{
    private const int RecordCount = 65_536;
    private const int BatchSize = 4096;
    private Payload[] _array = null!;
    private Dictionary<int, Payload> _dictionary = null!;
    private Warehouse _warehouse = null!;
    private DataShelf<Payload> _shelf = null!;
    private DataHandle[] _handles = null!;
    private int _cursor;

    [GlobalSetup]
    public void Setup()
    {
        _array = new Payload[RecordCount];
        _dictionary = new Dictionary<int, Payload>(RecordCount);
        _warehouse = new Warehouse();
        _shelf = _warehouse.CreateShelf<Payload>(RecordCount);
        _handles = new DataHandle[RecordCount];

        for (var i = 0; i < RecordCount; i++)
        {
            var value = new Payload { A = i * 17L, B = i * 31L, State = i };
            _array[i] = value;
            _dictionary.Add(i, value);
            if (!_shelf.TryAllocate(out _handles[i]))
                throw new InvalidOperationException("Unexpected shelf exhaustion during setup.");
            _shelf.GetRef(_handles[i]) = value;
            _shelf.MarkClean(_handles[i]);
        }
    }

    // Return the written value so the benchmark harness must observe the result.
    [Benchmark(Baseline = true, OperationsPerInvoke = BatchSize, Description = "DWH-ACCESS-WRITE-ARRAY")]
    public int ArrayWrite()
    {
        var checksum = 0;
        for (var i = 0; i < BatchSize; i++)
            checksum += ++_array[NextIndex()].State;
        return checksum;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-ACCESS-WRITE-DICTIONARY")]
    public int DictionaryWrite()
    {
        var checksum = 0;
        for (var i = 0; i < BatchSize; i++)
        {
            var index = NextIndex();
            var value = _dictionary[index];
            value.State++;
            _dictionary[index] = value;
            checksum += value.State;
        }
        return checksum;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-ACCESS-WRITE-DATASHELF-DIRTY-ROUNDTRIP")]
    public int DataShelfWrite()
    {
        var checksum = 0;
        for (var i = 0; i < BatchSize; i++)
        {
            var handle = _handles[NextIndex()];
            _shelf.GetRef(handle).State++;
            var result = _shelf.Read(handle).State;
            // Reset dirty state so each subsequent visit measures the same round trip.
            _shelf.MarkClean(handle);
            checksum += result;
        }
        return checksum;
    }

    [GlobalCleanup]
    public void Cleanup() => _warehouse.Dispose();

    private int NextIndex()
    {
        var index = _cursor++;
        if (_cursor == RecordCount) _cursor = 0;
        return index;
    }

    public struct Payload
    {
        public long A;
        public long B;
        public int State;
    }
}
