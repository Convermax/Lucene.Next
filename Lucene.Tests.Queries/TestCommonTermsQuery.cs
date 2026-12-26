using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Queries;

public class TestCommonTermsQuery : LuceneTestCase
{
    public virtual void TestBasics()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = LuceneTestCase.NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = LuceneTestCase.NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        string[] docs = new string[]
        {
            "this is the end of the world right",
            "is this it or maybe not",
            "this is the end of the universe as we know it",
            "there is the famous restaurant at the end of the universe"
        };
        for (int i = 0; i < docs.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            doc.Add(NewTextField("field", docs[i], Field.Store.No));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 3);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            AssertEquals("2", r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"]);
            AssertEquals("3", r.GetStoredFields().GetDocument(search.ScoreDocs[2].Doc)["id"]);
        }

        {
            // only high freq
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 2);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            AssertEquals("2", r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"]);
        }

        {
            // low freq is mandatory
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Must, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 1);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
        }

        {
            // low freq is mandatory
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Must, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "restaurant"));
            query.Add(new Term("field", "universe"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 1);
            AssertEquals("3", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
        }

        IOUtils.Dispose(r, w, dir, analyzer);
    }

    public virtual void TestEqualsHashCode()
    {
        CommonTermsQuery query = new CommonTermsQuery(RandomOccur(Random()), RandomOccur(Random()), Random().NextFloat());
        int terms = AtLeast(2);
        for (int i = 0; i < terms; i++)
        {
            query.Add(new Term(TestUtil.RandomRealisticUnicodeString(Random()), TestUtil.RandomRealisticUnicodeString(Random())));
        }

        QueryUtils.CheckHashEquals(query);
        QueryUtils.CheckUnequal(new CommonTermsQuery(RandomOccur(Random()), RandomOccur(Random()), Random().NextFloat()), query);
        {
            int seed = Random().NextInt();
            Random r = new Random(seed);
            CommonTermsQuery left = new CommonTermsQuery(RandomOccur(r), RandomOccur(r), r.NextFloat());
            int leftTerms = AtLeast(r, 2);
            for (int i = 0; i < leftTerms; i++)
            {
                left.Add(new Term(TestUtil.RandomRealisticUnicodeString(r), TestUtil.RandomRealisticUnicodeString(r)));
            }

            left.HighFreqMinimumNumberShouldMatch = r.NextInt(4);
            left.LowFreqMinimumNumberShouldMatch = r.NextInt(4);
            r = new Random(seed);
            CommonTermsQuery right = new CommonTermsQuery(RandomOccur(r), RandomOccur(r), r.NextFloat());
            int rightTerms = AtLeast(r, 2);
            for (int i = 0; i < rightTerms; i++)
            {
                right.Add(new Term(TestUtil.RandomRealisticUnicodeString(r), TestUtil.RandomRealisticUnicodeString(r)));
            }

            right.HighFreqMinimumNumberShouldMatch = r.NextInt(4);
            right.LowFreqMinimumNumberShouldMatch = r.NextInt(4);
            QueryUtils.CheckEqual(left, right);
        }
    }

    private static Occur RandomOccur(Random random)
    {
        return random.NextBoolean() ? Occur.Must : Occur.Should;
    }

    public virtual void TestNullTerm()
    {
        Random random = Random();
        CommonTermsQuery query = new CommonTermsQuery(RandomOccur(random), RandomOccur(random), Random().NextFloat());
        // null values are not supported
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            query.Add(null);
        });
    }

    public virtual void TestMinShouldMatch()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = LuceneTestCase.NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = LuceneTestCase.NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        string[] docs = new string[]
        {
            "this is the end of the world right",
            "is this it or maybe not",
            "this is the end of the universe as we know it",
            "there is the famous restaurant at the end of the universe"
        };
        for (int i = 0; i < docs.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            doc.Add(NewTextField("field", docs[i], Field.Store.No));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.LowFreqMinimumNumberShouldMatch = 0.5F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 1);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.LowFreqMinimumNumberShouldMatch = 2.0F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 1);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.LowFreqMinimumNumberShouldMatch = 0.49F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 3);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            AssertEquals("2", r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"]);
            AssertEquals("3", r.GetStoredFields().GetDocument(search.ScoreDocs[2].Doc)["id"]);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.LowFreqMinimumNumberShouldMatch = 1.0F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 3);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            AssertEquals("2", r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"]);
            AssertEquals("3", r.GetStoredFields().GetDocument(search.ScoreDocs[2].Doc)["id"]);
            AssertTrue(search.ScoreDocs[1].Score >= search.ScoreDocs[2].Score);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.LowFreqMinimumNumberShouldMatch = 1.0F;
            query.HighFreqMinimumNumberShouldMatch = 4.0F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 3);
            AssertEquals(search.ScoreDocs[1].Score, search.ScoreDocs[2].Score, 0.0F);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            // doc 2 and 3 only get a score from low freq terms
            AssertEquals(new HashSet<string>(Arrays.AsList("2", "3")), new HashSet<string>(Arrays.AsList(r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"], r.GetStoredFields().GetDocument(search.ScoreDocs[2].Doc)["id"])));
        }

        {
            // only high freq terms around - check that min should match is applied
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "the"));
            query.LowFreqMinimumNumberShouldMatch = 1.0F;
            query.HighFreqMinimumNumberShouldMatch = 2.0F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 4);
        }

        {
            // only high freq terms around - check that min should match is applied
            CommonTermsQuery query = new CommonTermsQuery(Occur.Must, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "the"));
            query.LowFreqMinimumNumberShouldMatch = 1.0F;
            query.HighFreqMinimumNumberShouldMatch = 2.0F;
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 2);
            AssertEquals(new HashSet<string>(Arrays.AsList("0", "2")), new HashSet<string>(Arrays.AsList(r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"], r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"])));
        }

        IOUtils.Dispose(r, w, dir, analyzer);
    }

    /// <summary>
    /// MustNot is not supported
    /// </summary>
    public virtual void TestIllegalOccur()
    {
        Random random = Random();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new CommonTermsQuery(Occur.MustNot, RandomOccur(random), Random().NextFloat());
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new CommonTermsQuery(RandomOccur(random), Occur.MustNot, Random().NextFloat());
        });
    }

    public virtual void TestExtend()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, analyzer);
        string[] docs = new string[]
        {
            "this is the end of the world right",
            "is this it or maybe not",
            "this is the end of the universe as we know it",
            "there is the famous restaurant at the end of the universe"
        };
        for (int i = 0; i < docs.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            doc.Add(NewTextField("field", docs[i], Field.Store.No));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        // don't use a randomized similarity, e.g. stopwords for DFI can get scored as 0,
        // so boosting them is kind of crazy
        s.Similarity = new BM25Similarity();
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 3);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            AssertEquals("2", r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"]);
            AssertEquals("3", r.GetStoredFields().GetDocument(search.ScoreDocs[2].Doc)["id"]);
        }

        {
            // this one boosts the termQuery("field" "universe") by 10x
            CommonTermsQuery query = new ExtendedCommonTermsQuery(Occur.Should, Occur.Should, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.TotalHits.Value, 3);
            AssertEquals("2", r.GetStoredFields().GetDocument(search.ScoreDocs[0].Doc)["id"]);
            AssertEquals("3", r.GetStoredFields().GetDocument(search.ScoreDocs[1].Doc)["id"]);
            AssertEquals("0", r.GetStoredFields().GetDocument(search.ScoreDocs[2].Doc)["id"]);
        }

        IOUtils.Dispose(r, w, dir, analyzer);
    }

    public virtual void TestRandomIndex()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MaxTermLength));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, analyzer);
        CreateRandomIndex(AtLeast(50), w, Random().NextInt());
        w.ForceMerge(1);
        DirectoryReader reader = w.GetReader();
        LeafReader wrapper = GetOnlyLeafReader(reader);
        string field = "body";
        Terms terms = wrapper.GetTerms(field);
        IComparer<TermAndFreq> compareFreq = Comparator.ComparingInt<TermAndFreq>((tf) => tf.freq);
        PriorityQueue<TermAndFreq> lowFreqQueue = PriorityQueue.UsingComparator(5, compareFreq.Reversed());
        PriorityQueue<TermAndFreq> highFreqQueue = PriorityQueue.UsingComparator(5, compareFreq);
        try
        {
            TermsEnum iterator = terms.GetIterator();
            while (iterator.Next() != null)
            {
                if (highFreqQueue.Count() < 5)
                {
                    highFreqQueue.Add(new TermAndFreq(BytesRef.DeepCopyOf(iterator.Term), iterator.DocFreq));
                    lowFreqQueue.Add(new TermAndFreq(BytesRef.DeepCopyOf(iterator.Term), iterator.DocFreq));
                }
                else
                {
                    if (highFreqQueue.Top.freq < iterator.DocFreq)
                    {
                        highFreqQueue.Top.freq = iterator.DocFreq;
                        highFreqQueue.Top.term = BytesRef.DeepCopyOf(iterator.Term);
                        highFreqQueue.UpdateTop();
                    }

                    if (lowFreqQueue.Top.freq > iterator.DocFreq)
                    {
                        lowFreqQueue.Top.freq = iterator.DocFreq;
                        lowFreqQueue.Top.term = BytesRef.DeepCopyOf(iterator.Term);
                        lowFreqQueue.UpdateTop();
                    }
                }
            }

            int lowFreq = lowFreqQueue.Top.freq;
            int highFreq = highFreqQueue.Top.freq;
            AssumeTrue("unlucky index", highFreq - 1 > lowFreq);
            IList<TermAndFreq> highTerms = QueueToList(highFreqQueue);
            IList<TermAndFreq> lowTerms = QueueToList(lowFreqQueue);
            IndexSearcher searcher = NewSearcher(reader);
            Occur lowFreqOccur = RandomOccur(Random());
            BooleanQuery.Builder verifyQuery = new BooleanQuery.Builder();
            CommonTermsQuery cq = new CommonTermsQuery(RandomOccur(Random()), lowFreqOccur, highFreq - 1);
            foreach (TermAndFreq termAndFreq in lowTerms)
            {
                cq.Add(new Term(field, termAndFreq.term));
                verifyQuery.Add(new BooleanClause(new TermQuery(new Term(field, termAndFreq.term)), lowFreqOccur));
            }

            foreach (TermAndFreq termAndFreq in highTerms)
            {
                cq.Add(new Term(field, termAndFreq.term));
            }

            TopDocs cqSearch = searcher.Search(cq, reader.MaxDoc);
            TopDocs verifySearch = searcher.Search(verifyQuery.Build(), reader.MaxDoc);
            AssertEquals(verifySearch.TotalHits.Value, cqSearch.TotalHits.Value);
            HashSet<int> hits = new HashSet<int>();
            foreach (ScoreDoc doc in verifySearch.ScoreDocs)
            {
                hits.Add(doc.Doc);
            }

            foreach (ScoreDoc doc in cqSearch.ScoreDocs)
            {
                AssertTrue(hits.Remove(doc.Doc));
            }

            AssertTrue(hits.IsEmpty());
            /*
             *  need to force merge here since QueryUtils adds checks based
             *  on leave readers which have different statistics than the top
             *  level reader if we have more than one segment. This could
             *  result in a different query / results.
             */
            w.ForceMerge(1);
            DirectoryReader reader2 = w.GetReader();
            QueryUtils.Check(Random(), cq, NewSearcher(reader2));
            reader2.Dispose();
        }
        finally
        {
            IOUtils.Dispose(reader, w, dir, analyzer);
        }
    }

    private static IList<TermAndFreq> QueueToList(PriorityQueue<TermAndFreq> queue)
    {
        IList<TermAndFreq> terms = new List<TermAndFreq>();
        while (queue.Count() > 0)
        {
            terms.Add(queue.Pop());
        }

        return terms;
    }

    private class TermAndFreq
    {
        internal BytesRef term;
        internal int freq;
        public TermAndFreq(BytesRef term, int freq)
        {
            this.term = term;
            this.freq = freq;
        }
    }

    /// <summary>
    /// populates a writer with random stuff. this must be fully reproducible with the seed!
    /// </summary>
    public static void CreateRandomIndex(int numdocs, RandomIndexWriter writer, int seed)
    {
        Random random = new Random(seed);
        // primary source for our data is from linefiledocs, it's realistic.
        LineFileDocs lineFileDocs = new LineFileDocs(random);
        // TODO: we should add other fields that use things like docs&freqs but omit
        // positions,
        // because linefiledocs doesn't cover all the possibilities.
        for (int i = 0; i < numdocs; i++)
        {
            writer.AddDocument(lineFileDocs.NextDoc());
        }

        lineFileDocs.Dispose();
    }

    private sealed class ExtendedCommonTermsQuery : CommonTermsQuery
    {
        public ExtendedCommonTermsQuery(Occur highFreqOccur, Occur lowFreqOccur, float maxTermFrequency) : base(highFreqOccur, lowFreqOccur, maxTermFrequency)
        {
        }

        protected override Query NewTermQuery(Term term, TermStates termStates)
        {
            Query query = base.NewTermQuery(term, termStates);
            if (term.Text.Equals("universe"))
            {
                query = new BoostQuery(query, 100F);
            }

            return query;
        }
    }
}
