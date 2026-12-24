namespace Lucene.Search;

/// <summary>
/// <para>
/// Contains statistics for a field.
/// </para>
/// <para>
/// This class holds statistics across all documents for scoring purposes:
/// </para>
/// <list type="bullet">
/// <item><description><c>MaxDoc()</c>: number of documents.</description></item>
/// <item><description><c>DocCount()</c>: number of documents that contain this field.</description></item>
/// <item><description><c>SumDocFreq()</c>: number of postings-list entries.</description></item>
/// <item><description><c>SumTotalTermFreq()</c>: number of tokens.</description></item>
/// </list>
/// <para>
/// The following conditions are always true:
/// </para>
/// <list type="bullet">
/// <item><description>All statistics are positive integers: never zero or negative.</description></item>
/// <item><description><c>docCount</c> &lt;= <c>maxDoc</c></description></item>
/// <item><description><c>docCount</c> &lt;= <c>sumDocFreq</c> &lt;= <c>sumTotalTermFreq</c></description></item>
/// </list>
/// <para>
/// Values may include statistics on deleted documents that have not yet been merged away.
/// </para>
/// <para>
/// Be careful when performing calculations on these values because they are represented as 64-bit
/// integer values, you may need to cast to <c>double</c> for your use.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record FieldStats
{
    public string field;
    public long maxDoc;
    public long docCount;
    public long sumTotalTermFreq;
    public long sumDocFreq;

    /// <summary>
    /// Creates statistics instance for a field.
    /// </summary>
    /// <param name="field">Field's name. Never <c>null</c>.</param>
    /// <param name="maxDoc">The total number of documents in the range [1 .. <c>long.MaxValue</c>], regardless of whether they all contain values for this field. Always positive. See <c>IndexReader.MaxDoc()</c>.</param>
    /// <param name="docCount">The total number of documents that have at least one term for this field, in the range [1 .. <c>maxDoc</c>]. Always positive and never exceeds <c>maxDoc</c>. See <c>Terms.GetDocCount()</c>.</param>
    /// <param name="sumTotalTermFreq">The total number of tokens for this field, in the range [<c>sumDocFreq</c> .. <c>long.MaxValue</c>]. Always positive and at least <c>sumDocFreq</c>. See <c>Terms.GetSumTotalTermFreq()</c>.</param>
    /// <param name="sumDocFreq">The total number of posting list entries for this field, in the range [<c>docCount</c> .. <c>sumTotalTermFreq</c>]. Always positive, at least <c>docCount</c>, and never exceeds <c>sumTotalTermFreq</c>. See <c>Terms.GetSumDocFreq()</c>.</param>
    /// <exception cref="ArgumentException">if <c>maxDoc</c> is negative or zero.</exception>
    /// <exception cref="ArgumentException">if <c>docCount</c> is negative or zero.</exception>
    /// <exception cref="ArgumentException">if <c>docCount</c> is more than <c>maxDoc</c>.</exception>
    /// <exception cref="ArgumentException">if <c>sumDocFreq</c> is less than <c>docCount</c>.</exception>
    /// <exception cref="ArgumentException">if <c>sumTotalTermFreq</c> is less than <c>sumDocFreq</c>.</exception>
    public FieldStats(string field, long maxDoc, long docCount, long sumTotalTermFreq, long sumDocFreq)
    {
        Objects.RequireNonNull(field);
        if (maxDoc <= 0)
        {
            throw new ArgumentException("maxDoc must be positive, maxDoc: " + maxDoc);
        }

        if (docCount <= 0)
        {
            throw new ArgumentException("docCount must be positive, docCount: " + docCount);
        }

        if (docCount > maxDoc)
        {
            throw new ArgumentException("docCount must not exceed maxDoc, docCount: " + docCount + ", maxDoc: " + maxDoc);
        }

        if (sumDocFreq <= 0)
        {
            throw new ArgumentException("sumDocFreq must be positive, sumDocFreq: " + sumDocFreq);
        }

        if (sumDocFreq < docCount)
        {
            throw new ArgumentException("sumDocFreq must be at least docCount, sumDocFreq: " + sumDocFreq + ", docCount: " + docCount);
        }

        if (sumTotalTermFreq <= 0)
        {
            throw new ArgumentException("sumTotalTermFreq must be positive, sumTotalTermFreq: " + sumTotalTermFreq);
        }

        if (sumTotalTermFreq < sumDocFreq)
        {
            throw new ArgumentException("sumTotalTermFreq must be at least sumDocFreq, sumTotalTermFreq: " + sumTotalTermFreq + ", sumDocFreq: " + sumDocFreq);
        }

        this.field = field;
        this.maxDoc = maxDoc;
        this.docCount = docCount;
        this.sumTotalTermFreq = sumTotalTermFreq;
        this.sumDocFreq = sumDocFreq;
    }
}
