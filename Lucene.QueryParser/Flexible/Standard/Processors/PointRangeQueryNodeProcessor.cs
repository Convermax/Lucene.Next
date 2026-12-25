using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor is used to convert <see cref="TermRangeQueryNode"/>s to <see cref="PointRangeQueryNode"/>s. It
/// looks for <c>ConfigurationKeys.POINTS_CONFIG</c> set in the <see cref="FieldConfig"/> of every <see cref="TermRangeQueryNode"/> found. If <c>ConfigurationKeys.POINTS_CONFIG</c> is found, it considers that
/// <see cref="TermRangeQueryNode"/> to be a numeric range query and convert it to <see cref="PointRangeQueryNode"/>.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.POINTS_CONFIG</c></remarks>
/// <seealso cref="TermRangeQueryNode"/>
/// <seealso cref="PointsConfig"/>
/// <seealso cref="PointRangeQueryNode"/>
public class PointRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    /// <summary>
    /// Constructs an empty <see cref="PointRangeQueryNodeProcessor"/> object.
    /// </summary>
    public PointRangeQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is TermRangeQueryNode termRangeNode)
        {
            QueryConfigHandler config = GetQueryConfigHandler();
            if (config != null)
            {
                FieldConfig fieldConfig = config.GetFieldConfig(StringUtils.ToString(termRangeNode.GetField()));
                if (fieldConfig != null)
                {
                    PointsConfig numericConfig = fieldConfig[ConfigurationKeys.POINTS_CONFIG];
                    if (numericConfig != null)
                    {
                        FieldQueryNode lower = termRangeNode.GetLowerBound();
                        FieldQueryNode upper = termRangeNode.GetUpperBound();
                        string lowerText = lower.GetTextAsString();
                        string upperText = upper.GetTextAsString();
                        NumberFormat numberFormat = numericConfig.GetNumberFormat();
                        Number lowerNumber = null, upperNumber = null;
                        if (lowerText.Length() > 0)
                        {
                            try
                            {
                                lowerNumber = numberFormat.Parse(lowerText);
                            }
                            catch (ParseException e)
                            {
                                throw new QueryNodeParseException(new MessageImpl(QueryParserMessages.COULD_NOT_PARSE_NUMBER, lower.GetTextAsString(), numberFormat.GetType().GetCanonicalName()), e);
                            }
                        }

                        if (upperText.Length() > 0)
                        {
                            try
                            {
                                upperNumber = numberFormat.Parse(upperText);
                            }
                            catch (ParseException e)
                            {
                                throw new QueryNodeParseException(new MessageImpl(QueryParserMessages.COULD_NOT_PARSE_NUMBER, upper.GetTextAsString(), numberFormat.GetType().GetCanonicalName()), e);
                            }
                        }

                        if (typeof(int).Equals(numericConfig.GetType()))
                        {
                            if (upperNumber != null)
                                upperNumber = upperNumber.IntValue();
                            if (lowerNumber != null)
                                lowerNumber = lowerNumber.IntValue();
                        }
                        else if (typeof(long).Equals(numericConfig.GetType()))
                        {
                            if (upperNumber != null)
                                upperNumber = upperNumber.LongValue();
                            if (lowerNumber != null)
                                lowerNumber = lowerNumber.LongValue();
                        }
                        else if (typeof(double).Equals(numericConfig.GetType()))
                        {
                            if (upperNumber != null)
                                upperNumber = upperNumber.DoubleValue();
                            if (lowerNumber != null)
                                lowerNumber = lowerNumber.DoubleValue();
                        }
                        else if (typeof(float).Equals(numericConfig.GetType()))
                        {
                            if (upperNumber != null)
                                upperNumber = upperNumber.FloatValue();
                            if (lowerNumber != null)
                                lowerNumber = lowerNumber.FloatValue();
                        }

                        PointQueryNode lowerNode = new PointQueryNode(termRangeNode.GetField(), lowerNumber, numberFormat);
                        PointQueryNode upperNode = new PointQueryNode(termRangeNode.GetField(), upperNumber, numberFormat);
                        bool lowerInclusive = termRangeNode.IsLowerInclusive();
                        bool upperInclusive = termRangeNode.IsUpperInclusive();
                        return new PointRangeQueryNode(lowerNode, upperNode, lowerInclusive, upperInclusive, numericConfig);
                    }
                }
            }
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
