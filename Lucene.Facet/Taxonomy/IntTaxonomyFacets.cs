using Lucene.Internal.Hppc;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Base class for all taxonomy-based facets that aggregate to int.
/// </summary>
public abstract class IntTaxonomyFacets : TaxonomyFacets
{
    /// <summary>
    /// Aggregation function used for combining values.
    /// </summary>
    protected readonly AssociationAggregationFunction aggregationFunction;

    /// <summary>
    /// Dense ordinal values.
    /// </summary>
    internal int[] values;

    /// <summary>
    /// Sparse ordinal values.
    /// </summary>
    internal IntIntHashMap sparseValues;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal IntTaxonomyFacets(string indexFieldName, TaxonomyReader taxoReader, FacetsConfig config, AssociationAggregationFunction aggregationFunction, FacetsCollector fc) : base(indexFieldName, taxoReader, config, fc)
    {
        this.aggregationFunction = aggregationFunction;
        valueComparator = Comparer<Number>.Create((a, b) => a.IntValue.CompareTo(b.IntValue));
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
            sparseValues = new IntIntHashMap();
        }
        else
        {
            values = new int[taxoReader.Size];
        }
    }

    /// <summary>
    /// Set the value associated with this ordinal to <c>newValue</c>.
    /// </summary>
    internal virtual void SetValue(int ordinal, int newValue)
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
    internal virtual int GetValue(int ordinal)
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
        return aggregationFunction.Aggregate((int)existingVal, (int)newVal);
    }

    protected override void UpdateValueFromRollup(int ordinal, int childOrdinal)
    {
        base.UpdateValueFromRollup(ordinal, childOrdinal);
        int currentValue = GetValue(ordinal);
        int newValue = aggregationFunction.Aggregate(currentValue, Rollup(childOrdinal));
        SetValue(ordinal, newValue);
    }

    private int Rollup(int ord)
    {
        ParallelTaxonomyArrays.IntArray children = Children;
        ParallelTaxonomyArrays.IntArray siblings = Siblings;
        int aggregatedValue = 0;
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
        ((TopOrdAndIntQueue.OrdAndInt)incomingOrdAndValue).Value = GetValue(ord);
    }

    protected internal class IntAggregatedValue(IntTaxonomyFacets pclass, int value) : AggregatedValue
    {
        private int value = value;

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
        return new IntAggregatedValue(this, 0);
    }
}
