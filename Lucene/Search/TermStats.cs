using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Contains statistics for a specific term
/// </para>
/// <para>
/// This class holds statistics for this term across all documents for scoring purposes:
/// </para>
/// <list type="bullet">
/// <item><description><c>DocFreq</c>: number of documents this term occurs in.</description></item>
/// <item><description><c>TotalTermFreq</c>: number of tokens for this term.</description></item>
/// </list>
/// <para>
/// The following conditions are always true:
/// </para>
/// <list type="bullet">
/// <item><description>All statistics are positive integers: never zero or negative.</description></item>
/// <item><description><c>docFreq</c> &lt;= <c>totalTermFreq</c></description></item>
/// <item><description><c>docFreq</c> &lt;= <c>sumDocFreq</c> of the field</description></item>
/// <item><description><c>totalTermFreq</c> &lt;= <c>sumTotalTermFreq</c> of the field</description></item>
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
public record TermStats
{
    public BytesRef term;
    public long docFreq;
    public long totalTermFreq;

    /// <summary>
    /// Creates statistics instance for a term.
    /// </summary>
    /// <param name="term">Term bytes. Never <c>null</c>.</param>
    /// <param name="docFreq">Number of documents containing the term in the field, in the range [1 .. <c>totalTermFreq</c>]. Always positive and never exceeds <c>totalTermFreq</c> or <c>FieldStats.sumDocFreq</c>. See <c>TermsEnum.DocFreq()</c>.</param>
    /// <param name="totalTermFreq">Number of occurrences of the term in the field, in the range [<c>docFreq</c> .. <c>FieldStats.sumTotalTermFreq</c>]. Always positive, at least <c>docFreq</c>, and never exceeds <c>FieldStats.sumTotalTermFreq</c>. See <c>TermsEnum.TotalTermFreq()</c>.</param>
    /// <exception cref="NullReferenceException">if <c>term</c> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">if <c>docFreq</c> is negative or zero.</exception>
    /// <exception cref="ArgumentException">if <c>totalTermFreq</c> is less than <c>docFreq</c>.</exception>
    public TermStats(BytesRef term, long docFreq, long totalTermFreq)
    {
        Objects.RequireNonNull(term);
        if (docFreq <= 0)
        {
            throw new ArgumentException("docFreq must be positive, docFreq: " + docFreq);
        }

        if (totalTermFreq <= 0)
        {
            throw new ArgumentException("totalTermFreq must be positive, totalTermFreq: " + totalTermFreq);
        }

        if (totalTermFreq < docFreq)
        {
            throw new ArgumentException("totalTermFreq must be at least docFreq, totalTermFreq: " + totalTermFreq + ", docFreq: " + docFreq);
        }

        this.term = term;
        this.docFreq = docFreq;
        this.totalTermFreq = totalTermFreq;
    }
}
