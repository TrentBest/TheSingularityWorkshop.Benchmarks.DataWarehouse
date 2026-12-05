using System.Numerics;
using BenchmarkDotNet.Attributes;

namespace TheSingularityWorkshop.Benchmarks.DataWarehouse.Benchmarks;

/// <summary>
/// Experimental benchmark-only prototype: compare scanning every dirty bitmap word with
/// a second-level bitmap that identifies which dirty words are non-empty.
/// This does not change the production DataWarehouse implementation.
/// </summary>
[MemoryDiagnoser]
public class DirtyWordSummaryEnumerationBenchmarks
{
    private const int SlotCount = 65_536;
    private const int DirtyWordCount = SlotCount / 64;
    private const int SummaryWordCount = (DirtyWordCount + 63) / 64;

    [Params(0, 1, 10, 50, 90, 100)]
    public int DirtyPercent { get; set; }

    private ulong[] _dirtyWords = null!;
    private ulong[] _summaryWords = null!;
    private int[] _destination = null!;

    [GlobalSetup]
    public void Setup()
    {
        _dirtyWords = new ulong[DirtyWordCount];
        _summaryWords = new ulong[SummaryWordCount];
        _destination = new int[SlotCount];

        var dirtyCount = SlotCount * DirtyPercent / 100;
        for (var i = 0; i < dirtyCount; i++)
        {
            // Spread dirty slots across the full capacity so sparse cases exercise many
            // distinct bitmap words instead of benefiting from a single contiguous cluster.
            var slot = (int)((long)i * SlotCount / dirtyCount);
            var wordIndex = slot >> 6;
            _dirtyWords[wordIndex] |= 1UL << (slot & 63);
            _summaryWords[wordIndex >> 6] |= 1UL << (wordIndex & 63);
        }
    }

    [Benchmark(Baseline = true, Description = "DWH-EXPERIMENT-SCAN-ALL-DIRTY-WORDS")]
    public int ScanAllDirtyWords()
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

    [Benchmark(Description = "DWH-EXPERIMENT-SCAN-NONEMPTY-WORD-SUMMARY")]
    public int ScanNonEmptyDirtyWords()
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
/// Measures the mutation overhead of maintaining the summary when a dirty bitmap word
/// changes between empty and non-empty. OtherDirtyBitsInWord controls whether the summary
/// must actually transition or whether the word is already represented as non-empty.
/// </summary>
[MemoryDiagnoser]
public class DirtyWordSummaryMutationBenchmarks
{
    [Params(0, 1, 31)]
    public int OtherDirtyBitsInWord { get; set; }

    private ulong[] _baselineWords = null!;
    private ulong[] _summaryWords = null!;

    [GlobalSetup]
    public void Setup()
    {
        _baselineWords = new ulong[1];
        _summaryWords = new ulong[1];

        for (var bit = 1; bit <= OtherDirtyBitsInWord; bit++)
        {
            var mask = 1UL << bit;
            _baselineWords[0] |= mask;
            _summaryWords[0] |= mask;
        }

        if (_summaryWords[0] != 0)
            _summaryWords[0] = 1;
    }

    [Benchmark(Baseline = true, Description = "DWH-EXPERIMENT-DIRTY-WORD-SET-CLEAR")]
    public ulong SetAndClearWithoutSummary()
    {
        _baselineWords[0] |= 1UL;
        _baselineWords[0] &= ~1UL;
        return _baselineWords[0];
    }

    [Benchmark(Description = "DWH-EXPERIMENT-DIRTY-WORD-SET-CLEAR-WITH-SUMMARY")]
    public ulong SetAndClearWithSummary()
    {
        var previous = _summaryWords[0];
        _summaryWords[0] = previous | 1UL;
        if (previous == 0)
            _summaryWords[0] |= 1UL << 63;

        var current = _summaryWords[0] & ~1UL;
        _summaryWords[0] = current;
        if ((current & ~(1UL << 63)) == 0)
            _summaryWords[0] &= ~(1UL << 63);

        return _summaryWords[0];
    }
}
