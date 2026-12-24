using System.Text;
using Lucene.Analysis;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Classic;
using Lucene.Search;
using static Lucene.Search.BooleanClause;

namespace Lucene.QueryParsers.ComplexPhrase;

/// <summary>
/// <para>
/// QueryParser which permits complex phrase query syntax eg "(john jon jonathan~) peters*".
/// </para>
/// <para>
/// Performs potentially multiple passes over Query text to parse any nested logic in
/// PhraseQueries. - First pass takes any PhraseQuery content between quotes and stores for
/// subsequent pass. All other query content is parsed as normal - Second pass parses any stored
/// PhraseQuery content, checking all embedded clauses are referring to the same field and therefore
/// can be rewritten as Span queries. All PhraseQuery clauses are expressed as ComplexPhraseQuery
/// objects
/// </para>
/// <para>
/// This could arguably be done in one pass using a new QueryParser but here I am working within
/// the constraints of the existing parser as a base class. This currently simply feeds all phrase
/// content through an analyzer to select phrase terms - any "special" syntax such as * ~ * etc are
/// not given special status
/// </para>
/// </summary>
public class ComplexPhraseQueryParser : QueryParser
{
    private List<ComplexPhraseQuery> complexPhrases = null;
    private bool isPass2ResolvingPhrases;
    private bool inOrder = true;
    /// <summary>
    /// When <c>inOrder</c> is true, the search terms must exists in the documents as the same
    /// order as in query.
    /// </summary>
    /// <param name="inOrder">parameter to choose between ordered or un-ordered proximity search</param>
    public virtual void SetInOrder(bool inOrder)
    {
        this.inOrder = inOrder;
    }

    private ComplexPhraseQuery currentPhraseQuery = null;
    public ComplexPhraseQueryParser(string f, Analyzer a) : base(f, a)
    {
    }

    protected override Query GetFieldQuery(string field, string queryText, int slop)
    {
        ComplexPhraseQuery cpq = new ComplexPhraseQuery(field, queryText, slop, inOrder);
        // add to list of phrases to be parsed once
        complexPhrases.Add(cpq);
        // we
        // are through with this pass
        return cpq;
    }

    public override Query Parse(string query)
    {
        if (isPass2ResolvingPhrases)
        {
            MultiTermQuery.RewriteMethod oldMethod = GetMultiTermRewriteMethod();
            try
            {
                // Temporarily force BooleanQuery rewrite so that Parser will
                // generate visible
                // collection of terms which we can convert into SpanQueries.
                // ConstantScoreRewrite mode produces an
                // opaque ConstantScoreQuery object which cannot be interrogated for
                // terms in the same way a BooleanQuery can.
                // QueryParser is not guaranteed threadsafe anyway so this temporary
                // state change should not
                // present an issue
                SetMultiTermRewriteMethod(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
                return base.Parse(query);
            }
            finally
            {
                SetMultiTermRewriteMethod(oldMethod);
            }
        }

        // First pass - parse the top-level query recording any PhraseQuerys
        // which will need to be resolved
        complexPhrases = new List<ComplexPhraseQuery>();
        Query q = base.Parse(query);
        // Perform second pass, using this QueryParser to parse any nested
        // PhraseQueries with different
        // set of syntax restrictions (i.e. all fields must be same)
        isPass2ResolvingPhrases = true;
        try
        {
            for (IEnumerator<ComplexPhraseQuery> iterator = complexPhrases.GetEnumerator(); iterator.MoveNext();)
            {
                currentPhraseQuery = iterator.Current;
                // in each phrase, now parse the contents between quotes as a
                // separate parse operation
                currentPhraseQuery.ParsePhraseElements(this);
            }
        }
        finally
        {
            isPass2ResolvingPhrases = false;
        }

        return q;
    }

    // There is No "getTermQuery throws ParseException" method to override so
    // unfortunately need
    // to throw a runtime exception here if a term for another field is embedded
    // in phrase query
    protected override Query NewTermQuery(Term term, float boost)
    {
        if (isPass2ResolvingPhrases)
        {
            try
            {
                CheckPhraseClauseIsForSameField(term.Field());
            }
            catch (Lucene.QueryParsers.Classic.ParseException pe)
            {
                throw new Exception("Error parsing complex phrase", pe);
            }
        }

        return base.NewTermQuery(term, boost);
    }

    // Helper method used to report on any clauses that appear in query syntax
    private void CheckPhraseClauseIsForSameField(string field)
    {
        if (!field.Equals(currentPhraseQuery.field))
        {
            throw new Lucene.QueryParsers.Classic.ParseException("Cannot have clause for field \"" + field + "\" nested in phrase " + " for field \"" + currentPhraseQuery.field + "\"");
        }
    }

    protected override Query GetWildcardQuery(string field, string termStr)
    {
        if (isPass2ResolvingPhrases)
        {
            CheckPhraseClauseIsForSameField(field);
        }

        return base.GetWildcardQuery(field, termStr);
    }

    protected override Query GetRangeQuery(string field, string part1, string part2, bool startInclusive, bool endInclusive)
    {
        if (isPass2ResolvingPhrases)
        {
            CheckPhraseClauseIsForSameField(field);
        }

        return base.GetRangeQuery(field, part1, part2, startInclusive, endInclusive);
    }

    protected override Query NewRangeQuery(string field, string part1, string part2, bool startInclusive, bool endInclusive)
    {
        MultiTermQuery.RewriteMethod originalRewriteMethod = GetMultiTermRewriteMethod();
        try
        {
            if (isPass2ResolvingPhrases)
            {
                SetMultiTermRewriteMethod(MultiTermQuery.SCORING_BOOLEAN_REWRITE);
            }

            return base.NewRangeQuery(field, part1, part2, startInclusive, endInclusive);
        }
        finally
        {
            SetMultiTermRewriteMethod(originalRewriteMethod);
        }
    }

    protected override Query GetFuzzyQuery(string field, string termStr, float minSimilarity)
    {
        if (isPass2ResolvingPhrases)
        {
            CheckPhraseClauseIsForSameField(field);
        }

        return base.GetFuzzyQuery(field, termStr, minSimilarity);
    }

    /*
     * Used to handle the query content in between quotes and produced Span-based
     * interpretations of the clauses.
     */
    internal class ComplexPhraseQuery : Query
    {
        internal readonly string field;
        internal readonly string phrasedQueryStringContents;
        internal readonly int slopFactor;
        private readonly bool inOrder;
        private readonly Query[] contents = new Query[1];
        public ComplexPhraseQuery(string field, string phrasedQueryStringContents, int slopFactor, bool inOrder)
        {
            this.field = Objects.RequireNonNull(field);
            this.phrasedQueryStringContents = Objects.RequireNonNull(phrasedQueryStringContents);
            this.slopFactor = slopFactor;
            this.inOrder = inOrder;
        }

        // Called by ComplexPhraseQueryParser for each phrase after the main
        // parse
        // thread is through
        protected internal virtual void ParsePhraseElements(ComplexPhraseQueryParser qp)
        {
            string oldDefaultParserField = qp.field;
            try
            {
                // temporarily set the QueryParser to be parsing the default field for this phrase e.g
                // author:"fred* smith"
                qp.field = this.field;
                contents[0] = qp.Parse(phrasedQueryStringContents);
            }
            finally
            {
                qp.field = oldDefaultParserField;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query contents = this.contents[0];
            // ArrayList spanClauses = new ArrayList();
            if (contents is TermQuery || contents is MultiTermQuery || contents is SynonymQuery)
            {
                return contents;
            }

            // Build a sequence of Span clauses arranged in a SpanNear - child
            // clauses can be complex
            // Booleans e.g. nots and ors etc
            int numNegatives = 0;
            if (!(contents is BooleanQuery))
            {
                throw new ArgumentException("Unknown query type \"" + contents.GetType().GetName() + "\" found in phrase query string \"" + phrasedQueryStringContents + "\"");
            }

            BooleanQuery bq = (BooleanQuery)contents;
            SpanQuery[] allSpanClauses = new SpanQuery[bq.Clauses().Count];
            // For all clauses e.g. one* two~
            int i = 0;
            foreach (BooleanClause clause in bq)
            {
                // HashSet bclauseterms=new HashSet();
                Query qc = clause.query;
                // Rewrite this clause e.g one* becomes (one OR onerous)
                qc = indexSearcher.Rewrite(qc);
                if (clause.occur.Equals(BooleanClause.Occur.MUST_NOT))
                {
                    numNegatives++;
                }

                while (qc is BoostQuery)
                {
                    qc = ((BoostQuery)qc).GetQuery();
                }

                if (qc is BooleanQuery || qc is SynonymQuery)
                {
                    List<SpanQuery> sc = new List<SpanQuery>();
                    BooleanQuery booleanClause = qc is BooleanQuery ? (BooleanQuery)qc : Convert((SynonymQuery)qc);
                    AddComplexPhraseClause(sc, booleanClause);
                    if (sc.Count > 0)
                    {
                        allSpanClauses[i] = sc[0];
                    }
                    else
                    {
                        // Insert fake term e.g. phrase query was for "Fred Smithe*" and
                        // there were no "Smithe*" terms - need to
                        // prevent match on just "Fred".
                        allSpanClauses[i] = new SpanTermQuery(new Term(field, "Dummy clause because no terms found - must match nothing"));
                    }
                }
                else if (qc is MatchNoDocsQuery)
                {
                    // Insert fake term e.g. phrase query was for "Fred Smithe*" and
                    // there were no "Smithe*" terms - need to
                    // prevent match on just "Fred".
                    allSpanClauses[i] = new SpanTermQuery(new Term(field, "Dummy clause because no terms found - must match nothing"));
                }
                else
                {
                    if (qc is TermQuery)
                    {
                        TermQuery tq = (TermQuery)qc;
                        allSpanClauses[i] = new SpanTermQuery(tq.GetTerm());
                    }
                    else
                    {
                        throw new ArgumentException("Unknown query type \"" + qc.GetType().GetName() + "\" found in phrase query string \"" + phrasedQueryStringContents + "\"");
                    }
                }

                i += 1;
            }

            if (numNegatives == 0)
            {
                // The simple case - no negative elements in phrase
                return new SpanNearQuery(allSpanClauses, slopFactor, inOrder);
            }

            // Complex case - we have mixed positives and negatives in the
            // sequence.
            // Need to return a SpanNotQuery
            List<SpanQuery> positiveClauses = new List<SpanQuery>();
            i = 0;
            foreach (BooleanClause clause in bq)
            {
                if (!clause.occur.Equals(BooleanClause.Occur.MUST_NOT))
                {
                    positiveClauses.Add(allSpanClauses[i]);
                }

                i += 1;
            }

            SpanQuery[] includeClauses = positiveClauses.ToArray();
            SpanQuery include = null;
            if (includeClauses.Length == 1)
            {
                // only one positive clause
                include = includeClauses[0];
            }
            else
            {
                // need to increase slop factor based on gaps introduced by
                // negatives
                include = new SpanNearQuery(includeClauses, slopFactor + numNegatives, inOrder);
            }

            // Use sequence of positive and negative values as the exclude.
            SpanNearQuery exclude = new SpanNearQuery(allSpanClauses, slopFactor, inOrder);
            SpanNotQuery snot = new SpanNotQuery(include, exclude);
            return snot;
        }

        private BooleanQuery Convert(SynonymQuery qc)
        {
            BooleanQuery.Builder bqb = new BooleanQuery.Builder();
            foreach (Term t in qc.GetTerms())
            {
                bqb.Add(new BooleanClause(new TermQuery(t), Occur.SHOULD));
            }

            return bqb.Build();
        }

        private void AddComplexPhraseClause(IList<SpanQuery> spanClauses, BooleanQuery qc)
        {
            List<SpanQuery> ors = new List<SpanQuery>();
            List<SpanQuery> nots = new List<SpanQuery>();
            // For all clauses e.g. one* two~
            foreach (BooleanClause clause in qc)
            {
                Query childQuery = clause.query;
                while (childQuery is BoostQuery)
                {
                    BoostQuery bq = (BoostQuery)childQuery;
                    childQuery = bq.GetQuery();
                }

                // select the list to which we will add these options
                List<SpanQuery> chosenList = ors;
                if (clause.occur == BooleanClause.Occur.MUST_NOT)
                {
                    chosenList = nots;
                }

                if (childQuery is TermQuery)
                {
                    TermQuery tq = (TermQuery)childQuery;
                    SpanQuery stq = new SpanTermQuery(tq.GetTerm());
                    chosenList.Add(stq);
                }
                else if (childQuery is BooleanQuery)
                {
                    BooleanQuery cbq = (BooleanQuery)childQuery;
                    AddComplexPhraseClause(chosenList, cbq);
                }
                else if (childQuery is MatchNoDocsQuery)
                {
                    // Insert fake term e.g. phrase query was for "Fred Smithe*" and
                    // there were no "Smithe*" terms - need to
                    // prevent match on just "Fred".
                    SpanQuery stq = new SpanTermQuery(new Term(field, "Dummy clause because no terms found - must match nothing"));
                    chosenList.Add(stq);
                }
                else
                {
                    // TODO alternatively could call extract terms here?
                    throw new ArgumentException("Unknown query type:" + childQuery.GetType().GetName());
                }
            }

            if (ors.Count == 0)
            {
                return;
            }

            SpanOrQuery soq = new SpanOrQuery(ors.ToArray());
            if (nots.Count == 0)
            {
                spanClauses.Add(soq);
            }
            else
            {
                SpanOrQuery snqs = new SpanOrQuery(nots.ToArray());
                SpanNotQuery snq = new SpanNotQuery(soq, snqs);
                spanClauses.Add(snq);
            }
        }

        public override string ToString(string field)
        {
            StringBuilder sb = new StringBuilder();
            if (!this.field.Equals(field))
            {
                sb.Append(this.field).Append(":");
            }

            sb.Append("\"").Append(phrasedQueryStringContents).Append("\"");
            if (slopFactor != 0)
            {
                sb.Append("~").Append(slopFactor);
            }

            return sb.ToString();
        }

        public override int GetHashCode()
        {
            int prime = 31;
            int result = ClassHash();
            result = prime * result + field.GetHashCode();
            result = prime * result + phrasedQueryStringContents.GetHashCode();
            result = prime * result + slopFactor;
            result = prime * result + (inOrder ? 1 : 0);
            return result;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && EqualsTo((ComplexPhraseQuery)other);
        }

        private bool EqualsTo(ComplexPhraseQuery other)
        {
            return field.Equals(other.field) && phrasedQueryStringContents.Equals(other.phrasedQueryStringContents) && slopFactor == other.slopFactor && inOrder == other.inOrder;
        }
    }
}
