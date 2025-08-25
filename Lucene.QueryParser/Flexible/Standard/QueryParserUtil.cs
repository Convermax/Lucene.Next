using Lucene.Analysis;
using Lucene.Queryparser.Flexible.Core;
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

namespace Lucene.Queryparser.Flexible.Standard;
public sealed class QueryParserUtil
{
    /// <summary>
    /// Parses a query which searches on the fields specified.
    /// 
    /// <p>If x fields are specified, this effectively constructs:
    /// 
    /// <pre>
    /// <code>
    /// (field1:query1) (field2:query2) (field3:query3)...(fieldx:queryx)
    /// </code>
    /// </pre>
    /// </summary>
    /// <param name = "queries">Queries strings to parse</param>
    /// <param name = "fields">Fields to search on</param>
    /// <param name = "analyzer">Analyzer to use</param>
    /// <exception cref = "IllegalArgumentException">if the length of the queries array differs from the length of
    ///     the fields array</exception>
    public static Query Parse(string[] queries, string[] fields, Analyzer analyzer)
    {
        if (queries.Length != fields.Length)
            throw new ArgumentException("queries.length != fields.length");
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(analyzer);
        for (int i = 0; i < fields.Length; i++)
        {
            Query q = qp.Parse(queries[i], fields[i]);
            if (q != null)
            {
                // q never null, just being defensive
                bQuery.Add(q, BooleanClause.Occur.SHOULD);
            }
        }

        return bQuery.Build();
    }

    /// <summary>
    /// Parses a query, searching on the fields specified. Use this if you need to specify certain
    /// fields as required, and others as prohibited.
    /// 
    /// <p>Usage:
    /// 
    /// <pre class="prettyprint">
    /// <code>
    /// String[] fields = {&quot;filename&quot;, &quot;contents&quot;, &quot;description&quot;};
    /// BooleanClause.Occur[] flags = {BooleanClause.Occur.SHOULD,
    ///                BooleanClause.Occur.MUST,
    ///                BooleanClause.Occur.MUST_NOT};
    /// MultiFieldQueryParser.parse(&quot;query&quot;, fields, flags, analyzer);
    /// </code>
    /// </pre>
    /// 
    /// <p>The code above would construct a query:
    /// 
    /// <pre>
    /// <code>
    /// (filename:query) +(contents:query) -(description:query)
    /// </code>
    /// </pre>
    /// </summary>
    /// <param name = "query">Query string to parse</param>
    /// <param name = "fields">Fields to search on</param>
    /// <param name = "flags">Flags describing the fields</param>
    /// <param name = "analyzer">Analyzer to use</param>
    /// <exception cref = "IllegalArgumentException">if the length of the fields array differs from the length of
    ///     the flags array</exception>
    public static Query Parse(string query, string[] fields, BooleanClause.Occur[] flags, Analyzer analyzer)
    {
        if (fields.Length != flags.Length)
            throw new ArgumentException("fields.length != flags.length");
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(analyzer);
        for (int i = 0; i < fields.Length; i++)
        {
            Query q = qp.Parse(query, fields[i]);
            if (q != null)
            {
                // q never null, just being defensive
                bQuery.Add(q, flags[i]);
            }
        }

        return bQuery.Build();
    }

    /// <summary>
    /// Parses a query, searching on the fields specified. Use this if you need to specify certain
    /// fields as required, and others as prohibited.
    /// 
    /// <p>Usage:
    /// 
    /// <pre class="prettyprint">
    /// <code>
    /// String[] query = {&quot;query1&quot;, &quot;query2&quot;, &quot;query3&quot;};
    /// String[] fields = {&quot;filename&quot;, &quot;contents&quot;, &quot;description&quot;};
    /// BooleanClause.Occur[] flags = {BooleanClause.Occur.SHOULD,
    ///                BooleanClause.Occur.MUST,
    ///                BooleanClause.Occur.MUST_NOT};
    /// MultiFieldQueryParser.parse(query, fields, flags, analyzer);
    /// </code>
    /// </pre>
    /// 
    /// <p>The code above would construct a query:
    /// 
    /// <pre>
    /// <code>
    /// (filename:query1) +(contents:query2) -(description:query3)
    /// </code>
    /// </pre>
    /// </summary>
    /// <param name = "queries">Queries string to parse</param>
    /// <param name = "fields">Fields to search on</param>
    /// <param name = "flags">Flags describing the fields</param>
    /// <param name = "analyzer">Analyzer to use</param>
    /// <exception cref = "IllegalArgumentException">if the length of the queries, fields, and flags array differ</exception>
    public static Query Parse(string[] queries, string[] fields, BooleanClause.Occur[] flags, Analyzer analyzer)
    {
        if (!(queries.Length == fields.Length && queries.Length == flags.Length))
            throw new ArgumentException("queries, fields, and flags array have have different length");
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(analyzer);
        for (int i = 0; i < fields.Length; i++)
        {
            Query q = qp.Parse(queries[i], fields[i]);
            if (q != null)
            {
                // q never null, just being defensive
                bQuery.Add(q, flags[i]);
            }
        }

        return bQuery.Build();
    }

    /// <summary>
    /// Returns a String where those characters that TextParser expects to be escaped are escaped by a
    /// preceding <code>\</code>.
    /// </summary>
    public static string Escape(string s)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.Length(); i++)
        {
            char c = s.CharAt(i);
            // These characters are part of the query syntax and must be escaped
            if (c == '\\' || c == '+' || c == '-' || c == '!' || c == '(' || c == ')' || c == ':' || c == '^' || c == '[' || c == ']' || c == '"' || c == '{' || c == '}' || c == '~' || c == '*' || c == '?' || c == '|' || c == '&' || c == '/')
            {
                sb.Append('\\');
            }

            sb.Append(c);
        }

        return sb.ToString();
    }
}