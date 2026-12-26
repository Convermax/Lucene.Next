using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search;

public class TestQueryRescorer : LuceneTestCase
{
    private IndexSearcher GetSearcher(IndexReader r)
    {
        IndexSearcher searcher = NewSearcher(r);
        // We rely on more tokens = lower score:
        searcher.Similarity = new ClassicSimilarity();
        return searcher;
    }

    public new static IndexWriterConfig NewIndexWriterConfig()
    {
        // We rely on more tokens = lower score:
        IndexWriterConfig iwc = LuceneTestCase.NewIndexWriterConfig();
        iwc.Similarity = new ClassicSimilarity();
        return iwc;
    }

    private static readonly IList<string> dictionary = Arrays.AsList("river", "quick", "brown", "fox", "jumped", "lazy", "fence");
    internal virtual string RandomSentence()
    {
        int length = Random().NextInt(10);
        StringBuilder sentence = new StringBuilder(dictionary[0] + " ");
        for (int i = 0; i < length; i++)
        {
            sentence.Append(dictionary[Random().NextInt(dictionary.Count - 1)] + " ");
        }

        return sentence.ToString();
    }

    private IndexReader PublishDocs(int numDocs, string fieldName, Directory dir)
    {
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        for (int i = 0; i < numDocs; i++)
        {
            Document d = new Document();
            d.Add(NewStringField("id", Convert.ToString(i), Field.Store.Yes));
            d.Add(NewTextField(fieldName, RandomSentence(), Field.Store.No));
            w.AddDocument(d);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        return reader;
    }

    public virtual void TestRescoreOfASubsetOfHits()
    {
        Directory dir = NewDirectory();
        int numDocs = 100;
        string fieldName = "field";
        IndexReader reader = PublishDocs(numDocs, fieldName, dir);
        // Construct a query that will get numDocs hits.
        string wordOne = dictionary[0];
        TermQuery termQuery = new TermQuery(new Term(fieldName, wordOne));
        IndexSearcher searcher = GetSearcher(reader);
        searcher.Similarity = new BM25Similarity();
        TopDocs hits = searcher.Search(termQuery, numDocs);
        // Next, use a more specific phrase query that will return different scores
        // from the above term query
        string wordTwo = RandomPicks.RandomFrom(Random(), dictionary);
        PhraseQuery phraseQuery = new PhraseQuery(1, fieldName, wordOne, wordTwo);
        // rescore, requesting a smaller topN
        int topN = Random().NextInt(numDocs - 1);
        TopDocs phraseQueryHits = QueryRescorer.Rescore(searcher, hits, phraseQuery, 2.0, topN);
        AssertEquals(topN, phraseQueryHits.ScoreDocs.Length);
        for (int i = 1; i < phraseQueryHits.ScoreDocs.Length; i++)
        {
            AssertTrue(phraseQueryHits.ScoreDocs[i].Score <= phraseQueryHits.ScoreDocs[i - 1].Score);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRescoreIsIdempotent()
    {
        Directory dir = NewDirectory();
        int numDocs = 100;
        string fieldName = "field";
        IndexReader reader = PublishDocs(numDocs, fieldName, dir);
        // Construct a query that will get numDocs hits.
        string wordOne = dictionary[0];
        TermQuery termQuery = new TermQuery(new Term(fieldName, wordOne));
        IndexSearcher searcher = GetSearcher(reader);
        searcher.Similarity = new BM25Similarity();
        TopDocs hits1 = searcher.Search(termQuery, numDocs);
        TopDocs hits2 = searcher.Search(termQuery, numDocs);
        // Next, use a more specific phrase query that will return different scores
        // from the above term query
        string wordTwo = RandomPicks.RandomFrom(Random(), dictionary);
        PhraseQuery phraseQuery = new PhraseQuery(1, fieldName, wordOne, wordTwo);
        // rescore, requesting the same hits as topN
        int topN = numDocs;
        TopDocs firstRescoreHits = QueryRescorer.Rescore(searcher, hits1, phraseQuery, 2.0, topN);
        // now rescore again, where topN is less than numDocs
        topN = Random().NextInt(numDocs - 1);
        ScoreDoc[] secondRescoreHits = QueryRescorer.Rescore(searcher, hits2, phraseQuery, 2.0, topN).ScoreDocs;
        ScoreDoc[] expectedTopNScoreDocs = ArrayUtil.CopyOfSubArray(firstRescoreHits.ScoreDocs, 0, topN);
        CheckHits.CheckEqual(phraseQuery, expectedTopNScoreDocs, secondRescoreHits);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        searcher.Similarity = new ClassicSimilarity();
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Now, resort using PhraseQuery:
        PhraseQuery pq = new PhraseQuery(5, "field", "wizard", "oz");
        TopDocs hits2 = QueryRescorer.Rescore(searcher, hits, pq, 2.0, 10);
        // Resorting changed the order:
        AssertEquals(2, hits2.TotalHits.Value);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[0].Doc)["id"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[1].Doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }

    // Test LUCENE-5682
    public virtual void TestNullScorerTermQuery()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        searcher.Similarity = new ClassicSimilarity();
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Now, resort using TermQuery on term that does not exist.
        TermQuery tq = new TermQuery(new Term("field", "gold"));
        TopDocs hits2 = QueryRescorer.Rescore(searcher, hits, tq, 2.0, 10);
        // Just testing that null scorer is handled.
        AssertEquals(2, hits2.TotalHits.Value);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestCustomCombine()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Now, resort using PhraseQuery, but with an
        // opposite-world combine:
        PhraseQuery pq = new PhraseQuery(5, "field", "wizard", "oz");
        TopDocs hits2 = new AnonymousQueryRescorer(pq).Rescore(searcher, hits, 10);
        // Resorting didn't change the order:
        AssertEquals(2, hits2.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[1].Doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousQueryRescorer : QueryRescorer
    {
        public AnonymousQueryRescorer(Query query) : base(query)
        {
        }

        protected override float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore)
        {
            float score = firstPassScore;
            if (secondPassMatches)
            {
                score -= 2.0F * secondPassScore;
            }

            return score;
        }
    }

    public virtual void TestExplain()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Now, resort using PhraseQuery:
        PhraseQuery pq = new PhraseQuery("field", "wizard", "oz");
        Rescorer rescorer = new AnonymousQueryRescorer1(pq);
        TopDocs hits2 = rescorer.Rescore(searcher, hits, 10);
        // Resorting changed the order:
        AssertEquals(2, hits2.TotalHits.Value);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[0].Doc)["id"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[1].Doc)["id"]);
        int docID = hits2.ScoreDocs[0].Doc;
        Explanation explain = rescorer.Explain(searcher, searcher.Explain(bq.Build(), docID), docID);
        string s = explain.ToString();
        AssertThat(s, ContainsString("TestQueryRescorer+"));
        AssertThat(s, ContainsString("combined first and second pass score"));
        AssertThat(s, ContainsString("first pass score"));
        AssertThat(s, ContainsString("= second pass score"));
        AssertEquals(hits2.ScoreDocs[0].Score, explain.Value.DoubleValue, 0.0F);
        docID = hits2.ScoreDocs[1].Doc;
        explain = rescorer.Explain(searcher, searcher.Explain(bq.Build(), docID), docID);
        s = explain.ToString();
        AssertThat(s, ContainsString("TestQueryRescorer+"));
        AssertThat(s, ContainsString("combined first and second pass score"));
        AssertThat(s, ContainsString("first pass score"));
        AssertThat(s, ContainsString("no second pass score"));
        AssertThat(s, Not(ContainsString("= second pass score")));
        AssertEquals(hits2.ScoreDocs[1].Score, explain.Value.DoubleValue, 0.0F);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousQueryRescorer1 : QueryRescorer
    {
        public AnonymousQueryRescorer1(Query query) : base(query)
        {
        }

        protected override float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore)
        {
            float score = firstPassScore;
            if (secondPassMatches)
            {
                score += 2.0F * secondPassScore;
            }

            return score;
        }
    }

    public virtual void TestMissingSecondPassScore()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Now, resort using PhraseQuery, no slop:
        PhraseQuery pq = new PhraseQuery("field", "wizard", "oz");
        TopDocs hits2 = QueryRescorer.Rescore(searcher, hits, pq, 2.0, 10);
        // Resorting changed the order:
        AssertEquals(2, hits2.TotalHits.Value);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[0].Doc)["id"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits2.ScoreDocs[1].Doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Directory dir = NewDirectory();
        int numDocs = AtLeast(1000);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        int[] idToNum = new int[numDocs];
        int maxValue = TestUtil.NextInt(Random(), 10, 1000000);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            int numTokens = TestUtil.NextInt(Random(), 1, 10);
            StringBuilder b = new StringBuilder();
            for (int j = 0; j < numTokens; j++)
            {
                b.Append("a ");
            }

            doc.Add(NewTextField("field", b.ToString(), Field.Store.No));
            idToNum[i] = Random().NextInt(maxValue);
            doc.Add(new NumericDocValuesField("num", idToNum[i]));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int numHits = TestUtil.NextInt(Random(), 1, numDocs);
        bool reverse = Random().NextBoolean();
        // System.out.println("numHits=" + numHits + " reverse=" + reverse);
        TopDocs hits = s.Search(new TermQuery(new Term("field", "a")), numHits);
        TopDocs hits2 = new AnonymousQueryRescorer2(new FixedScoreQuery(idToNum, reverse)).Rescore(s, hits, numHits);
        int[] expected = new int[numHits];
        for (int i = 0; i < numHits; i++)
        {
            expected[i] = hits.ScoreDocs[i].Doc;
        }

        int reverseInt = reverse ? -1 : 1;
        Arrays.Sort(expected, new AnonymousIComparer(idToNum, reverseInt, r));
        bool fail = false;
        for (int i = 0; i < numHits; i++)
        {
            // System.out.println("expected=" + expected[i] + " vs " + hits2.scoreDocs[i].doc + " v=" +
            // idToNum[Integer.parseInt(r.GetStoredFields().document(expected[i]).get("id"))]);
            if (expected[i] != hits2.ScoreDocs[i].Doc)
            {
                // System.out.println("  diff!");
                fail = true;
            }
        }

        AssertFalse(fail);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousQueryRescorer2 : QueryRescorer
    {
        public AnonymousQueryRescorer2(Query query) : base(query)
        {
        }

        protected override float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore)
        {
            return secondPassScore;
        }
    }

    private sealed class AnonymousIComparer : IComparer<int>
    {
        private int[] idToNum;
        private int reverseInt;
        private IndexReader r;

        public AnonymousIComparer(int[] idToNum, int reverseInt, IndexReader r)
        {
            this.idToNum = idToNum;
            this.reverseInt = reverseInt;
            this.r = r;
        }

        public int Compare(int a, int b)
        {
            try
            {
                int av = idToNum[int.Parse(r.GetStoredFields().GetDocument(a)["id"])];
                int bv = idToNum[int.Parse(r.GetStoredFields().GetDocument(b)["id"])];
                if (av < bv)
                {
                    return -reverseInt;
                }
                else if (bv < av)
                {
                    return reverseInt;
                }
                else
                {
                    // Tie break by docID, ascending
                    return a - b;
                }
            }
            catch (IOException ioe)
            {
                throw new Exception(nameof(IOException), ioe);
            }
        }
    }

    /// <summary>
    /// Just assigns score == idToNum[doc("id")] for each doc.
    /// </summary>
    private class FixedScoreQuery : Query
    {
        private readonly int[] idToNum;
        private readonly bool reverse;
        public FixedScoreQuery(int[] idToNum, bool reverse)
        {
            this.idToNum = idToNum;
            this.reverse = reverse;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(this);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            private AnonymousScorer aclass;
            private readonly LeafReaderContext context;

            public AnonymousDocIdSetIterator(AnonymousScorer aclass, LeafReaderContext context)
            {
                this.aclass = aclass;
                this.context = context;
            }

            public override int DocID => this.aclass.docID;

            public override long Cost => 1;

            public override int NextDoc()
            {
                this.aclass.docID++;
                if (this.aclass.docID >= context.Reader.MaxDoc)
                {
                    return NoMoreDocs;
                }

                return this.aclass.docID;
            }

            public override int Advance(int target)
            {
                this.aclass.docID = target;
                return this.aclass.docID;
            }
        }

        private sealed class AnonymousScorer : Scorer
        {
            internal int docID = -1;
            public override int DocID => docID;

            public override DocIdSetIterator GetIterator()
            {
                return new AnonymousDocIdSetIterator(this, context);
            }

            public override float Score()
            {
                int num = this.pclass.idToNum[int.Parse(context.Reader.GetStoredFields().GetDocument(docID)["id"])];
                if (this.pclass.reverse)
                {
                    // System.out.println("score doc=" + docID + " num=" + num);
                    return num;
                }
                else
                {
                    // System.out.println("score doc=" + docID + " num=" + -num);
                    return 1F / (1 + num);
                }
            }

            public override float GetMaxScore(int upTo)
            {
                return float.PositiveInfinity;
            }

            private readonly FixedScoreQuery pclass;
            private readonly LeafReaderContext context;
            public AnonymousScorer(FixedScoreQuery pclass, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.context = context;
            }
        }

        private sealed class AnonymousWeight : Weight
        {
            private readonly FixedScoreQuery pclass;

            public AnonymousWeight(FixedScoreQuery query) : base(query)
            {
                this.pclass = query;
            }

            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                var scorer = new AnonymousScorer(pclass, context);
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }

            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                return null;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "FixedScoreQuery " + idToNum.Length + " ids; reverse=" + reverse;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && EqualsTo(GetType().Cast<FixedScoreQuery>(other));
        }

        private bool EqualsTo(FixedScoreQuery other)
        {
            return reverse == other.reverse && Arrays.Equals(idToNum, other.idToNum);
        }

        public override int GetHashCode()
        {
            int hash = ClassHash;
            hash = 31 * hash + (reverse ? 0 : 1);
            hash = 31 * hash + Arrays.GetHashCode(idToNum);
            return hash;
        }

        public virtual Query Clone()
        {
            return new FixedScoreQuery(idToNum, reverse);
        }
    }
}
