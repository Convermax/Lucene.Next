using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A query that has an array of terms from a specific field. This query will match documents have
/// one or more terms in the specified field that match with the terms specified in the array.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class TermsQuery : MultiTermQuery, IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermsQuery));

    private readonly BytesRefHash terms;
    private readonly int[] ords;

    // These fields are used for equals() and hashcode() only
    private readonly string fromField;
    private readonly Query fromQuery;
    // id of the context rather than the context itself in order not to hold references to index
    // readers
    private readonly object indexReaderContextId;

    private readonly long ramBytesUsed; // cache

    /// <param name="toField">The field that should contain terms that are specified in the next parameter.</param>
    /// <param name="terms">The terms that matching documents should have. The terms must be sorted by natural
    ///     order.</param>
    /// <param name="indexReaderContextId">Refers to the top level index reader used to create the set of
    ///     terms in the previous parameter.</param>
    internal TermsQuery(string toField, BytesRefHash terms, string fromField, Query fromQuery, object indexReaderContextId) : base(toField, ConstantScoreBlendedRewrite)
    {
        this.terms = terms;
        ords = terms.Sort();
        this.fromField = fromField;
        this.fromQuery = fromQuery;
        this.indexReaderContextId = indexReaderContextId;

        this.ramBytesUsed = BaseRamBytes + RamUsageEstimator.SizeOfObject(Field) + RamUsageEstimator.SizeOfObject(fromField) + RamUsageEstimator.SizeOfObject(fromQuery, RamUsageEstimator.QueryDefaultRamBytesUsed) + RamUsageEstimator.SizeOfObject(ords) + RamUsageEstimator.SizeOfObject(terms);
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    protected override TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
    {
        if (this.terms.Count == 0)
        {
            return TermsEnum.Empty;
        }

        return new SeekingTermSetTermsEnum(terms.GetIterator(), this.terms, ords);
    }

    public override long TermsCount => terms.Count;

    public override string ToString(string @string)
    {
        return "TermsQuery{" + "field=" + Field + "fromQuery=" + fromQuery.ToString(Field) + '}';
    }

    public override bool Equals(Query obj)
    {
        if (this == obj)
        {
            return true;
        }

        if (!base.Equals(obj))
        {
            return false;
        }

        if (GetType() != obj.GetType())
        {
            return false;
        }

        TermsQuery other = (TermsQuery)obj;
        return Objects.Equals(Field, other.Field) && Objects.Equals(fromField, other.fromField) && Objects.Equals(fromQuery, other.fromQuery) && Objects.Equals(indexReaderContextId, other.indexReaderContextId);
    }

    public override int GetHashCode()
    {
        return ClassHash + Objects.Hash(Field, fromField, fromQuery, indexReaderContextId);
    }

    public long RamBytesUsed => ramBytesUsed;
}
