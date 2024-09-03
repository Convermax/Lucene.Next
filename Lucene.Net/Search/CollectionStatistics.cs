using Org.Apache.Lucene.Index;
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
public class CollectionStatistics
{
    private readonly string field;
    private readonly long maxDoc;
    private readonly long docCount;
    private readonly long sumTotalTermFreq;
    private readonly long sumDocFreq;
    /// <summary>
    /// Creates statistics instance for a collection (field).
    /// </summary>
    /// <param name = "field">Field's name</param>
    /// <param name = "maxDoc">total number of documents.</param>
    /// <param name = "docCount">number of documents containing the field.</param>
    /// <param name = "sumTotalTermFreq">number of tokens in the field.</param>
    /// <param name = "sumDocFreq">number of postings list entries for the field.</param>
    /// <exception cref = "IllegalArgumentException">if {@code maxDoc} is negative or zero.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code docCount} is negative or zero.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code docCount} is more than {@code maxDoc}.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code sumDocFreq} is less than {@code docCount}.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code sumTotalTermFreq} is less than {@code sumDocFreq}.</exception>
    public CollectionStatistics(string field, long maxDoc, long docCount, long sumTotalTermFreq, long sumDocFreq)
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

    /// <summary>
    /// The field's name.
    /// 
    /// <p>This value is never {@code null}.
    /// </summary>
    /// <returns>field's name, not {@code null}</returns>
    public string Field()
    {
        return field;
    }

    /// <summary>
    /// The total number of documents, regardless of whether they all contain values for this field.
    /// 
    /// <p>This value is always a positive number.
    /// </summary>
    /// <returns>total number of documents, in the range [1 .. {@link Long#MAX_VALUE}]</returns>
    /// <remarks>@seeIndexReader#maxDoc()</remarks>
    public long MaxDoc()
    {
        return maxDoc;
    }

    /// <summary>
    /// The total number of documents that have at least one term for this field.
    /// 
    /// <p>This value is always a positive number, and never exceeds {@link #maxDoc()}.
    /// </summary>
    /// <returns>total number of documents containing this field, in the range [1 .. {@link #maxDoc()}]</returns>
    /// <remarks>@seeTerms#getDocCount()</remarks>
    public long DocCount()
    {
        return docCount;
    }

    /// <summary>
    /// The total number of tokens for this field. This is the "word count" for this field across all
    /// documents. It is the sum of {@link TermStatistics#totalTermFreq()} across all terms. It is also
    /// the sum of each document's field length across all documents.
    /// 
    /// <p>This value is always a positive number, and always at least {@link #sumDocFreq()}.
    /// </summary>
    /// <returns>total number of tokens in the field, in the range [{@link #sumDocFreq()} .. {@link
    ///     Long#MAX_VALUE}]</returns>
    /// <remarks>@seeTerms#getSumTotalTermFreq()</remarks>
    public long SumTotalTermFreq()
    {
        return sumTotalTermFreq;
    }

    /// <summary>
    /// The total number of posting list entries for this field. This is the sum of term-document
    /// pairs: the sum of {@link TermStatistics#docFreq()} across all terms. It is also the sum of each
    /// document's unique term count for this field across all documents.
    /// 
    /// <p>This value is always a positive number, always at least {@link #docCount()}, and never
    /// exceeds {@link #sumTotalTermFreq()}.
    /// </summary>
    /// <returns>number of posting list entries, in the range [{@link #docCount()} .. {@link
    ///     #sumTotalTermFreq()}]</returns>
    /// <remarks>@seeTerms#getSumDocFreq()</remarks>
    public long SumDocFreq()
    {
        return sumDocFreq;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("field=");
        sb.Append('"');
        sb.Append(Field());
        sb.Append('"');
        sb.Append(",maxDoc=");
        sb.Append(MaxDoc());
        sb.Append(",docCount=");
        sb.Append(DocCount());
        sb.Append(",sumTotalTermFreq=");
        sb.Append(SumTotalTermFreq());
        sb.Append(",sumDocFreq=");
        sb.Append(sumDocFreq);
        return sb.ToString();
    }
}