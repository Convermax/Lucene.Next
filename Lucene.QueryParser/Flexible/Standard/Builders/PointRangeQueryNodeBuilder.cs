using Lucene.Document;
using Lucene.Index;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Util;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Search;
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

namespace Lucene.Queryparser.Flexible.Standard.Builders;

public class PointRangeQueryNodeBuilder : StandardQueryBuilder
{
    /// <summary>
    /// Constructs a {@link PointRangeQueryNodeBuilder} object.
    /// </summary>
    public PointRangeQueryNodeBuilder()
    {
    }

    public virtual Query Build(QueryNode queryNode)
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

    object Lucene.Queryparser.Flexible.Core.Builders.QueryBuilder.Build(Lucene.Queryparser.Flexible.Core.Nodes.QueryNode queryNode)
    {
        return Build(queryNode);
    }
}
