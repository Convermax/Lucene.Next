using Lucene.Documents;
using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;
using StringUtils = Lucene.QueryParsers.Flexible.Core.Util.StringUtils;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// Builds <see cref="PointValues"/> range queries out of <see cref="PointRangeQueryNode"/>s.
/// </summary>
/// <seealso cref="PointRangeQueryNode"/>
public class PointRangeQueryNodeBuilder : IStandardQueryBuilder
{
    /// <summary>
    /// Constructs a <see cref="PointRangeQueryNodeBuilder"/> object.
    /// </summary>
    public PointRangeQueryNodeBuilder()
    {
    }

    public virtual Query Build(IQueryNode queryNode)
    {
        PointRangeQueryNode numericRangeNode = (PointRangeQueryNode)(queryNode);
        PointQueryNode lowerNumericNode = numericRangeNode.LowerBound;
        PointQueryNode upperNumericNode = numericRangeNode.UpperBound;
        Number lowerNumber = lowerNumericNode.Value;
        Number upperNumber = upperNumericNode.Value;
        PointsConfig pointsConfig = numericRangeNode.PointsConfig;
        Type numberType = pointsConfig.Type;
        string field = StringUtils.ToString(numericRangeNode.Field);
        bool minInclusive = numericRangeNode.IsLowerInclusive;
        bool maxInclusive = numericRangeNode.IsUpperInclusive;
        // TODO: push down cleaning up of crazy nulls and inclusive/exclusive elsewhere
        if (typeof(int).Equals(numberType))
        {
            int lower = lowerNumber != null ? lowerNumber.IntValue : int.MinValue;
            if (minInclusive == false)
            {
                lower = lower + 1;
            }

            int upper = upperNumber != null ? upperNumber.IntValue : int.MaxValue;
            if (maxInclusive == false)
            {
                upper = upper - 1;
            }

            return IntPoint.NewRangeQuery(field, lower, upper);
        }
        else if (typeof(long).Equals(numberType))
        {
            long lower = lowerNumber != null ? lowerNumber.LongValue : long.MinValue;
            if (minInclusive == false)
            {
                lower = lower + 1;
            }

            long upper = upperNumber != null ? upperNumber.LongValue : long.MaxValue;
            if (maxInclusive == false)
            {
                upper = upper - 1;
            }

            return LongPoint.NewRangeQuery(field, lower, upper);
        }
        else if (typeof(float).Equals(numberType))
        {
            float lower = lowerNumber != null ? lowerNumber.FloatValue : float.NegativeInfinity;
            if (minInclusive == false)
            {
                lower = MathUtils.NextUp(lower);
            }

            float upper = upperNumber != null ? upperNumber.FloatValue : float.PositiveInfinity;
            if (maxInclusive == false)
            {
                upper = MathUtils.NextDown(upper);
            }

            return FloatPoint.NewRangeQuery(field, lower, upper);
        }
        else if (typeof(double).Equals(numberType))
        {
            double lower = lowerNumber != null ? lowerNumber.DoubleValue : double.NegativeInfinity;
            if (minInclusive == false)
            {
                lower = MathUtils.NextUp(lower);
            }

            double upper = upperNumber != null ? upperNumber.DoubleValue : double.PositiveInfinity;
            if (maxInclusive == false)
            {
                upper = MathUtils.NextDown(upper);
            }

            return DoublePoint.NewRangeQuery(field, lower, upper);
        }
        else
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.UnsupportedNumericDataType, numberType));
        }
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
