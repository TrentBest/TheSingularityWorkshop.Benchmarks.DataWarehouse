using System.Numerics;
using BenchmarkDotNet.Attributes;

namespace TheSingularityWorkshop.Benchmarks.DataWarehouse.Benchmarks;

/// <summary>
/// Benchmark-only prototype: compare scanning every dirty bitmap word with a second-level
/// bitmap that identifies non-empty dirty words. No production DataWarehouse code is changed.
/// </summary>
[MemoryDiagnoser]
public class DirtyWordSummaryEnumerationBenchmarks
{
    private const int SlotCount = 65_536;
    private const int DirtyWordCount = SlotCount / 64;
    private const int SummaryWordCount = (DirtyWordCount + 63) / 64;
    private const int BatchSize = 32;

    [Params(0, 1, 10, 50, 90, 100)]
    public int DirtyPercent { get; set; }

    [Params("UniformRandom", "ContiguousCluster")]
    public string Distribution { get; set; } = "UniformRandom";

    private ulong[] _dirtyWords = null!;
    private ulong[] _summaryWords = null!;
    private int[] _destination = null!;
    private int _expectedDirtyCount;

    [GlobalSetup]
    public void Setup()
    {
        _dirtyWords = new ulong[DirtyWordCount];
        _summaryWords = new ulong[SummaryWordCount];
        _destination = new int[SlotCount];

        _expectedDirtyCount = SlotCount * DirtyPercent / 100;
        if (Distribution == "ContiguousCluster")
        {
            var firstSlot = (SlotCount - _expectedDirtyCount) / 2;
            for (var i = 0; i < _expectedDirtyCount; i++)
                SetDirty(firstSlot + i);
        }
        else
        {
            // Deterministic shuffle gives a reproducible, uniformly distributed set of
            // distinct dirty slots rather than the old evenly spaced pattern.
            var slots = Enumerable.Range(0, SlotCount).ToArray();
            var random = new Random(0x5EED);
            for (var i = slots.Length - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (slots[i], slots[j]) = (slots[j], slots[i]);
            }

            for (var i = 0; i < _expectedDirtyCount; i++)
                SetDirty(slots[i]);
        }

        var fullScanCount = ScanAllDirtyWordsOnce();
        var summaryScanCount = ScanNonEmptyDirtyWordsOnce();
        if (fullScanCount != _expectedDirtyCount || summaryScanCount != _expectedDirtyCount)
            throw new InvalidOperationException("Dirty-word prototype enumerators disagree with the expected dirty-slot count.");
    }

    private void SetDirty(int slot)
    {
        var wordIndex = slot >> 6;
        _dirtyWords[wordIndex] |= 1UL << (slot & 63);
        _summaryWords[wordIndex >> 6] |= 1UL << (wordIndex & 63);
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = BatchSize, Description = "DWH-EXPERIMENT-SCAN-ALL-DIRTY-WORDS")]
    public int ScanAllDirtyWords()
    {
        var totalWritten = 0;
        for (var i = 0; i < BatchSize; i++)
            totalWritten += ScanAllDirtyWordsOnce();
        return totalWritten;
    }

    private int ScanAllDirtyWordsOnce()
    {
        var written = 0;
        for (var wordIndex = 0; wordIndex < _dirtyWords.Length && written < _destination.Length; wordIndex++)
        {
            var word = _dirtyWords[wordIndex];
            while (word != 0 && written < _destination.Length)
            {
                var bit = BitOperations.TrailingZeroCount(word);
                _destination[written++] = (wordIndex * 64) + bit;
                word &= word - 1;
            }
        }

        return written;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-EXPERIMENT-SCAN-NONEMPTY-WORD-SUMMARY")]
    public int ScanNonEmptyDirtyWords()
    {
        var totalWritten = 0;
        for (var i = 0; i < BatchSize; i++)
            totalWritten += ScanNonEmptyDirtyWordsOnce();
        return totalWritten;
    }

    private int ScanNonEmptyDirtyWordsOnce()
    {
        var written = 0;
        for (var summaryIndex = 0; summaryIndex < _summaryWords.Length && written < _destination.Length; summaryIndex++)
        {
            var summary = _summaryWords[summaryIndex];
            while (summary != 0 && written < _destination.Length)
            {
                var summaryBit = BitOperations.TrailingZeroCount(summary);
                var wordIndex = (summaryIndex * 64) + summaryBit;
                if (wordIndex < _dirtyWords.Length)
                {
                    var word = _dirtyWords[wordIndex];
                    while (word != 0 && written < _destination.Length)
                    {
                        var bit = BitOperations.TrailingZeroCount(word);
                        _destination[written++] = (wordIndex * 64) + bit;
                        word &= word - 1;
                    }
                }

                summary &= summary - 1;
            }
        }

        return written;
    }

    /// <summary>Additional summary storage, excluding array headers: 128 bytes for 65,536 slots.</summary>
    public const int SummaryStorageBytes = SummaryWordCount * sizeof(ulong);
}

/// <summary>
/// Measures the raw bitmap-transition cost of maintaining the summary when a dirty word
/// changes between empty and non-empty. This is a primitive microbenchmark, not full DataShelf
/// mutation cost; the production path also maintains counts and validates handles.
/// </summary>
[MemoryDiagnoser]
public class DirtyWordSummaryMutationBenchmarks
{
    private const int BatchSize = 4096;
    [Params(0, 1, 31)]
    public int OtherDirtyBitsInWord { get; set; }

    private ulong[] _dirtyWords = null!;
    private ulong[] _summaryWords = null!;

    [GlobalSetup]
    public void Setup()
    {
        _dirtyWords = new ulong[1];
        _summaryWords = new ulong[1];

        for (var bit = 1; bit <= OtherDirtyBitsInWord; bit++)
            _dirtyWords[0] |= 1UL << bit;

        if (_dirtyWords[0] != 0)
            _summaryWords[0] = 1;
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = BatchSize, Description = "DWH-EXPERIMENT-DIRTY-WORD-SET-CLEAR")]
    public int SetAndClearWithoutSummary()
    {
        var checksum = 0;
        for (var i = 0; i < BatchSize; i++)
        {
            _dirtyWords[0] |= 1UL;
            checksum += (int)(_dirtyWords[0] & 1UL);
            _dirtyWords[0] &= ~1UL;
        }
        return checksum;
    }

    [Benchmark(OperationsPerInvoke = BatchSize, Description = "DWH-EXPERIMENT-DIRTY-WORD-SET-CLEAR-WITH-SUMMARY")]
    public int SetAndClearWithSummary()
    {
        var checksum = 0;
        for (var i = 0; i < BatchSize; i++)
        {
            var previous = _dirtyWords[0];
            _dirtyWords[0] = previous | 1UL;
            if (previous == 0)
                _summaryWords[0] |= 1UL;

            checksum += (int)(_dirtyWords[0] & 1UL);
            var current = _dirtyWords[0] & ~1UL;
            _dirtyWords[0] = current;
            if (current == 0)
                _summaryWords[0] &= ~1UL;
        }
        return checksum;
    }
}
