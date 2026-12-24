using Lucene.Index;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Search;

/// <summary>
/// A query that wraps precomputed documents and scores
/// </summary>
public class DocAndScoreQuery : Query
{
    /// <summary>
    /// Optional hook to explain why a doc is missing. Returns null for the generic message.
    /// </summary>
    public delegate Explanation NoMatchExplainer(LeafReaderContext context, int doc, int topN);

    private readonly int[] docs;
    private readonly float[] scores;
    private readonly float maxScore;
    private readonly int[] segmentStarts;
    private readonly long visited;
    private readonly object contextIdentity;
    private readonly int reentryCount;
    // Only used in explain(). Omitted from equals()/hashCode().
    private readonly NoMatchExplainer noMatchExplainer;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name = "docs">the global docids of documents that match, in ascending order</param>
    /// <param name = "scores">the scores of the matching documents</param>
    /// <param name = "maxScore">the max of those scores? why do we need to pass in?</param>
    /// <param name = "segmentStarts">the indexes in docs and scores corresponding to the first matching
    ///     document in each segment. If a segment has no matching documents, it should be assigned the
    ///     index of the next segment that does. There should be a final entry that is always
    ///     docs.length-1.</param>
    /// <param name = "visited">the number of graph nodes that were visited, and for which vector distance
    ///     scores were evaluated.</param>
    /// <param name = "contextIdentity">an object identifying the reader context that was used to build this
    ///     query</param>
    internal DocAndScoreQuery(int[] docs, float[] scores, float maxScore, int[] segmentStarts, long visited, object contextIdentity, int reentryCount) : this(docs, scores, maxScore, segmentStarts, visited, contextIdentity, reentryCount, null)
    {
    }

    internal DocAndScoreQuery(int[] docs, float[] scores, float maxScore, int[] segmentStarts, long visited, object contextIdentity, int reentryCount, NoMatchExplainer noMatchExplainer)
    {
        this.docs = docs;
        this.scores = scores;
        this.maxScore = maxScore;
        this.segmentStarts = segmentStarts;
        this.visited = visited;
        this.contextIdentity = contextIdentity;
        this.reentryCount = reentryCount;
        this.noMatchExplainer = noMatchExplainer;
    }

    /// <summary>
    /// Create a query that matches exactly the documents in <c>topK</c> with precomputed scores.
    /// </summary>
    /// <seealso cref="CreateDocAndScoreQuery(IndexReader, TopDocs, int, NoMatchExplainer)"/>
    public static Query CreateDocAndScoreQuery(IndexReader reader, TopDocs topK, int reentryCount)
    {
        return CreateDocAndScoreQuery(reader, topK, reentryCount, null);
    }

    /// <summary>
    /// <para>
    /// Create a query that matches exactly the documents in <c>topK</c> with precomputed scores. The
    /// docids in <c>topK</c> must be global docids with respect to <c>reader</c>, and the query may
    /// only be executed against that reader; <see cref="Query.CreateWeight(IndexSearcher, ScoreMode, float)"/> throws <see cref="InvalidOperationException"/> otherwise.
    /// </para>
    /// <para>
    /// The entries of <c>topK</c> are expected in descending score order, as produced by a
    /// nearest-neighbors search. Note that the <c>TopDocs.ScoreDocs</c> array is sorted by docid in
    /// place, and the max score is captured from its first entry before that happens.
    /// </para>
    /// </summary>
    /// <param name="reader">the reader the <c>topK</c> docids were collected against</param>
    /// <param name="topK">the documents to match and their scores; must be non-empty and is modified in place
    /// as described above</param>
    /// <param name="reentryCount">the number of leaves that were re-entered by the search that produced
    /// <c>topK</c>, purely informational</param>
    /// <param name="noMatchExplainer">optional hook producing a richer explanation for documents not in
    /// <c>topK</c>; may be null</param>
    public static Query CreateDocAndScoreQuery(IndexReader reader, TopDocs topK, int reentryCount, NoMatchExplainer noMatchExplainer)
    {
        int len = topK.scoreDocs.Length;
        if (Asserts.Enabled && !(len > 0))
            throw new InvalidOperationException("len>0");
        float maxScore = topK.scoreDocs[0].score;
        Arrays.Sort(topK.scoreDocs, Comparator.ComparingInt<ScoreDoc>((a) => a.doc));
        int[] docs = new int[len];
        float[] scores = new float[len];
        for (int i = 0; i < len; i++)
        {
            docs[i] = topK.scoreDocs[i].doc;
            scores[i] = topK.scoreDocs[i].score;
        }

        int[] segmentStarts = FindSegmentStarts(reader.Leaves(), docs);
        return new DocAndScoreQuery(docs, scores, maxScore, segmentStarts, topK.totalHits.value, reader.GetContext().Id(), reentryCount, noMatchExplainer);
    }

    internal static int[] FindSegmentStarts(IList<LeafReaderContext> leaves, int[] docs)
    {
        int[] starts = new int[leaves.Count + 1];
        starts[starts.Length - 1] = docs.Length;
        if (starts.Length == 2)
        {
            return starts;
        }

        int resultIndex = 0;
        for (int i = 1; i < starts.Length - 1; i++)
        {
            int upper = leaves[i].docBase;
            resultIndex = Arrays.BinarySearch(docs, resultIndex, docs.Length, upper);
            if (resultIndex < 0)
            {
                resultIndex = -1 - resultIndex;
            }

            starts[i] = resultIndex;
        }

        return starts;
    }

    internal virtual int ReentryCount()
    {
        return reentryCount;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        if (searcher.GetIndexReader().GetContext().Id() != contextIdentity)
        {
            throw new InvalidOperationException("This DocAndScore query was created by a different reader");
        }

        return new AnonymousWeight(this, this, boost);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        private AnonymousScorer aclass;

        public AnonymousDocIdSetIterator(AnonymousScorer aclass)
        {
            this.aclass = aclass;
        }

        public override int DocID()
        {
            return this.aclass.DocIdNoShadow();
        }

        public override int NextDoc()
        {
            if (this.aclass.upTo == -1)
            {
                this.aclass.upTo = this.aclass.lower;
            }
            else
            {
                ++this.aclass.upTo;
            }

            return this.aclass.DocIdNoShadow();
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return this.aclass.upper - this.aclass.lower;
        }
    }

    private sealed class AnonymousScorer : Scorer
    {
        internal readonly int lower;
        internal readonly int upper;
        internal int upTo = -1;
        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousDocIdSetIterator(this);
        }

        public override float GetMaxScore(int docId)
        {
            return this.pclass.maxScore * boost;
        }

        public override float Score()
        {
            return this.pclass.scores[upTo] * boost;
        }

        /// <summary>
        /// move the implementation of docID() into a differently-named method so we can call
        /// it from DocIDSetIterator.docID() even though this class is anonymous
        /// </summary>
        /// <returns>the current docid</returns>
        internal int DocIdNoShadow()
        {
            if (upTo == -1)
            {
                return -1;
            }

            if (upTo >= upper)
            {
                return NO_MORE_DOCS;
            }

            return this.pclass.docs[upTo] - context.docBase;
        }

        public override int DocID()
        {
            return DocIdNoShadow();
        }

        private readonly DocAndScoreQuery pclass;
        private readonly LeafReaderContext context;
        private readonly float boost;

        public AnonymousScorer(DocAndScoreQuery pclass, LeafReaderContext context, float boost)
        {
            this.pclass = pclass;
            this.context = context;
            this.boost = boost;
            lower = this.pclass.segmentStarts[context.ord];
            upper = this.pclass.segmentStarts[context.ord + 1];
        }
    }

    private sealed class AnonymousWeight : Weight
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            int found = Arrays.BinarySearch(this.pclass.docs, doc + context.docBase);
            if (found < 0)
            {
                // Defer to the originating query for a richer reason, but only when this leaf belongs
                // to the reader this query was built against.
                if (this.pclass.noMatchExplainer != null && ReaderUtil.GetTopLevelContext(context).Id() == this.pclass.contextIdentity)
                {
                    Explanation enriched = this.pclass.noMatchExplainer(context, doc, this.pclass.docs.Length);
                    if (enriched != null)
                    {
                        return enriched;
                    }
                }

                return Explanation.NoMatch("Not in top " + this.pclass.docs.Length + " doc(s)");
            }

            return Explanation.Match(this.pclass.scores[found] * boost, "Within top " + this.pclass.docs.Length + " doc(s)");
        }

        public override int Count(LeafReaderContext context)
        {
            return this.pclass.segmentStarts[context.ord + 1] - this.pclass.segmentStarts[context.ord];
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            if (this.pclass.segmentStarts[context.ord] == this.pclass.segmentStarts[context.ord + 1])
            {
                return null;
            }

            var scorer = new AnonymousScorer(this.pclass, context, boost);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly DocAndScoreQuery pclass;
        private readonly float boost;
        public AnonymousWeight(Query query, DocAndScoreQuery pclass, float boost) : base(query)
        {
            this.pclass = pclass;
            this.boost = boost;
        }
    }

    public override string ToString(string field)
    {
        return "DocAndScoreQuery[" + docs.Length + " doc(s), maxScore=" + JavaText.Format(maxScore) + "]";
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public virtual long Visited()
    {
        return visited;
    }

    public override bool Equals(Query obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        return contextIdentity == ((DocAndScoreQuery)obj).contextIdentity && Arrays.Equals(docs, ((DocAndScoreQuery)obj).docs) && Arrays.Equals(scores, ((DocAndScoreQuery)obj).scores);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(ClassHash(), contextIdentity, Arrays.GetHashCode(docs), Arrays.GetHashCode(scores));
    }
}
