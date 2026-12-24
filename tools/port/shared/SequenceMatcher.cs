using System.Text;

/// <summary>A stretch that two sequences have in common: where it starts in each, and how long it is.</summary>
readonly record struct MatchingBlock(int A, int B, int Size);

enum Edit { Equal, Replace, Delete, Insert }

/// <summary>How a stretch of the first sequence becomes one of the second; the ends are excluded.</summary>
readonly record struct Opcode(Edit Tag, int A1, int A2, int B1, int B2);

static class SequenceMatcher
{
    /// <summary>Compares two texts by code points, as Python does.</summary>
    public static SequenceMatcher<Rune> Of(string a, string b) => new([.. a.EnumerateRunes()], [.. b.EnumerateRunes()]);
}

/// <summary>
/// Python's difflib.SequenceMatcher(None, a, b, autojunk=False): the same blocks and the same numbers, so that what is built on them
/// comes out the same.
/// </summary>
sealed class SequenceMatcher<T>(IReadOnlyList<T> a, IReadOnlyList<T> b) where T : notnull
{
    private Dictionary<T, List<int>>? places;
    private List<MatchingBlock>? blocks;

    /// <summary>Where each element stands in the second sequence, in ascending order.</summary>
    private Dictionary<T, List<int>> Places
    {
        get
        {
            if (places is not null) return places;
            places = [];
            for (int i = 0; i < b.Count; i++)
            {
                if (!places.TryGetValue(b[i], out List<int>? found)) places[b[i]] = found = [];
                found.Add(i);
            }

            return places;
        }
    }

    private MatchingBlock LongestMatch(int aLow, int aHigh, int bLow, int bHigh)
    {
        int bestA = aLow, bestB = bLow, bestSize = 0;
        Dictionary<int, int> lengths = [], next = [];
        for (int i = aLow; i < aHigh; i++)
        {
            next.Clear();
            if (Places.TryGetValue(a[i], out List<int>? found))
            {
                foreach (int j in found)
                {
                    if (j < bLow) continue;
                    if (j >= bHigh) break;
                    int size = next[j] = lengths.GetValueOrDefault(j - 1) + 1;
                    if (size > bestSize) (bestA, bestB, bestSize) = (i - size + 1, j - size + 1, size);
                }
            }

            (lengths, next) = (next, lengths);
        }

        EqualityComparer<T> equal = EqualityComparer<T>.Default;
        while (bestA > aLow && bestB > bLow && equal.Equals(a[bestA - 1], b[bestB - 1])) (bestA, bestB, bestSize) = (bestA - 1, bestB - 1, bestSize + 1);
        while (bestA + bestSize < aHigh && bestB + bestSize < bHigh && equal.Equals(a[bestA + bestSize], b[bestB + bestSize])) bestSize++;
        return new(bestA, bestB, bestSize);
    }

    /// <summary>The stretches in common, in order, adjacent ones joined; the last is an empty one at the two ends.</summary>
    public IReadOnlyList<MatchingBlock> MatchingBlocks()
    {
        if (blocks is not null) return blocks;
        Stack<(int ALow, int AHigh, int BLow, int BHigh)> queue = new([(0, a.Count, 0, b.Count)]);
        List<MatchingBlock> found = [];
        while (queue.TryPop(out var range))
        {
            MatchingBlock block = LongestMatch(range.ALow, range.AHigh, range.BLow, range.BHigh);
            var (i, j, size) = block;
            if (size == 0) continue;
            found.Add(block);
            if (range.ALow < i && range.BLow < j) queue.Push((range.ALow, i, range.BLow, j));
            if (i + size < range.AHigh && j + size < range.BHigh) queue.Push((i + size, range.AHigh, j + size, range.BHigh));
        }

        blocks = [];
        MatchingBlock joined = default;
        foreach (MatchingBlock block in found.OrderBy(block => block.A).ThenBy(block => block.B))
        {
            if (joined.A + joined.Size == block.A && joined.B + joined.Size == block.B) joined = joined with { Size = joined.Size + block.Size };
            else
            {
                if (joined.Size > 0) blocks.Add(joined);
                joined = block;
            }
        }

        if (joined.Size > 0) blocks.Add(joined);
        blocks.Add(new(a.Count, b.Count, 0));
        return blocks;
    }

    /// <summary>The edits that turn the first sequence into the second.</summary>
    public List<Opcode> Opcodes()
    {
        List<Opcode> found = [];
        int i = 0, j = 0;
        foreach (var (matchA, matchB, size) in MatchingBlocks())
        {
            if (i < matchA && j < matchB) found.Add(new(Edit.Replace, i, matchA, j, matchB));
            else if (i < matchA) found.Add(new(Edit.Delete, i, matchA, j, matchB));
            else if (j < matchB) found.Add(new(Edit.Insert, i, matchA, j, matchB));
            (i, j) = (matchA + size, matchB + size);
            if (size > 0) found.Add(new(Edit.Equal, matchA, i, matchB, j));
        }

        return found;
    }

    /// <summary>How much the two resemble each other, from 0 to 1.</summary>
    public double Ratio() => Share(MatchingBlocks().Sum(block => block.Size));

    /// <summary>An upper bound of <see cref="Ratio"/> that counts the elements without looking at their order.</summary>
    public double QuickRatio()
    {
        Dictionary<T, int> left = [];
        foreach (T element in b) left[element] = left.GetValueOrDefault(element) + 1;
        int matches = 0;
        foreach (T element in a)
        {
            int count = left.GetValueOrDefault(element);
            left[element] = count - 1;
            if (count > 0) matches++;
        }

        return Share(matches);
    }

    private double Share(int matches) => a.Count + b.Count == 0 ? 1.0 : 2.0 * matches / (a.Count + b.Count);
}
