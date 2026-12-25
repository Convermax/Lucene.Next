using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.QueryParsers.Xml;
using Lucene.Search;
using Org.W3c.Dom;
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

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// UserInputQueryBuilder uses 1 of 2 strategies for thread-safe parsing: 1) Synchronizing access to
/// "parse" calls on a previously supplied QueryParser or.. 2) creating a new QueryParser object for
/// each parse request
/// </summary>
public class UserInputQueryBuilder : IQueryBuilder
{
    private QueryParser unSafeParser;
    private Analyzer analyzer;
    private string defaultField;
    /// <summary>
    /// This constructor has the disadvantage of not being able to change choice of default field name
    /// </summary>
    /// <param name = "parser">thread un-safe query parser</param>
    public UserInputQueryBuilder(QueryParser parser)
    {
        this.unSafeParser = parser;
    }

    public UserInputQueryBuilder(string defaultField, Analyzer analyzer)
    {
        this.analyzer = analyzer;
        this.defaultField = defaultField;
    }

    public virtual Query GetQuery(Element e)
    {
        string text = DOMUtils.GetText(e);
        try
        {
            Query q = null;
            if (unSafeParser != null)
            {
                // synchronize on unsafe parser
                lock (unSafeParser)
                {
                    q = unSafeParser.Parse(text);
                }
            }
            else
            {
                string fieldName = DOMUtils.GetAttribute(e, "fieldName", defaultField);
                // Create new parser
                QueryParser parser = CreateQueryParser(fieldName, analyzer);
                q = parser.Parse(text);
            }

            float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
            return new BoostQuery(q, boost);
        }
        catch (ParseException e1)
        {
            throw new ParserException(e1.GetMessage());
        }
    }

    /// <summary>
    /// Method to create a QueryParser - designed to be overridden
    /// </summary>
    /// <returns>QueryParser</returns>
    protected virtual QueryParser CreateQueryParser(string fieldName, Analyzer analyzer)
    {
        return new QueryParser(fieldName, analyzer);
    }
}
