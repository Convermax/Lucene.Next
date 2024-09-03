using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TermStatistics
{
    private readonly BytesRef term;
    private readonly long docFreq;
    private readonly long totalTermFreq;
    /// <summary>
    /// Creates statistics instance for a term.
    /// </summary>
    /// <param name = "term">Term bytes</param>
    /// <param name = "docFreq">number of documents containing the term in the collection.</param>
    /// <param name = "totalTermFreq">number of occurrences of the term in the collection.</param>
    /// <exception cref = "NullPointerException">if {@code term} is {@code null}.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code docFreq} is negative or zero.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code totalTermFreq} is less than {@code docFreq}.</exception>
    public TermStatistics(BytesRef term, long docFreq, long totalTermFreq)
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

    /// <summary>
    /// The term text.
    /// 
    /// <p>This value is never {@code null}.
    /// </summary>
    /// <returns>term's text, not {@code null}</returns>
    public BytesRef Term()
    {
        return term;
    }

    /// <summary>
    /// The number of documents this term occurs in.
    /// 
    /// <p>This is the document-frequency for the term: the count of documents where the term appears
    /// at least one time.
    /// 
    /// <p>This value is always a positive number, and never exceeds {@link #totalTermFreq}. It also
    /// cannot exceed {@link CollectionStatistics#sumDocFreq()}.
    /// </summary>
    /// <returns>document frequency, in the range [1 .. {@link #totalTermFreq()}]</returns>
    /// <remarks>@seeTermsEnum#docFreq()</remarks>
    public long DocFreq()
    {
        return docFreq;
    }

    /// <summary>
    /// The total number of occurrences of this term.
    /// 
    /// <p>This is the token count for the term: the number of times it appears in the field across all
    /// documents.
    /// 
    /// <p>This value is always a positive number, always at least {@link #docFreq()}, and never
    /// exceeds {@link CollectionStatistics#sumTotalTermFreq()}.
    /// </summary>
    /// <returns>number of occurrences, in the range [{@link #docFreq()} .. {@link
    ///     CollectionStatistics#sumTotalTermFreq()}]</returns>
    /// <remarks>@seeTermsEnum#totalTermFreq()</remarks>
    public long TotalTermFreq()
    {
        return totalTermFreq;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("term=");
        sb.Append('"');
        sb.Append(Term.ToString(Term()));
        sb.Append('"');
        sb.Append(",docFreq=");
        sb.Append(DocFreq());
        sb.Append(",totalTermFreq=");
        sb.Append(TotalTermFreq());
        return sb.ToString();
    }
}