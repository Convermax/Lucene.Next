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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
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
    /// <exception cref = "IllegalArgumentException">if {@code maxDoc} is negative or zero.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code docCount} is negative or zero.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code docCount} is more than {@code maxDoc}.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code sumDocFreq} is less than {@code docCount}.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code sumTotalTermFreq} is less than {@code sumDocFreq}.</exception>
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