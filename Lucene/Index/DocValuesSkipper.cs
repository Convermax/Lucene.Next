using Lucene.Search;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Skipper for <see cref="DocValues"/>.
/// </para>
/// <para>
/// A skipper has a position that can only be advanced via <c>Advance(int)</c>. The next advance
/// position must be greater than <c>MaxDocID(int)</c> at level 0. A skipper's position, along with
/// a <c>level</c>, determines the interval at which the skipper is currently situated.
/// </para>
/// </summary>
public abstract class DocValuesSkipper
{
    /// <summary>
    /// <para>
    /// Advance this skipper so that all levels contain the next document on or after <c>target</c>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The behavior is undefined if <c>target</c> is less than or equal to <c>maxDocID(0)</c>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: <c>minDocID(0)</c> may return a doc ID that is greater than <c>target</c> if
    /// the target document doesn't have a value.
    /// </para>
    /// </summary>
    public abstract void Advance(int target);
    /// <summary>
    /// Return the number of levels. This number may change when moving to a different interval.
    /// </summary>
    public abstract int NumLevels { get; }
    /// <summary>
    /// Return the minimum doc ID of the interval on the given level, inclusive. This returns <c>-1</c> if <see cref="Advance(int)"/> has not been called yet and <c>DocIdSetIterator.NoMoreDocs</c>
    /// if the iterator is exhausted. This method is non-increasing when <c>level</c> increases. Said
    /// otherwise <c>minDocID(level+1) &lt;= minDocId(level)</c>.
    /// </summary>
    public abstract int GetMinDocID(int level);
    /// <summary>
    /// Return the maximum doc ID of the interval on the given level, inclusive. This returns <c>-1</c> if <see cref="Advance(int)"/> has not been called yet and <c>DocIdSetIterator.NoMoreDocs</c>
    /// if the iterator is exhausted. This method is non-decreasing when <c>level</c> decreases. Said
    /// otherwise <c>maxDocID(level+1) &gt;= maxDocId(level)</c>.
    /// </summary>
    public abstract int GetMaxDocID(int level);
    /// <summary>
    /// <para>
    /// Return the minimum value of the interval at the given level, inclusive.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: It is only guaranteed that values in this interval are greater than or equal
    /// the returned value. There is no guarantee that one document actually has this value.
    /// </para>
    /// </summary>
    public abstract long GetMinValue(int level);
    /// <summary>
    /// <para>
    /// Return the maximum value of the interval at the given level, inclusive.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: It is only guaranteed that values in this interval are less than or equal the
    /// returned value. There is no guarantee that one document actually has this value.
    /// </para>
    /// </summary>
    public abstract long GetMaxValue(int level);
    /// <summary>
    /// Return the number of documents that have a value in the interval associated with the given
    /// level.
    /// </summary>
    public abstract int GetDocCount(int level);
    /// <summary>
    /// <para>
    /// Return the global minimum value.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: It is only guaranteed that values are greater than or equal the returned value.
    /// There is no guarantee that one document actually has this value.
    /// </para>
    /// </summary>
    public abstract long MinValue { get; }
    /// <summary>
    /// <para>
    /// Return the global maximum value.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: It is only guaranteed that values are less than or equal the returned value.
    /// There is no guarantee that one document actually has this value.
    /// </para>
    /// </summary>
    public abstract long MaxValue { get; }
    /// <summary>
    /// Return the global number of documents with a value for the field.
    /// </summary>
    public abstract int DocCount { get; }
    /// <summary>
    /// <para>
    /// Return the global maximum number of values that any single document has for the field. Returns
    /// <c>-1</c> if the exact value is unavailable (e.g., the segment was written by an older codec
    /// that did not persist this metadata and it could not be inferred from other metadata).
    /// </para>
    /// <para>
    /// This returns <c>0</c> if <see cref="DocCount"/> is <c>0</c>. A field is known to be
    /// single-valued if this method returns <c>1</c>.
    /// </para>
    /// </summary>
    public virtual int MaxValueCount => DocCount == 0 ? 0 : -1;

    /// <summary>
    /// Advance this skipper so that all levels intersects the range given by <c>minValue</c> and
    /// <c>maxValue</c>. If there are no intersecting levels, the skipper is exhausted.
    /// </summary>
    public void Advance(long minValue, long maxValue)
    {
        if (GetMinDocID(0) == -1)
        {
            // #advance has not been called yet
            Advance(0);
        }

        // check if the current interval intersects the provided range
        while (GetMinDocID(0) != DocIdSetIterator.NoMoreDocs && (GetMinValue(0) > maxValue || GetMaxValue(0) < minValue))
        {
            int maxDocID = GetMaxDocID(0);
            int nextLevel = 1;
            // check if the next levels intersects to skip as many docs as possible
            while (nextLevel < NumLevels && (GetMinValue(nextLevel) > maxValue || GetMaxValue(nextLevel) < minValue))
            {
                maxDocID = GetMaxDocID(nextLevel);
                nextLevel++;
            }

            Advance(maxDocID + 1);
        }
    }

    /// <summary>
    /// Returns the minimum value for a field across all segments, or <c>long.MinValue</c> if not
    /// available
    /// </summary>
    /// <param name="reader">the index reader to be queried</param>
    /// <param name="field">the field to retrieve values for</param>
    public static long GetGlobalMinValue(IndexReader reader, string field)
    {
        long minValue = long.MaxValue;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            if (ctx.Reader.FieldInfos.GetFieldInfo(field) == null)
            {
                // no field values in this segment, so we can ignore it
                continue;
            }

            DocValuesSkipper skipper = ctx.Reader.GetDocValuesSkipper(field);
            if (skipper == null)
            {
                // minimum cannot be computed correctly since skipper is not enabled for some leaf
                return long.MinValue;
            }
            else
            {
                minValue = Math.Min(minValue, skipper.MinValue);
            }
        }

        return minValue;
    }

    /// <summary>
    /// Returns the maximum value for a field across all segments, or <c>long.MinValue</c> if not
    /// available
    /// </summary>
    /// <param name="reader">the index reader to be queried</param>
    /// <param name="field">the field to retrieve values for</param>
    public static long GetGlobalMaxValue(IndexReader reader, string field)
    {
        long maxValue = long.MinValue;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            if (ctx.Reader.FieldInfos.GetFieldInfo(field) == null)
            {
                // no field values in this segment, so we can ignore it
                continue;
            }

            DocValuesSkipper skipper = ctx.Reader.GetDocValuesSkipper(field);
            if (skipper == null)
            {
                // maximum cannot be computed correctly since skipper is not enabled for some leaf
                return long.MaxValue;
            }
            else
            {
                maxValue = Math.Max(maxValue, skipper.MaxValue);
            }
        }

        return maxValue;
    }

    /// <summary>
    /// Returns the total skipper document count for a field across all segments
    /// </summary>
    /// <param name = "reader">the index reader to be queried</param>
    /// <param name = "field">the field to retrieve values for</param>
    public static int GetGlobalDocCount(IndexReader reader, string field)
    {
        int docCount = 0;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            DocValuesSkipper skipper = ctx.Reader.GetDocValuesSkipper(field);
            if (skipper != null)
            {
                docCount += skipper.DocCount;
            }
        }

        return docCount;
    }
}
