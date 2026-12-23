using Lucene.Analysis;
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

namespace Lucene.Queryparser.Classic;
public class MultiFieldQueryParser : QueryParser
{
    protected string[] fields;
    protected Dictionary<string, float> boosts;
    /// <summary>
    /// Creates a MultiFieldQueryParser. Allows passing of a map with term to Boost, and the boost to
    /// apply to each term.
    /// 
    /// <p>It will, when parse(String query) is called, construct a query like this (assuming the query
    /// consists of two terms and you specify the two fields <code>title</code> and <code>body</code>):
    /// <code>
    /// (title:term1 body:term1) (title:term2 body:term2)
    /// </code>
    /// 
    /// <p>When setDefaultOperator(AND_OPERATOR) is set, the result will be: <code>
    /// +(title:term1 body:term1) +(title:term2 body:term2)
    /// </code>
    /// 
    /// <p>When you pass a boost (title=&gt;5 body=&gt;10) you can get <code>
    /// +(title:term1^5.0 body:term1^10.0) +(title:term2^5.0 body:term2^10.0)
    /// </code>
    /// 
    /// <p>In other words, all the query's terms must appear, but it doesn't matter in what fields they
    /// appear.
    /// </summary>
    public MultiFieldQueryParser(string[] fields, Analyzer analyzer, Dictionary<string, float> boosts) : this(fields, analyzer)
    {
        this.boosts = boosts;
    }

    /// <summary>
    /// Creates a MultiFieldQueryParser.
    /// 
    /// <p>It will, when parse(String query) is called, construct a query like this (assuming the query
    /// consists of two terms and you specify the two fields <code>title</code> and <code>body</code>):
    /// <code>
    /// (title:term1 body:term1) (title:term2 body:term2)
    /// </code>
    /// 
    /// <p>When setDefaultOperator(AND_OPERATOR) is set, the result will be: <code>
    /// +(title:term1 body:term1) +(title:term2 body:term2)
    /// </code>
    /// 
    /// <p>In other words, all the query's terms must appear, but it doesn't matter in what fields they
    /// appear.
    /// </summary>
    public MultiFieldQueryParser(string[] fields, Analyzer analyzer) : base(null, analyzer)
    {
        this.fields = fields;
    }

    protected override Query GetFieldQuery(string field, string queryText, int slop)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            for (int i = 0; i < fields.Length; i++)
            {
                Query subq = base.GetFieldQuery(fields[i], queryText, true);
                if (subq != null)
                {
                    // If the user passes a map of boosts
                    if (boosts != null)
                    {
                        // Get the boost from the map and apply them
                        float? boost = boosts.GetValueOrDefaultNullable(fields[i]);
                        if (boost != null)
                        {
                            subq = new BoostQuery(subq, boost.Value);
                        }
                    }

                    subq = ApplySlop(subq, slop);
                    clauses.Add(subq);
                }
            }

            if (clauses.Count == 0)
                return null;
            return GetMultiFieldQuery(clauses);
        }

        Query q = base.GetFieldQuery(field, queryText, true);
        q = ApplySlop(q, slop);
        return q;
    }

    private Query ApplySlop(Query q, int slop)
    {
        if (q is PhraseQuery)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.SetSlop(slop);
            PhraseQuery pq = (PhraseQuery)(q);
            Lucene.Index.Term[] terms = pq.GetTerms();
            int[] positions = pq.GetPositions();
            for (int i = 0; i < terms.Length; ++i)
            {
                builder.Add(terms[i], positions[i]);
            }

            q = builder.Build();
        }
        else if (q is MultiPhraseQuery)
        {
            MultiPhraseQuery mpq = (MultiPhraseQuery)(q);
            if (slop != mpq.GetSlop())
            {
                q = new MultiPhraseQuery.Builder(mpq).SetSlop(slop).Build();
            }
        }
        else if (q is BoostQuery boostQuery)
        {
            Query subQuery = boostQuery.GetQuery();
            subQuery = ApplySlop(subQuery, slop);
            q = new BoostQuery(subQuery, boostQuery.GetBoost());
        }

        return q;
    }

    private Query ApplyBoost(Query q, string field)
    {
        if (boosts != null)
        {
            float? boost = boosts.GetValueOrDefaultNullable(field);
            if (boost != null)
            {
                q = new BoostQuery(q, boost.Value);
            }
        }

        return q;
    }

    protected override Query GetFieldQuery(string field, string queryText, bool quoted)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            Query[] fieldQueries = new Query[fields.Length];
            int maxTerms = 0;
            for (int i = 0; i < fields.Length; i++)
            {
                Query subq = base.GetFieldQuery(fields[i], queryText, quoted);
                if (subq != null)
                {
                    if (subq is BooleanQuery)
                    {
                        maxTerms = Math.Max(maxTerms, ((BooleanQuery)(subq)).Clauses().Count);
                    }
                    else
                    {
                        maxTerms = Math.Max(1, maxTerms);
                    }

                    fieldQueries[i] = subq;
                }
            }

            for (int termNum = 0; termNum < maxTerms; termNum++)
            {
                IList<Query> termClauses = new List<Query>();
                for (int i = 0; i < fields.Length; i++)
                {
                    if (fieldQueries[i] != null)
                    {
                        Query subq = null;
                        if (fieldQueries[i] is BooleanQuery)
                        {
                            IList<BooleanClause> nestedClauses = ((BooleanQuery)(fieldQueries[i])).Clauses();
                            if (termNum < nestedClauses.Count)
                            {
                                subq = nestedClauses[termNum].query;
                            }
                        }
                        else if (termNum == 0)
                        {
                            // e.g. TermQuery-s
                            subq = fieldQueries[i];
                        }

                        if (subq != null)
                        {
                            if (boosts != null)
                            {
                                // Get the boost from the map and apply them
                                float? boost = boosts.GetValueOrDefaultNullable(fields[i]);
                                if (boost != null)
                                {
                                    subq = new BoostQuery(subq, boost.Value);
                                }
                            }

                            termClauses.Add(subq);
                        }
                    }
                }

                if (maxTerms > 1)
                {
                    if (termClauses.Count > 0)
                    {
                        BooleanQuery.Builder builder = NewBooleanQuery();
                        foreach (Query termClause in termClauses)
                        {
                            builder.Add(termClause, BooleanClause.Occur.SHOULD);
                        }

                        clauses.Add(builder.Build());
                    }
                }
                else
                {
                    clauses.AddAll(termClauses);
                }
            }

            if (clauses.Count == 0)
                return null;
            // When maxTerms > 1, `clauses` holds one group per analyzed TERM POSITION
            // (each group itself a SHOULD-combined field disjunction for that
            // position) rather than one entry per field for a single term. These
            // positions must be combined according to the default operator (e.g. all
            // of them required under AND_OPERATOR), unlike field alternatives, which
            // always stay SHOULD via GetMultiFieldQuery.
            return maxTerms > 1 ? GetMultiTermPositionQuery(clauses) : GetMultiFieldQuery(clauses);
        }

        Query q = base.GetFieldQuery(field, queryText, quoted);
        return q;
    }

    /// <summary>
    /// Combines the per-position field-disjunction groups built above when a single GetFieldQuery call
    /// is analyzed into more than one term (e.g. because the query text reached this method as one
    /// grammar-level token — an escaped separator with no real whitespace, decompounding, CJK
    /// segmentation, synonym expansion, ...). Unlike GetMultiFieldQuery (which combines field
    /// alternatives for a single term and always uses SHOULD), this honors the default operator, since
    /// every term position must be satisfied under AND_OPERATOR — matching this class's documented
    /// "all the query's terms must appear" contract regardless of how the terms reached this method.
    /// </summary>
    protected virtual Query GetMultiTermPositionQuery(IList<Query> positionGroups)
    {
        if (positionGroups.Count == 0)
        {
            return null;
        }

        if (positionGroups.Count == 1)
        {
            return positionGroups[0];
        }

        BooleanClause.Occur occur = GetDefaultOperator() == QueryParser.Operator.OR ? BooleanClause.Occur.SHOULD : BooleanClause.Occur.MUST;
        BooleanQuery.Builder builder = NewBooleanQuery();
        foreach (Query group in positionGroups)
        {
            builder.Add(group, occur);
        }

        return builder.Build();
    }

    protected override Query GetFuzzyQuery(string field, string termStr, float minSimilarity)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            for (int i = 0; i < fields.Length; i++)
            {
                clauses.Add(GetFuzzyQuery(fields[i], termStr, minSimilarity));
            }

            return GetMultiFieldQuery(clauses);
        }

        Query q = base.GetFuzzyQuery(field, termStr, minSimilarity);
        return ApplyBoost(q, field);
    }

    protected override Query GetPrefixQuery(string field, string termStr)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            for (int i = 0; i < fields.Length; i++)
            {
                clauses.Add(GetPrefixQuery(fields[i], termStr));
            }

            return GetMultiFieldQuery(clauses);
        }

        Query q = base.GetPrefixQuery(field, termStr);
        return ApplyBoost(q, field);
    }

    protected override Query GetWildcardQuery(string field, string termStr)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            for (int i = 0; i < fields.Length; i++)
            {
                clauses.Add(GetWildcardQuery(fields[i], termStr));
            }

            return GetMultiFieldQuery(clauses);
        }

        Query q = base.GetWildcardQuery(field, termStr);
        return ApplyBoost(q, field);
    }

    protected override Query GetRangeQuery(string field, string part1, string part2, bool startInclusive, bool endInclusive)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            for (int i = 0; i < fields.Length; i++)
            {
                clauses.Add(GetRangeQuery(fields[i], part1, part2, startInclusive, endInclusive));
            }

            return GetMultiFieldQuery(clauses);
        }

        Query q = base.GetRangeQuery(field, part1, part2, startInclusive, endInclusive);
        return ApplyBoost(q, field);
    }

    protected override Query GetRegexpQuery(string field, string termStr)
    {
        if (field == null)
        {
            IList<Query> clauses = new List<Query>();
            for (int i = 0; i < fields.Length; i++)
            {
                clauses.Add(GetRegexpQuery(fields[i], termStr));
            }

            return GetMultiFieldQuery(clauses);
        }

        Query q = base.GetRegexpQuery(field, termStr);
        return ApplyBoost(q, field);
    }

    /// <summary>
    /// Creates a multifield query
    /// </summary>
     // TODO: investigate more general approach by default, e.g. DisjunctionMaxQuery?
    protected virtual Query GetMultiFieldQuery(IList<Query> queries)
    {
        if (queries.IsEmpty())
        {
            // all clause words were filtered away by the analyzer.
            return null;
        }

        BooleanQuery.Builder query = NewBooleanQuery();
        foreach (Query sub in queries)
        {
            query.Add(sub, BooleanClause.Occur.SHOULD);
        }

        return query.Build();
    }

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
    /// <exception cref = "ParseException">if query parsing fails</exception>
    /// <exception cref = "IllegalArgumentException">if the length of the queries array differs from the length of
    ///     the fields array</exception>
    public static Query Parse(string[] queries, string[] fields, Analyzer analyzer)
    {
        if (queries.Length != fields.Length)
            throw new ArgumentException("queries.length != fields.length");
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        for (int i = 0; i < fields.Length; i++)
        {
            QueryParser qp = new QueryParser(fields[i], analyzer);
            Query q = qp.Parse(queries[i]);
            if (q != null && (!(q is BooleanQuery) || ((BooleanQuery)(q)).Clauses().Count > 0))
            {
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
    /// String[] fields = {"filename", "contents", "description"};
    /// BooleanClause.Occur[] flags = {BooleanClause.Occur.SHOULD,
    ///                BooleanClause.Occur.MUST,
    ///                BooleanClause.Occur.MUST_NOT};
    /// MultiFieldQueryParser.parse("query", fields, flags, analyzer);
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
    /// <exception cref = "ParseException">if query parsing fails</exception>
    /// <exception cref = "IllegalArgumentException">if the length of the fields array differs from the length of
    ///     the flags array</exception>
    public static Query Parse(string query, string[] fields, BooleanClause.Occur[] flags, Analyzer analyzer)
    {
        if (fields.Length != flags.Length)
            throw new ArgumentException("fields.length != flags.length");
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        for (int i = 0; i < fields.Length; i++)
        {
            QueryParser qp = new QueryParser(fields[i], analyzer);
            Query q = qp.Parse(query);
            if (q != null && (!(q is BooleanQuery) || ((BooleanQuery)(q)).Clauses().Count > 0))
            {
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
    /// String[] query = {"query1", "query2", "query3"};
    /// String[] fields = {"filename", "contents", "description"};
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
    /// <exception cref = "ParseException">if query parsing fails</exception>
    /// <exception cref = "IllegalArgumentException">if the length of the queries, fields, and flags array differ</exception>
    public static Query Parse(string[] queries, string[] fields, BooleanClause.Occur[] flags, Analyzer analyzer)
    {
        if (!(queries.Length == fields.Length && queries.Length == flags.Length))
            throw new ArgumentException("queries, fields, and flags array have have different length");
        BooleanQuery.Builder bQuery = new BooleanQuery.Builder();
        for (int i = 0; i < fields.Length; i++)
        {
            QueryParser qp = new QueryParser(fields[i], analyzer);
            Query q = qp.Parse(queries[i]);
            if (q != null && (!(q is BooleanQuery) || ((BooleanQuery)(q)).Clauses().Count > 0))
            {
                bQuery.Add(q, flags[i]);
            }
        }

        return bQuery.Build();
    }
}