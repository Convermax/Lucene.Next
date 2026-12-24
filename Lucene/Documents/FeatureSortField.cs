using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// Sorts using the value of a specified feature name from a <see cref="FeatureField"/>.
/// </summary>
internal sealed class FeatureSortField : SortField
{
    private readonly string featureName;
    /// <summary>
    /// Creates a <see cref="Lucene.Documents.FeatureSortField"/> that can be used to sort hits by the value of a particular
    /// feature in a <see cref="FeatureField"/>.
    /// </summary>
    /// <param name="featureName">The name of the feature to use for the sort value</param>
    public FeatureSortField(string field, string featureName) : base(Objects.RequireNonNull(field), SortField.Type.CUSTOM, true)
    {
        this.featureName = Objects.RequireNonNull(featureName);
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return new FeatureComparator(numHits, GetField(), featureName);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + featureName.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (((object)this).GetType() != obj.GetType())
            return false;
        FeatureSortField other = (FeatureSortField)obj;
        return Objects.Equals(featureName, other.featureName);
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("<feature:");
        builder.Append('"');
        builder.Append(GetField());
        builder.Append('"');
        builder.Append(" featureName=");
        builder.Append(featureName);
        builder.Append('>');
        return builder.ToString();
    }

    /// <summary>
    /// Parses a feature field's values as float and sorts by descending value
    /// </summary>
    internal class FeatureComparator : SimpleFieldComparator<float>
    {
        private readonly string field;
        private readonly BytesRef featureName;
        private readonly float[] values;
        private float bottom;
        private float topValue;
        private PostingsEnum currentReaderPostingsValues;
        /// <summary>
        /// Creates a new comparator based on relevance for <c>numHits</c>.
        /// </summary>
        public FeatureComparator(int numHits, string field, string featureName)
        {
            this.values = new float[numHits];
            this.field = field;
            this.featureName = new BytesRef(featureName);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            Terms terms = Terms.GetTerms(context.Reader(), field);
            TermsEnum termsEnum = terms.GetEnumerator();
            if (termsEnum.SeekExact(featureName))
            {
                currentReaderPostingsValues = termsEnum.Postings(currentReaderPostingsValues, PostingsEnum.FREQS);
            }
            else
            {
                currentReaderPostingsValues = null;
            }
        }

        private float GetValueForDoc(int doc)
        {
            if (currentReaderPostingsValues != null && doc >= currentReaderPostingsValues.DocID() && (currentReaderPostingsValues.DocID() == doc || currentReaderPostingsValues.Advance(doc) == doc))
            {
                return FeatureField.DecodeFeatureValue(currentReaderPostingsValues.Freq());
            }
            else
            {
                return 0.0F;
            }
        }

        public override int Compare(int slot1, int slot2)
        {
            return FloatUtils.Compare(values[slot1], values[slot2]);
        }

        public override int CompareBottom(int doc)
        {
            return FloatUtils.Compare(bottom, GetValueForDoc(doc));
        }

        public override void Copy(int slot, int doc)
        {
            values[slot] = GetValueForDoc(doc);
        }

        public override void SetBottom(int bottom)
        {
            this.bottom = values[bottom];
        }

        public override void SetTopValue(float value)
        {
            topValue = value;
        }

        public override float Value(int slot)
        {
            return values[slot];
        }

        public override int CompareTop(int doc)
        {
            return FloatUtils.Compare(topValue, GetValueForDoc(doc));
        }
    }
}
