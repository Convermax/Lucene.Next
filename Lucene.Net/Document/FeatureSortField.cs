using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Document;
internal sealed class FeatureSortField : SortField
{
    private readonly string featureName;
    /// <summary>
    /// Creates a {@link FeatureSortField} that can be used to sort hits by the value of a particular
    /// feature in a {@link FeatureField}.
    /// </summary>
    /// <param name = "featureName">The name of the feature to use for the sort value</param>
    public FeatureSortField(string field, string featureName) : base(Objects.RequireNonNull(field), SortField.Type.CUSTOM, true)
    {
        this.featureName = Objects.RequireNonNull(featureName);
    }

    public override FieldComparator<object> GetComparator(int numHits, Pruning pruning)
    {
        return new FeatureComparator(numHits, GetField(), featureName);
    }

    public override void SetMissingValue(object missingValue)
    {
        throw new ArgumentException("Missing value not supported for FeatureSortField");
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
        if (GetType() != obj.GetType())
            return false;
        FeatureSortField other = (FeatureSortField)(obj);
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
        /// Creates a new comparator based on relevance for {@code numHits}.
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
            Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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
            return Float.Compare(values[slot1], values[slot2]);
        }

        public override int CompareBottom(int doc)
        {
            return Float.Compare(bottom, GetValueForDoc(doc));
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
            return Float.ValueOf(values[slot]);
        }

        public override int CompareTop(int doc)
        {
            return Float.Compare(topValue, GetValueForDoc(doc));
        }
    }
}