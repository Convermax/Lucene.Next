using Lucene.Documents;
using Lucene.Index;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;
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
        PointQueryNode lowerNumericNode = numericRangeNode.GetLowerBound();
        PointQueryNode upperNumericNode = numericRangeNode.GetUpperBound();
        Number lowerNumber = lowerNumericNode.GetValue();
        Number upperNumber = upperNumericNode.GetValue();
        PointsConfig pointsConfig = numericRangeNode.GetPointsConfig();
        Type numberType = pointsConfig.GetType();
        string field = StringUtils.ToString(numericRangeNode.GetField());
        bool minInclusive = numericRangeNode.IsLowerInclusive();
        bool maxInclusive = numericRangeNode.IsUpperInclusive();
        // TODO: push down cleaning up of crazy nulls and inclusive/exclusive elsewhere
        if (typeof(int).Equals(numberType))
        {
            int lower = (int)(lowerNumber);
            if (lower == null)
            {
                lower = int.MinValue;
            }

            if (minInclusive == false)
            {
                lower = lower + 1;
            }

            int upper = (int)(upperNumber);
            if (upper == null)
            {
                upper = int.MaxValue;
            }

            if (maxInclusive == false)
            {
                upper = upper - 1;
            }

            return IntPoint.NewRangeQuery(field, lower, upper);
        }
        else if (typeof(long).Equals(numberType))
        {
            long lower = (long)(lowerNumber);
            if (lower == null)
            {
                lower = long.MinValue;
            }

            if (minInclusive == false)
            {
                lower = lower + 1;
            }

            long upper = (long)(upperNumber);
            if (upper == null)
            {
                upper = long.MaxValue;
            }

            if (maxInclusive == false)
            {
                upper = upper - 1;
            }

            return LongPoint.NewRangeQuery(field, lower, upper);
        }
        else if (typeof(float).Equals(numberType))
        {
            float lower = (float)(lowerNumber);
            if (lower == null)
            {
                lower = Float.NEGATIVE_INFINITY;
            }

            if (minInclusive == false)
            {
                lower = Math.NextUp(lower);
            }

            float upper = (float)(upperNumber);
            if (upper == null)
            {
                upper = Float.POSITIVE_INFINITY;
            }

            if (maxInclusive == false)
            {
                upper = Math.NextDown(upper);
            }

            return FloatPoint.NewRangeQuery(field, lower, upper);
        }
        else if (typeof(double).Equals(numberType))
        {
            double lower = (double)(lowerNumber);
            if (lower == null)
            {
                lower = double.NegativeInfinity;
            }

            if (minInclusive == false)
            {
                lower = Math.NextUp(lower);
            }

            double upper = (double)(upperNumber);
            if (upper == null)
            {
                upper = double.PositiveInfinity;
            }

            if (maxInclusive == false)
            {
                upper = Math.NextDown(upper);
            }

            return DoublePoint.NewRangeQuery(field, lower, upper);
        }
        else
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.UNSUPPORTED_NUMERIC_DATA_TYPE, numberType));
        }
    }

    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
