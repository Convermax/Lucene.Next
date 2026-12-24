namespace Lucene.Search.Similarities;

/// <summary>
/// Stores all statistics commonly used ranking methods.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    internal double avgFieldLength;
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
    internal readonly double boost;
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
    /// <seealso cref="Lucene.Index.Terms.GetSumTotalTermFreq()"/>
    public virtual long GetNumberOfFieldTokens()
    {
        return numberOfFieldTokens;
    }

    /// <summary>
    /// Sets the total number of tokens in the field.
    /// </summary>
    /// <seealso cref="Lucene.Index.Terms.GetSumTotalTermFreq()"/>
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
