using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.BooleanClause;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Queries;
public class TestCommonTermsQuery : LuceneTestCase
{
    public virtual void TestBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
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
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.YES));
            doc.Add(NewTextField("field", docs[i], Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 3);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            AssertEquals("2", r.StoredFields().Document(search.scoreDocs[1].doc)["id"]);
            AssertEquals("3", r.StoredFields().Document(search.scoreDocs[2].doc)["id"]);
        }

        {
            // only high freq
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 2);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            AssertEquals("2", r.StoredFields().Document(search.scoreDocs[1].doc)["id"]);
        }

        {
            // low freq is mandatory
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.MUST, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 1);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
        }

        {
            // low freq is mandatory
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.MUST, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "restaurant"));
            query.Add(new Term("field", "universe"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 1);
            AssertEquals("3", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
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
            long seed = Random().NextLong();
            Random r = new Random(seed);
            CommonTermsQuery left = new CommonTermsQuery(RandomOccur(r), RandomOccur(r), r.NextFloat());
            int leftTerms = AtLeast(r, 2);
            for (int i = 0; i < leftTerms; i++)
            {
                left.Add(new Term(TestUtil.RandomRealisticUnicodeString(r), TestUtil.RandomRealisticUnicodeString(r)));
            }

            left.SetHighFreqMinimumNumberShouldMatch(r.NextInt(4));
            left.SetLowFreqMinimumNumberShouldMatch(r.NextInt(4));
            r = new Random(seed);
            CommonTermsQuery right = new CommonTermsQuery(RandomOccur(r), RandomOccur(r), r.NextFloat());
            int rightTerms = AtLeast(r, 2);
            for (int i = 0; i < rightTerms; i++)
            {
                right.Add(new Term(TestUtil.RandomRealisticUnicodeString(r), TestUtil.RandomRealisticUnicodeString(r)));
            }

            right.SetHighFreqMinimumNumberShouldMatch(r.NextInt(4));
            right.SetLowFreqMinimumNumberShouldMatch(r.NextInt(4));
            QueryUtils.CheckEqual(left, right);
        }
    }

    private static Lucene.Search.BooleanClause.Occur RandomOccur(Random random)
    {
        return random.NextBoolean() ? Occur.MUST : Occur.SHOULD;
    }

    public virtual void TestNullTerm()
    {
        Random random = Random();
        CommonTermsQuery query = new CommonTermsQuery(RandomOccur(random), RandomOccur(random), Random().NextFloat());
        // null values are not supported
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            query.Add(null);
        }));
    }

    public virtual void TestMinShouldMatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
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
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.YES));
            doc.Add(NewTextField("field", docs[i], Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.SetLowFreqMinimumNumberShouldMatch(0.5F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 1);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.SetLowFreqMinimumNumberShouldMatch(2.0F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 1);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.SetLowFreqMinimumNumberShouldMatch(0.49F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 3);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            AssertEquals("2", r.StoredFields().Document(search.scoreDocs[1].doc)["id"]);
            AssertEquals("3", r.StoredFields().Document(search.scoreDocs[2].doc)["id"]);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.SetLowFreqMinimumNumberShouldMatch(1.0F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 3);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            AssertEquals("2", r.StoredFields().Document(search.scoreDocs[1].doc)["id"]);
            AssertEquals("3", r.StoredFields().Document(search.scoreDocs[2].doc)["id"]);
            AssertTrue(search.scoreDocs[1].score >= search.scoreDocs[2].score);
        }

        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            query.SetLowFreqMinimumNumberShouldMatch(1.0F);
            query.SetHighFreqMinimumNumberShouldMatch(4.0F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 3);
            AssertEquals(search.scoreDocs[1].score, search.scoreDocs[2].score, 0.0F);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            // doc 2 and 3 only get a score from low freq terms
            AssertEquals(new HashSet(DummyArrays.AsList("2", "3")), new HashSet(DummyArrays.AsList(r.StoredFields().Document(search.scoreDocs[1].doc)["id"], r.StoredFields().Document(search.scoreDocs[2].doc)["id"])));
        }

        {
            // only high freq terms around - check that min should match is applied
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "the"));
            query.SetLowFreqMinimumNumberShouldMatch(1.0F);
            query.SetHighFreqMinimumNumberShouldMatch(2.0F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 4);
        }

        {
            // only high freq terms around - check that min should match is applied
            CommonTermsQuery query = new CommonTermsQuery(Occur.MUST, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "the"));
            query.SetLowFreqMinimumNumberShouldMatch(1.0F);
            query.SetHighFreqMinimumNumberShouldMatch(2.0F);
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 2);
            AssertEquals(new HashSet(DummyArrays.AsList("0", "2")), new HashSet(DummyArrays.AsList(r.StoredFields().Document(search.scoreDocs[0].doc)["id"], r.StoredFields().Document(search.scoreDocs[1].doc)["id"])));
        }

        IOUtils.Dispose(r, w, dir, analyzer);
    }

    /// <summary>
    /// MUST_NOT is not supported
    /// </summary>
    public virtual void TestIllegalOccur()
    {
        Random random = Random();
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new CommonTermsQuery(Occur.MUST_NOT, RandomOccur(random), Random().NextFloat());
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new CommonTermsQuery(RandomOccur(random), Occur.MUST_NOT, Random().NextFloat());
        }));
    }

    [Test]
    public virtual void TestExtend()
    {
        Lucene.Store.Directory dir = NewDirectory();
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
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.YES));
            doc.Add(NewTextField("field", docs[i], Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        // don't use a randomized similarity, e.g. stopwords for DFI can get scored as 0,
        // so boosting them is kind of crazy
        s.SetSimilarity(new BM25Similarity());
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 3);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            AssertEquals("2", r.StoredFields().Document(search.scoreDocs[1].doc)["id"]);
            AssertEquals("3", r.StoredFields().Document(search.scoreDocs[2].doc)["id"]);
        }

        {
            // this one boosts the termQuery("field" "universe") by 10x
            CommonTermsQuery query = new ExtendedCommonTermsQuery(Occur.SHOULD, Occur.SHOULD, Random().NextBoolean() ? 2.0F : 0.5F);
            query.Add(new Term("field", "is"));
            query.Add(new Term("field", "this"));
            query.Add(new Term("field", "end"));
            query.Add(new Term("field", "world"));
            query.Add(new Term("field", "universe"));
            query.Add(new Term("field", "right"));
            TopDocs search = s.Search(query, 10);
            AssertEquals(search.totalHits.Value(), 3);
            AssertEquals("2", r.StoredFields().Document(search.scoreDocs[0].doc)["id"]);
            AssertEquals("3", r.StoredFields().Document(search.scoreDocs[1].doc)["id"]);
            AssertEquals("0", r.StoredFields().Document(search.scoreDocs[2].doc)["id"]);
        }

        IOUtils.Dispose(r, w, dir, analyzer);
    }

    public virtual void TestRandomIndex()
    {
        Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, analyzer);
        CreateRandomIndex(AtLeast(50), w, Random().NextLong());
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        LeafReader wrapper = GetOnlyLeafReader(reader);
        string field = "body";
        Terms terms = wrapper.Terms(field);
        PriorityQueue<TermAndFreq> lowFreqQueue = new AnonymousPriorityQueue(5);
        PriorityQueue<TermAndFreq> highFreqQueue = new AnonymousPriorityQueue1(5);
        try
        {
            Lucene.Index.TermsEnum iterator = terms.GetEnumerator();
            while (iterator.Next() != null)
            {
                if (highFreqQueue.Count() < 5)
                {
                    highFreqQueue.Add(new TermAndFreq(BytesRef.DeepCopyOf(iterator.Term()), iterator.DocFreq()));
                    lowFreqQueue.Add(new TermAndFreq(BytesRef.DeepCopyOf(iterator.Term()), iterator.DocFreq()));
                }
                else
                {
                    if (highFreqQueue.Top().freq < iterator.DocFreq())
                    {
                        highFreqQueue.Top().freq = iterator.DocFreq();
                        highFreqQueue.Top().term = BytesRef.DeepCopyOf(iterator.Term());
                        highFreqQueue.UpdateTop();
                    }

                    if (lowFreqQueue.Top().freq > iterator.DocFreq())
                    {
                        lowFreqQueue.Top().freq = iterator.DocFreq();
                        lowFreqQueue.Top().term = BytesRef.DeepCopyOf(iterator.Term());
                        lowFreqQueue.UpdateTop();
                    }
                }
            }

            int lowFreq = lowFreqQueue.Top().freq;
            int highFreq = highFreqQueue.Top().freq;
            AssumeTrue("unlucky index", highFreq - 1 > lowFreq);
            IList<TermAndFreq> highTerms = QueueToList(highFreqQueue);
            IList<TermAndFreq> lowTerms = QueueToList(lowFreqQueue);
            IndexSearcher searcher = NewSearcher(reader);
            Lucene.Search.BooleanClause.Occur lowFreqOccur = RandomOccur(Random());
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

            TopDocs cqSearch = searcher.Search(cq, reader.MaxDoc());
            TopDocs verifySearch = searcher.Search(verifyQuery.Build(), reader.MaxDoc());
            AssertEquals(verifySearch.totalHits.Value(), cqSearch.totalHits.Value());
            HashSet<int> hits = new HashSet();
            foreach (ScoreDoc doc in verifySearch.scoreDocs)
            {
                hits.Add(doc.doc);
            }

            foreach (ScoreDoc doc in cqSearch.scoreDocs)
            {
                AssertTrue(hits.Remove(doc.doc));
            }

            AssertTrue(hits.IsEmpty());
            /*
             *  need to force merge here since QueryUtils adds checks based
             *  on leave readers which have different statistics than the top
             *  level reader if we have more than one segment. This could
             *  result in a different query / results.
             */
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader reader2 = w.GetReader();
            QueryUtils.Check(Random(), cq, NewSearcher(reader2));
            reader2.Dispose();
        }
        finally
        {
            IOUtils.Dispose(reader, w, dir, analyzer);
        }
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue<TestCommonTermsQuery.TermAndFreq>
    {
        protected override bool LessThan(TermAndFreq a, TermAndFreq b)
        {
            return a.freq > b.freq;
        }
    }

    private sealed class AnonymousPriorityQueue1 : PriorityQueue<TestCommonTermsQuery.TermAndFreq>
    {
        protected override bool LessThan(TermAndFreq a, TermAndFreq b)
        {
            return a.freq < b.freq;
        }
    }

    private static IList<TermAndFreq> QueueToList(PriorityQueue<TermAndFreq> queue)
    {
        IList<TermAndFreq> terms = new List();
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
    /// populates a writer with random stuff. this must be fully reproducable with the seed!
    /// </summary>
    public static void CreateRandomIndex(int numdocs, RandomIndexWriter writer, long seed)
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
        public ExtendedCommonTermsQuery(Lucene.Search.BooleanClause.Occur highFreqOccur, Lucene.Search.BooleanClause.Occur lowFreqOccur, float maxTermFrequency) : base(highFreqOccur, lowFreqOccur, maxTermFrequency)
        {
        }

        protected override Query NewTermQuery(Term term, TermStates termStates)
        {
            Query query = base.NewTermQuery(term, termStates);
            if (term.Text().Equals("universe"))
            {
                query = new BoostQuery(query, 100F);
            }

            return query;
        }
    }
}
