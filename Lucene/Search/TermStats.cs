using J2N;
using Lucene.Util;

namespace Lucene.Search;

public record TermStats
{
    public BytesRef term;
    public long docFreq;
    public long totalTermFreq;

    /// <summary>
    /// Creates statistics instance for a term.
    /// </summary>
    /// <exception cref = "NullPointerException">if {@code term} is {@code null}.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code docFreq} is negative or zero.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code totalTermFreq} is less than {@code docFreq}.</exception>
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
