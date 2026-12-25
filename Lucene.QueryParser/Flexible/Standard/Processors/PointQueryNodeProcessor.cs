using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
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
/// This processor is used to convert <see cref="FieldQueryNode"/>s to <see cref="PointRangeQueryNode"/>s. It
/// looks for <c>ConfigurationKeys.POINTS_CONFIG</c> set in the <see cref="FieldConfig"/> of every <see cref="FieldQueryNode"/> found. If <c>ConfigurationKeys.POINTS_CONFIG</c> is found, it considers that
/// <see cref="FieldQueryNode"/> to be a numeric query and convert it to <see cref="PointRangeQueryNode"/> with
/// upper and lower inclusive and lower and upper equals to the value represented by the <see cref="FieldQueryNode"/> converted to <see cref="Number"/>. It means that <b>field:1</b> is converted to
/// <b>field:[1 TO 1]</b>. <br/>
/// <br/>
/// Note that <see cref="FieldQueryNode"/>s children of a <see cref="IRangeQueryNode{T}"/> are ignored.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.POINTS_CONFIG</c></remarks>
/// <seealso cref="FieldQueryNode"/>
/// <seealso cref="PointsConfig"/>
/// <seealso cref="PointQueryNode"/>
public class PointQueryNodeProcessor : QueryNodeProcessorImpl
{
    /// <summary>
    /// Constructs a <see cref="PointQueryNodeProcessor"/> object.
    /// </summary>
    public PointQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is FieldQueryNode && !(node.GetParent() is IRangeQueryNode))
        {
            QueryConfigHandler config = GetQueryConfigHandler();
            if (config != null)
            {
                FieldQueryNode fieldNode = (FieldQueryNode)(node);
                FieldConfig fieldConfig = config.GetFieldConfig(fieldNode.GetFieldAsString());
                if (fieldConfig != null)
                {
                    PointsConfig numericConfig = fieldConfig[ConfigurationKeys.POINTS_CONFIG];
                    if (numericConfig != null)
                    {
                        NumberFormat numberFormat = numericConfig.GetNumberFormat();
                        string text = fieldNode.GetTextAsString();
                        Number number = null;
                        if (text.Length() > 0)
                        {
                            try
                            {
                                number = numberFormat.Parse(text);
                            }
                            catch (ParseException e)
                            {
                                throw new QueryNodeParseException(new MessageImpl(QueryParserMessages.COULD_NOT_PARSE_NUMBER, fieldNode.GetTextAsString(), numberFormat.GetType().GetCanonicalName()), e);
                            }

                            if (typeof(int).Equals(numericConfig.GetType()))
                            {
                                number = number.IntValue();
                            }
                            else if (typeof(long).Equals(numericConfig.GetType()))
                            {
                                number = number.LongValue();
                            }
                            else if (typeof(double).Equals(numericConfig.GetType()))
                            {
                                number = number.DoubleValue();
                            }
                            else if (typeof(float).Equals(numericConfig.GetType()))
                            {
                                number = number.FloatValue();
                            }
                        }
                        else
                        {
                            throw new QueryNodeParseException(new MessageImpl(QueryParserMessages.NUMERIC_CANNOT_BE_EMPTY, fieldNode.GetFieldAsString()));
                        }

                        PointQueryNode lowerNode = new PointQueryNode(fieldNode.GetField(), number, numberFormat);
                        PointQueryNode upperNode = new PointQueryNode(fieldNode.GetField(), number, numberFormat);
                        return new PointRangeQueryNode(lowerNode, upperNode, true, true, numericConfig);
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
