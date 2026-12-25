using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestSameScoresWithThreads : LuceneTestCase
{
    public virtual void Test()
    {
        Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MaxTermLength));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, analyzer);
        LineFileDocs docs = new LineFileDocs(Random());
        int charsToIndex = AtLeast(100000);
        int charsIndexed = 0;
        // System.out.println("bytesToIndex=" + charsToIndex);
        while (charsIndexed < charsToIndex)
        {
            Document doc = docs.NextDoc();
            charsIndexed += doc["body"].Length;
            w.AddDocument(doc); // System.out.println("  bytes=" + charsIndexed + " add: " + doc);
        }

        IndexReader r = w.GetReader();
        // System.out.println("numDocs=" + r.numDocs());
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        Terms terms = MultiTerms.GetTerms(r, "body");
        int termCount = 0;
        TermsEnum termsEnum = terms.GetIterator();
        while (termsEnum.Next() != null)
        {
            termCount++;
        }

        AssertTrue(termCount > 0);
        // Target ~10 terms to search:
        double chance = 10.0 / termCount;
        termsEnum = terms.GetIterator();
        Dictionary<BytesRef, TopDocs> answers = new Dictionary<BytesRef, TopDocs>();
        while (termsEnum.Next() != null)
        {
            if (Random().NextDouble() <= chance)
            {
                BytesRef term = BytesRef.DeepCopyOf(termsEnum.Term);
                answers.Put(term, s.Search(new TermQuery(new Term("body", term)), 100));
            }
        }

        if (!answers.IsEmpty())
        {
            CountDownLatch startingGun = new CountDownLatch(1);
            int numThreads = TestNightly ? TestUtil.NextInt(Random(), 2, 5) : 2;
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            for (int threadID = 0; threadID < numThreads; threadID++)
            {
                ThreadWrapper thread = new AnonymousThreadWrapper(startingGun, answers, s);
                threads[threadID] = thread;
                thread.Start();
            }

            startingGun.CountDown();
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }

        docs.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < 20; i++)
                {
                    IList<KeyValuePair<BytesRef, TopDocs>> shuffled = new List<KeyValuePair<BytesRef, TopDocs>>(answers.GetEntrySet());
                    Collections.Shuffle(shuffled, Random());
                    foreach (KeyValuePair<BytesRef, TopDocs> ent in shuffled)
                    {
                        TopDocs actual = s.Search(new TermQuery(new Term("body", ent.GetKey())), 100);
                        TopDocs expected = ent.GetValue();
                        AssertEquals(expected.TotalHits.Value, actual.TotalHits.Value);
                        AssertEquals("query=" + ent.GetKey().Utf8ToString(), expected.ScoreDocs.Length, actual.ScoreDocs.Length);
                        for (int hit = 0; hit < expected.ScoreDocs.Length; hit++)
                        {
                            AssertEquals(expected.ScoreDocs[hit].Doc, actual.ScoreDocs[hit].Doc);
                            // Floats really should be identical:
                            AssertTrue(expected.ScoreDocs[hit].Score == actual.ScoreDocs[hit].Score);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly Dictionary<BytesRef, TopDocs> answers;
        private readonly IndexSearcher s;
        public AnonymousThreadWrapper(CountDownLatch startingGun, Dictionary<BytesRef, TopDocs> answers, IndexSearcher s)
        {
            this.startingGun = startingGun;
            this.answers = answers;
            this.s = s;
        }
    }
}
