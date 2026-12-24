using J2N;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Document;

internal class FeatureDoubleValuesSource : DoubleValuesSource
{
    private readonly BytesRef featureName;
    private readonly string field;
    /// <summary>
    /// Creates a {@link DoubleValuesSource} instance which can be used to read the values of a feature
    /// from the a {@link FeatureField} for documents.
    /// </summary>
    /// <param name = "field">field name. Must not be null.</param>
    /// <param name = "featureName">feature name. Must not be null.</param>
    /// <exception cref = "NullPointerException">if {@code field} or {@code featureName} is null.</exception>
    public FeatureDoubleValuesSource(string field, string featureName)
    {
        this.field = Objects.RequireNonNull(field);
        this.featureName = new BytesRef(Objects.RequireNonNull(featureName));
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }

    public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
    {
        Terms terms = Terms.GetTerms(ctx.Reader(), field);
        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        if (termsEnum.SeekExact(featureName))
        {
            PostingsEnum currentReaderPostingsValues = termsEnum.Postings(null, PostingsEnum.FREQS);
            return new FeatureDoubleValues(currentReaderPostingsValues);
        }
        else
        {
            return DoubleValues.EMPTY;
        }
    }

    public override bool NeedsScores()
    {
        return false;
    }

    public override DoubleValuesSource Rewrite(IndexSearcher reader)
    {
        return this;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field?.GetHashCode() ?? 0, featureName?.GetHashCode() ?? 0);
    }

    public override bool Equals(object obj)
    {
        if (obj == null)
        {
            return false;
        }

        if (obj.GetType() != GetType())
        {
            return false;
        }

        FeatureDoubleValuesSource other = (FeatureDoubleValuesSource)(obj);
        return Objects.Equals(field, other.field) && Objects.Equals(featureName, other.featureName);
    }

    public override string ToString()
    {
        return "FeatureDoubleValuesSource(" + field + ", " + featureName.Utf8ToString() + ")";
    }

    internal class FeatureDoubleValues : DoubleValues
    {
        private readonly PostingsEnum currentReaderPostingsValues;
        public FeatureDoubleValues(PostingsEnum currentReaderPostingsValues)
        {
            this.currentReaderPostingsValues = currentReaderPostingsValues;
        }

        public override double DoubleValue()
        {
            return FeatureField.DecodeFeatureValue(currentReaderPostingsValues.Freq());
        }

        public override bool AdvanceExact(int doc)
        {
            if (doc >= currentReaderPostingsValues.DocID() && (currentReaderPostingsValues.DocID() == doc || currentReaderPostingsValues.Advance(doc) == doc))
            {
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}
