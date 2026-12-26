namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Specify aggregation logic used in <see cref="TaxonomyFacetIntAssociations"/> and <see cref="TaxonomyFacetFloatAssociations"/>.
/// </summary>
public abstract class AssociationAggregationFunction
{
    // TODO: Would be nice to add support for MIN as well here, but there are a number of places
    // in our facet implementations where we attribute special meaning to 0 and assume that valid
    // values are always positive. I think we'd want to break that assumption for MIN to really
    // make sense.

    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected AssociationAggregationFunction()
    {
    }

    /// <summary>
    /// Implement aggregation logic for integers
    /// </summary>
    public abstract int Aggregate(int existingVal, int newVal);

    /// <summary>
    /// Implement aggregation logic for floats
    /// </summary>
    public abstract float Aggregate(float existingVal, float newVal);

    /// <summary>
    /// Aggregation that computes the maximum value
    /// </summary>
    public static readonly AssociationAggregationFunction Max = new AnonymousAssociationAggregationFunction();

    private sealed class AnonymousAssociationAggregationFunction() : AssociationAggregationFunction
    {
        public override int Aggregate(int existingVal, int newVal)
        {
            return Math.Max(existingVal, newVal);
        }

        public override float Aggregate(float existingVal, float newVal)
        {
            return Math.Max(existingVal, newVal);
        }
    }

    /// <summary>
    /// Aggregation that computes the sum
    /// </summary>
    public static readonly AssociationAggregationFunction Sum = new AnonymousAssociationAggregationFunction1();

    private sealed class AnonymousAssociationAggregationFunction1() : AssociationAggregationFunction
    {
        public override int Aggregate(int existingVal, int newVal)
        {
            return existingVal + newVal;
        }

        public override float Aggregate(float existingVal, float newVal)
        {
            return existingVal + newVal;
        }
    }
}
