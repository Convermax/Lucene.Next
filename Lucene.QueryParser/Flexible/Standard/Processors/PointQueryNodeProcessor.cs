using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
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

public class PointQueryNodeProcessor : QueryNodeProcessorImpl
{
    /// <summary>
    /// Constructs a {@link PointQueryNodeProcessor} object.
    /// </summary>
    public PointQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is FieldQueryNode && !(node.GetParent() is RangeQueryNode))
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

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}
