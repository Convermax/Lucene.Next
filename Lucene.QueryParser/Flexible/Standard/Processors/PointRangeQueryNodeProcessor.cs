using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Core.Util;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Nodes;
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

namespace Lucene.Queryparser.Flexible.Standard.Processors;
public class PointRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    /// <summary>
    /// Constructs an empty {@link PointRangeQueryNodeProcessor} object.
    /// </summary>
    public PointRangeQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is TermRangeQueryNode)
        {
            QueryConfigHandler config = GetQueryConfigHandler();
            if (config != null)
            {
                TermRangeQueryNode termRangeNode = (TermRangeQueryNode)(node);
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

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}