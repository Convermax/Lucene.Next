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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Similarities;
public class BasicStats
{
    internal readonly string field;
    /// <summary>
    /// The number of documents.
    /// </summary>
    protected long numberOfDocuments;
    /// <summary>
    /// The total number of tokens in the field.
    /// </summary>
    protected long numberOfFieldTokens;
    /// <summary>
    /// The average field length.
    /// </summary>
    protected double avgFieldLength;
    /// <summary>
    /// The document frequency.
    /// </summary>
    protected long docFreq;
    /// <summary>
    /// The total number of occurrences of this term across all documents.
    /// </summary>
    protected long totalTermFreq;
    // -------------------------- Boost-related stuff --------------------------
    /// <summary>
    /// A query boost. Should be applied as a multiplicative factor to the score.
    /// </summary>
    protected readonly double boost;
    /// <summary>
    /// Constructor.
    /// </summary>
    public BasicStats(string field, double boost)
    {
        this.field = field;
        this.boost = boost;
    }

    // ------------------------- Getter/setter methods -------------------------
    /// <summary>
    /// Returns the number of documents.
    /// </summary>
    public virtual long GetNumberOfDocuments()
    {
        return numberOfDocuments;
    }

    /// <summary>
    /// Sets the number of documents.
    /// </summary>
    public virtual void SetNumberOfDocuments(long numberOfDocuments)
    {
        this.numberOfDocuments = numberOfDocuments;
    }

    /// <summary>
    /// Returns the total number of tokens in the field.
    /// </summary>
    /// <remarks>@seeTerms#getSumTotalTermFreq()</remarks>
    public virtual long GetNumberOfFieldTokens()
    {
        return numberOfFieldTokens;
    }

    /// <summary>
    /// Sets the total number of tokens in the field.
    /// </summary>
    /// <remarks>@seeTerms#getSumTotalTermFreq()</remarks>
    public virtual void SetNumberOfFieldTokens(long numberOfFieldTokens)
    {
        this.numberOfFieldTokens = numberOfFieldTokens;
    }

    /// <summary>
    /// Returns the average field length.
    /// </summary>
    public virtual double GetAvgFieldLength()
    {
        return avgFieldLength;
    }

    /// <summary>
    /// Sets the average field length.
    /// </summary>
    public virtual void SetAvgFieldLength(double avgFieldLength)
    {
        this.avgFieldLength = avgFieldLength;
    }

    /// <summary>
    /// Returns the document frequency.
    /// </summary>
    public virtual long GetDocFreq()
    {
        return docFreq;
    }

    /// <summary>
    /// Sets the document frequency.
    /// </summary>
    public virtual void SetDocFreq(long docFreq)
    {
        this.docFreq = docFreq;
    }

    /// <summary>
    /// Returns the total number of occurrences of this term across all documents.
    /// </summary>
    public virtual long GetTotalTermFreq()
    {
        return totalTermFreq;
    }

    /// <summary>
    /// Sets the total number of occurrences of this term across all documents.
    /// </summary>
    public virtual void SetTotalTermFreq(long totalTermFreq)
    {
        this.totalTermFreq = totalTermFreq;
    }

    /// <summary>
    /// Returns the total boost.
    /// </summary>
    public virtual double GetBoost()
    {
        return boost;
    }
}