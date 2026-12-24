using Lucene.Util;

namespace Lucene.Analysis.CharFilters;

/// <summary>
/// Base utility class for implementing a <see cref="Lucene.Analysis.CharFilter"/>. You subclass this, and then record
/// mappings by calling <c>AddOffCorrectMap</c>, and then invoke the correct method to correct an
/// offset.
/// </summary>
public abstract class BaseCharFilter : CharFilter
{
    private int[] offsets;
    private int[] diffs;
    private int size = 0;
    public BaseCharFilter(TextReader @in) : base(@in)
    {
    }

    /// <summary>
    /// Retrieve the corrected offset.
    /// </summary>
    protected override int Correct(int currentOff)
    {
        if (offsets == null)
        {
            return currentOff;
        }

        int index = Arrays.BinarySearch(offsets, 0, size, currentOff);
        if (index < -1)
        {
            index = -2 - index;
        }

        int diff = index < 0 ? 0 : diffs[index];
        return currentOff + diff;
    }

    protected virtual int GetLastCumulativeDiff()
    {
        return offsets == null ? 0 : diffs[size - 1];
    }

    /// <summary>
    /// <para>
    /// Adds an offset correction mapping at the given output stream offset.
    /// </para>
    /// <para>
    /// Assumption: the offset given with each successive call to this method will not be smaller
    /// than the offset given at the previous invocation.
    /// </para>
    /// </summary>
    /// <param name="off">The output stream offset at which to apply the correction</param>
    /// <param name="cumulativeDiff">The input offset is given by adding this to the output offset</param>
    protected virtual void AddOffCorrectMap(int off, int cumulativeDiff)
    {
        if (offsets == null)
        {
            offsets = new int[64];
            diffs = new int[64];
        }
        else if (size == offsets.Length)
        {
            offsets = ArrayUtil.Grow(offsets);
            diffs = ArrayUtil.Grow(diffs);
        }

        if (Asserts.Enabled && !(size == 0 || off >= offsets[size - 1]))
            throw new InvalidOperationException("Offset #" + size + "(" + off + ") is less than the last recorded offset " + offsets[size - 1] + "\n" + Arrays.ToString(offsets) + "\n" + Arrays.ToString(diffs));
        if (size == 0 || off != offsets[size - 1])
        {
            offsets[size] = off;
            diffs[size++] = cumulativeDiff;
        }
        else
        {
            // Overwrite the diff at the last recorded offset
            diffs[size - 1] = cumulativeDiff;
        }
    }
}
