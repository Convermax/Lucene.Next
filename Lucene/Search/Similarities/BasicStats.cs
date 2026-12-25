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
    /// Gets or sets the number of documents.
    /// </summary>
    public virtual long NumberOfDocuments
    {
        get => numberOfDocuments;
        set => this.numberOfDocuments = value;
    }

    /// <summary>
    /// Gets or sets the total number of tokens in the field.
    /// </summary>
    /// <seealso cref="Lucene.Index.Terms.SumTotalTermFreq"/>
    public virtual long NumberOfFieldTokens
    {
        get => numberOfFieldTokens;
        set => this.numberOfFieldTokens = value;
    }

    /// <summary>
    /// Gets or sets the average field length.
    /// </summary>
    public virtual double AvgFieldLength
    {
        get => avgFieldLength;
        set => this.avgFieldLength = value;
    }

    /// <summary>
    /// Gets or sets the document frequency.
    /// </summary>
    public virtual long DocFreq
    {
        get => docFreq;
        set => this.docFreq = value;
    }

    /// <summary>
    /// Gets or sets the total number of occurrences of this term across all documents.
    /// </summary>
    public virtual long TotalTermFreq
    {
        get => totalTermFreq;
        set => this.totalTermFreq = value;
    }

    /// <summary>
    /// Returns the total boost.
    /// </summary>
    public virtual double Boost => boost;
}
