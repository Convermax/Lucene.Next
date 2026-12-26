using Lucene.Internal.Hppc;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Base class for all taxonomy-based facets that aggregate to float.
/// </summary>
public abstract class FloatTaxonomyFacets : TaxonomyFacets
{
    /// <summary>
    /// Aggregation function used for combining values.
    /// </summary>
    protected readonly AssociationAggregationFunction aggregationFunction;

    /// <summary>
    /// Dense ordinal values.
    /// </summary>
    internal float[] values;

    /// <summary>
    /// Sparse ordinal values.
    /// </summary>
    internal IntFloatHashMap sparseValues;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal FloatTaxonomyFacets(string indexFieldName, TaxonomyReader taxoReader, AssociationAggregationFunction aggregationFunction, FacetsConfig config, FacetsCollector fc) : base(indexFieldName, taxoReader, config, fc)
    {
        this.aggregationFunction = aggregationFunction;
        valueComparator = Comparer<Number>.Create((o1, o2) => FloatUtils.Compare(o1.FloatValue, o2.FloatValue));
    }

    protected override void InitializeValueCounters()
    {
        if (initialized)
        {
            return;
        }

        base.InitializeValueCounters();

        if (Asserts.Enabled && !(sparseValues == null && values == null))
            throw new InvalidOperationException("sparseValues==null&&values==null");
        if (sparseCounts != null)
        {
            sparseValues = new IntFloatHashMap();
        }
        else
        {
            values = new float[taxoReader.Size];
        }
    }

    /// <summary>
    /// Set the value associated with this ordinal to <c>newValue</c>.
    /// </summary>
    internal virtual void SetValue(int ordinal, float newValue)
    {
        if (sparseValues != null)
        {
            sparseValues.Put(ordinal, newValue);
        }
        else
        {
            values[ordinal] = newValue;
        }
    }

    /// <summary>
    /// Get the value associated with this ordinal.
    /// </summary>
    internal virtual float GetValue(int ordinal)
    {
        if (sparseValues != null)
        {
            return sparseValues.Get(ordinal);
        }
        else
        {
            return values[ordinal];
        }
    }

    protected override Number GetAggregationValue(int ordinal)
    {
        return GetValue(ordinal);
    }

    protected override Number Aggregate(Number existingVal, Number newVal)
    {
        return aggregationFunction.Aggregate(existingVal.FloatValue, newVal.FloatValue);
    }

    protected override void UpdateValueFromRollup(int ordinal, int childOrdinal)
    {
        base.UpdateValueFromRollup(ordinal, childOrdinal);
        float currentValue = GetValue(ordinal);
        float newValue = aggregationFunction.Aggregate(currentValue, Rollup(childOrdinal));
        SetValue(ordinal, newValue);
    }

    protected override TopOrdAndNumberQueue MakeTopOrdAndNumberQueue(int topN)
    {
        return new TopOrdAndFloatQueue(Math.Min(taxoReader.Size, topN));
    }

    protected override Number MissingAggregationValue()
    {
        return -1F;
    }

    private float Rollup(int ord)
    {
        ParallelTaxonomyArrays.IntArray children = Children;
        ParallelTaxonomyArrays.IntArray siblings = Siblings;
        float aggregatedValue = 0F;
        while (ord != TaxonomyReader.InvalidOrdinal)
        {
            UpdateValueFromRollup(ord, children.Get(ord));
            aggregatedValue = aggregationFunction.Aggregate(aggregatedValue, GetValue(ord));
            ord = siblings.Get(ord);
        }

        return aggregatedValue;
    }

    protected override void SetIncomingValue(TopOrdAndNumberQueue.OrdAndValue incomingOrdAndValue, int ord)
    {
        ((TopOrdAndFloatQueue.OrdAndFloat)incomingOrdAndValue).Value = GetValue(ord);
    }

    protected internal class FloatAggregatedValue(FloatTaxonomyFacets pclass, float value) : AggregatedValue
    {
        private float value = value;

        public override void Aggregate(int ord)
        {
            value = pclass.aggregationFunction.Aggregate(value, pclass.GetValue(ord));
        }

        public override Number Get()
        {
            return value;
        }
    }

    protected override AggregatedValue NewAggregatedValue()
    {
        return new FloatAggregatedValue(this, 0F);
    }
}
