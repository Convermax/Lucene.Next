using Lucene.Index;
using Lucene.Queries.Function;
using TermInfo = Lucene.Search.VectorHighlight.FieldTermStack.TermInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// FieldQuery breaks down query object into terms/phrases and keeps them in a QueryPhraseMap
/// structure.
/// </summary>
public class FieldQuery
{
    internal readonly bool fieldMatch;

    // fieldMatch==true,  Map<fieldName,QueryPhraseMap>
    // fieldMatch==false, Map<null,QueryPhraseMap>
    internal NullableKeyMap<QueryPhraseMap> rootMaps = new NullableKeyMap<QueryPhraseMap>();

    // fieldMatch==true,  Map<fieldName,setOfTermsInQueries>
    // fieldMatch==false, Map<null,setOfTermsInQueries>
    internal NullableKeyMap<HashSet<string>> termSetMap = new NullableKeyMap<HashSet<string>>();

    internal sealed class NullableKeyMap<TValue>
    {
        private readonly Dictionary<string, TValue> map = new Dictionary<string, TValue>();
        private bool hasNull;
        private TValue nullValue;

        public int Count => map.Count + (hasNull ? 1 : 0);

        public TValue GetValueOrDefault(string key) => key == null ? (hasNull ? nullValue : default) : map.GetValueOrDefault(key);

        public void Put(string key, TValue value)
        {
            if (key == null)
            {
                hasNull = true;
                nullValue = value;
            }
            else
            {
                map[key] = value;
            }
        }
    }

    internal int termOrPhraseNumber; // used for colored tag support

    // The maximum number of different matching terms accumulated from any one MultiTermQuery
    private static readonly int MaxMtqTerms = 1024;

    public FieldQuery(Query query, IndexReader reader, bool phraseHighlight, bool fieldMatch)
    {
        this.fieldMatch = fieldMatch;
        HashSet<Query> flatQueries = new LinkedHashSet<Query>();
        IndexSearcher searcher;
        if (reader == null)
        {
            searcher = null;
        }
        else
        {
            searcher = new IndexSearcher(reader);
        }

        Flatten(query, searcher, flatQueries, 1F);
        SaveTerms(flatQueries, searcher);
        ICollection<Query> expandQueries = Expand(flatQueries);

        foreach (Query expandQuery in expandQueries)
        {
            Query flatQuery = expandQuery;
            QueryPhraseMap rootMap = GetRootMap(flatQuery);
            rootMap.Add(flatQuery, reader);
            float boost = 1F;
            while (flatQuery is BoostQuery bq)
            {
                flatQuery = bq.Query;
                boost *= bq.Boost;
            }

            if (!phraseHighlight && flatQuery is PhraseQuery pq)
            {
                if (pq.Terms.Length > 1)
                {
                    foreach (Term term in pq.Terms)
                        rootMap.AddTerm(term, boost);
                }
            }
        }
    }

    /// <summary>
    /// For backwards compatibility you can initialize FieldQuery without an IndexReader, which is only
    /// required to support MultiTermQuery
    /// </summary>
    internal FieldQuery(Query query, bool phraseHighlight, bool fieldMatch) : this(query, null, phraseHighlight, fieldMatch)
    {
    }

    protected internal virtual void Flatten(Query sourceQuery, IndexSearcher searcher, ICollection<Query> flatQueries, float boost)
    {
        while (sourceQuery is BoostQuery bq)
        {
            sourceQuery = bq.Query;
            boost *= bq.Boost;
        }

        if (sourceQuery is BooleanQuery boolQ)
        {
            foreach (BooleanClause clause in boolQ)
            {
                if (!clause.IsProhibited)
                {
                    Flatten(clause.Query, searcher, flatQueries, boost);
                }
            }
        }
        else if (sourceQuery is DisjunctionMaxQuery dmq)
        {
            foreach (Query query in dmq)
            {
                Flatten(query, searcher, flatQueries, boost);
            }
        }
        else if (sourceQuery is TermQuery)
        {
            if (boost != 1F)
            {
                sourceQuery = new BoostQuery(sourceQuery, boost);
            }

            if (!flatQueries.Contains(sourceQuery))
                flatQueries.Add(sourceQuery);
        }
        else if (sourceQuery is SynonymQuery synQuery)
        {
            foreach (Term term in synQuery.Terms)
            {
                Flatten(new TermQuery(term), searcher, flatQueries, boost);
            }
        }
        else if (sourceQuery is PhraseQuery pq)
        {
            if (pq.Terms.Length == 1)
                sourceQuery = new TermQuery(pq.Terms[0]);
            if (boost != 1F)
            {
                sourceQuery = new BoostQuery(sourceQuery, boost);
            }

            flatQueries.Add(sourceQuery);
        }
        else if (sourceQuery is ConstantScoreQuery)
        {
            Query q = ((ConstantScoreQuery)sourceQuery).Query;
            if (q != null)
            {
                Flatten(q, searcher, flatQueries, boost);
            }
        }
        else if (sourceQuery is FunctionScoreQuery)
        {
            Query q = ((FunctionScoreQuery)sourceQuery).WrappedQuery;
            if (q != null)
            {
                Flatten(q, searcher, flatQueries, boost);
            }
        }
        else if (searcher != null)
        {
            Query rewritten;
            if (sourceQuery is MultiTermQuery)
            {
                rewritten = new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(MaxMtqTerms).Rewrite(searcher, (MultiTermQuery)sourceQuery);
            }
            else
            {
                rewritten = sourceQuery.Rewrite(searcher);
            }

            if (rewritten != sourceQuery)
            {
                // only rewrite once and then flatten again - the rewritten query could have a special
                // treatment
                // if this method is overwritten in a subclass.
                Flatten(rewritten, searcher, flatQueries, boost);
            }
            // if the query is already rewritten we discard it
        }
        // else discard queries
    }

    /*
    * Create expandQueries from flatQueries.
    *
    * expandQueries := flatQueries + overlapped phrase queries
    *
    * ex1) flatQueries={a,b,c}
    *      => expandQueries={a,b,c}
    * ex2) flatQueries={a,"b c","c d"}
    *      => expandQueries={a,"b c","c d","b c d"}
    */
    internal virtual ICollection<Query> Expand(ICollection<Query> flatQueries)
    {
        HashSet<Query> expandQueries = new LinkedHashSet<Query>();
        List<Query> snapshot = new List<Query>(flatQueries);
        for (int idx = 0; idx < snapshot.Count; idx++)
        {
            Query query = snapshot[idx];
            flatQueries.Remove(query);
            expandQueries.Add(query);
            float queryBoost = 1F;
            while (query is BoostQuery)
            {
                BoostQuery bq = (BoostQuery)query;
                queryBoost *= bq.Boost;
                query = bq.Query;
            }

            if (!(query is PhraseQuery))
                continue;
            for (int jdx = idx + 1; jdx < snapshot.Count; jdx++)
            {
                Query qj = snapshot[jdx];
                float qjBoost = 1F;
                while (qj is BoostQuery)
                {
                    BoostQuery bq = (BoostQuery)qj;
                    qjBoost *= bq.Boost;
                    qj = bq.Query;
                }

                if (!(qj is PhraseQuery))
                    continue;
                CheckOverlap(expandQueries, (PhraseQuery)query, queryBoost, (PhraseQuery)qj, qjBoost);
            }
        }

        return expandQueries;
    }

    /*
    * Check if PhraseQuery A and B have overlapped part.
    *
    * ex1) A="a b", B="b c" => overlap; expandQueries={"a b c"}
    * ex2) A="b c", B="a b" => overlap; expandQueries={"a b c"}
    * ex3) A="a b", B="c d" => no overlap; expandQueries={}
    */
    private void CheckOverlap(ICollection<Query> expandQueries, PhraseQuery a, float aBoost, PhraseQuery b, float bBoost)
    {
        if (a.Slop != b.Slop)
            return;
        Term[] ats = a.Terms;
        Term[] bts = b.Terms;
        if (fieldMatch && !ats[0].Field.Equals(bts[0].Field))
            return;
        CheckOverlap(expandQueries, ats, bts, a.Slop, aBoost);
        CheckOverlap(expandQueries, bts, ats, b.Slop, bBoost);
    }

    /*
    * Check if src and dest have overlapped part and if it is, create PhraseQueries and add expandQueries.
    *
    * ex1) src="a b", dest="c d"       => no overlap
    * ex2) src="a b", dest="a b c"     => no overlap
    * ex3) src="a b", dest="b c"       => overlap; expandQueries={"a b c"}
    * ex4) src="a b c", dest="b c d"   => overlap; expandQueries={"a b c d"}
    * ex5) src="a b c", dest="b c"     => no overlap
    * ex6) src="a b c", dest="b"       => no overlap
    * ex7) src="a a a a", dest="a a a" => overlap;
    *                                     expandQueries={"a a a a a","a a a a a a"}
    * ex8) src="a b c d", dest="b c"   => no overlap
    */
    private void CheckOverlap(ICollection<Query> expandQueries, Term[] src, Term[] dest, int slop, float boost)
    {
        // beginning from 1 (not 0) is safe because that the PhraseQuery has multiple terms
        // is guaranteed in flatten() method (if PhraseQuery has only one term, flatten()
        // converts PhraseQuery to TermQuery)
        for (int i = 1; i < src.Length; i++)
        {
            bool overlap = true;
            for (int j = i; j < src.Length; j++)
            {
                if ((j - i) < dest.Length && !src[j].Text.Equals(dest[j - i].Text))
                {
                    overlap = false;
                    break;
                }
            }

            if (overlap && src.Length - i < dest.Length)
            {
                PhraseQuery.Builder pqBuilder = new PhraseQuery.Builder();
                foreach (Term srcTerm in src)
                    pqBuilder.Add(srcTerm);
                for (int k = src.Length - i; k < dest.Length; k++)
                {
                    pqBuilder.Add(new Term(src[0].Field, dest[k].Text));
                }

                pqBuilder.SetSlop(slop);
                Query pq = pqBuilder.Build();
                if (boost != 1F)
                {
                    pq = new BoostQuery(pq, 1F);
                }

                if (!expandQueries.Contains(pq))
                    expandQueries.Add(pq);
            }
        }
    }

    internal virtual QueryPhraseMap GetRootMap(Query query)
    {
        string key = GetKey(query);
        QueryPhraseMap map = rootMaps.GetValueOrDefault(key);
        if (map == null)
        {
            map = new QueryPhraseMap(this);
            rootMaps.Put(key, map);
        }

        return map;
    }

    /*
    * Return 'key' string. 'key' is the field name of the Query.
    * If not fieldMatch, 'key' will be null.
    */
    private string GetKey(Query query)
    {
        if (!fieldMatch)
            return null;
        while (query is BoostQuery)
        {
            query = ((BoostQuery)query).Query;
        }

        if (query is TermQuery)
            return ((TermQuery)query).Term.Field;
        else if (query is PhraseQuery pq)
        {
            Term[] terms = pq.Terms;
            return terms[0].Field;
        }
        else if (query is MultiTermQuery)
        {
            return ((MultiTermQuery)query).Field;
        }
        else
            throw new Exception("query \"" + query.ToString() + "\" must be flatten first.");
    }

    /*
    * Save the set of terms in the queries to termSetMap.
    *
    * ex1) q=name:john
    *      - fieldMatch==true
    *          termSetMap=Map<"name",Set<"john">>
    *      - fieldMatch==false
    *          termSetMap=Map<null,Set<"john">>
    *
    * ex2) q=name:john title:manager
    *      - fieldMatch==true
    *          termSetMap=Map<"name",Set<"john">,
    *                         "title",Set<"manager">>
    *      - fieldMatch==false
    *          termSetMap=Map<null,Set<"john","manager">>
    *
    * ex3) q=name:"john lennon"
    *      - fieldMatch==true
    *          termSetMap=Map<"name",Set<"john","lennon">>
    *      - fieldMatch==false
    *          termSetMap=Map<null,Set<"john","lennon">>
    */
    internal virtual void SaveTerms(ICollection<Query> flatQueries, IndexSearcher searcher)
    {
        foreach (Query sourceQuery in flatQueries)
        {
            Query query = sourceQuery;
            while (query is BoostQuery)
            {
                query = ((BoostQuery)query).Query;
            }

            HashSet<string> termSet = GetTermSet(query);
            if (query is TermQuery)
                termSet.Add(((TermQuery)query).Term.Text);
            else if (query is PhraseQuery)
            {
                foreach (Term term in ((PhraseQuery)query).Terms)
                    termSet.Add(term.Text);
            }
            else if (query is MultiTermQuery && searcher != null)
            {
                BooleanQuery mtqTerms = (BooleanQuery)query.Rewrite(searcher);
                foreach (BooleanClause clause in mtqTerms)
                {
                    termSet.Add(((TermQuery)clause.Query).Term.Text);
                }
            }
            else
                throw new Exception("query \"" + query.ToString() + "\" must be flatten first.");
        }
    }

    private HashSet<string> GetTermSet(Query query)
    {
        string key = GetKey(query);
        HashSet<string> set = termSetMap.GetValueOrDefault(key);
        if (set == null)
        {
            set = new HashSet<string>();
            termSetMap.Put(key, set);
        }

        return set;
    }

    internal virtual HashSet<string> GetTermSet(string field)
    {
        return termSetMap.GetValueOrDefault(fieldMatch ? field : null);
    }

    /// <returns>QueryPhraseMap</returns>
    public virtual QueryPhraseMap GetFieldTermMap(string fieldName, string term)
    {
        QueryPhraseMap rootMap = GetRootMap(fieldName);
        return rootMap == null ? null : rootMap.subMap.GetValueOrDefault(term);
    }

    /// <returns>QueryPhraseMap</returns>
    public virtual QueryPhraseMap SearchPhrase(string fieldName, IList<TermInfo> phraseCandidate)
    {
        QueryPhraseMap root = GetRootMap(fieldName);
        if (root == null)
            return null;
        return root.SearchPhrase(phraseCandidate);
    }

    private QueryPhraseMap GetRootMap(string fieldName)
    {
        return rootMaps.GetValueOrDefault(fieldMatch ? fieldName : null);
    }

    internal virtual int NextTermOrPhraseNumber()
    {
        return termOrPhraseNumber++;
    }

    /// <summary>
    /// Internal structure of a query for highlighting: represents a nested query structure
    /// </summary>
    public class QueryPhraseMap
    {
        internal bool terminal;
        internal int slop; // valid if terminal == true and phraseHighlight == true
        internal float boost; // valid if terminal == true
        internal int termOrPhraseNumber; // valid if terminal == true
        internal FieldQuery fieldQuery;
        internal Dictionary<string, QueryPhraseMap> subMap = new Dictionary<string, QueryPhraseMap>();

        public QueryPhraseMap(FieldQuery fieldQuery)
        {
            this.fieldQuery = fieldQuery;
        }

        internal virtual void AddTerm(Term term, float boost)
        {
            QueryPhraseMap map = GetOrNewMap(subMap, term.Text);
            map.MarkTerminal(boost);
        }

        private QueryPhraseMap GetOrNewMap(Dictionary<string, QueryPhraseMap> subMap, string term)
        {
            QueryPhraseMap map = subMap.GetValueOrDefault(term);
            if (map == null)
            {
                map = new QueryPhraseMap(fieldQuery);
                subMap.Put(term, map);
            }

            return map;
        }

        internal virtual void Add(Query query, IndexReader reader)
        {
            float boost = 1F;
            while (query is BoostQuery)
            {
                BoostQuery bq = (BoostQuery)query;
                query = bq.Query;
                boost = bq.Boost;
            }

            if (query is TermQuery)
            {
                AddTerm(((TermQuery)query).Term, boost);
            }
            else if (query is PhraseQuery pq)
            {
                Term[] terms = pq.Terms;
                Dictionary<string, QueryPhraseMap> map = subMap;
                QueryPhraseMap qpm = null;
                foreach (Term term in terms)
                {
                    qpm = GetOrNewMap(map, term.Text);
                    map = qpm.subMap;
                }

                qpm.MarkTerminal(pq.Slop, boost);
            }
            else
                throw new Exception("query \"" + query.ToString() + "\" must be flatten first.");
        }

        public virtual QueryPhraseMap GetTermMap(string term)
        {
            return subMap.GetValueOrDefault(term);
        }

        private void MarkTerminal(float boost)
        {
            MarkTerminal(0, boost);
        }

        private void MarkTerminal(int slop, float boost)
        {
            this.terminal = true;
            this.slop = slop;
            this.boost = Math.Max(this.boost, boost);
            this.termOrPhraseNumber = fieldQuery.NextTermOrPhraseNumber();
        }

        public virtual bool IsTerminal => terminal;

        public virtual int Slop => slop;

        public virtual float Boost => boost;

        public virtual int TermOrPhraseNumber => termOrPhraseNumber;

        public virtual QueryPhraseMap SearchPhrase(IList<TermInfo> phraseCandidate)
        {
            QueryPhraseMap currMap = this;
            foreach (TermInfo ti in phraseCandidate)
            {
                currMap = currMap.subMap.GetValueOrDefault(ti.Text);
                if (currMap == null)
                    return null;
            }

            return currMap.IsValidTermOrPhrase(phraseCandidate) ? currMap : null;
        }

        public virtual bool IsValidTermOrPhrase(IList<TermInfo> phraseCandidate)
        {
            // check terminal
            if (!terminal)
                return false;

            // if the candidate is a term, it is valid
            if (phraseCandidate.Count == 1)
                return true;

            // else check whether the candidate is valid phrase
            // compare position-gaps between terms to slop
            int pos = phraseCandidate[0].Position;
            for (int i = 1; i < phraseCandidate.Count; i++)
            {
                int nextPos = phraseCandidate[i].Position;
                if (Math.Abs(nextPos - pos - 1) > slop)
                    return false;
                pos = nextPos;
            }

            return true;
        }
    }
}
