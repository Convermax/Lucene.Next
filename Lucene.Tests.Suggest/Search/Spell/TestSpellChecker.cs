using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Spell;

/// <summary>
/// Spell checker test case
/// </summary>
public class TestSpellChecker : LuceneTestCase
{
    private SpellCheckerMock spellChecker;
    private Directory userindex, spellindex;
    private Analyzer analyzer;
    private IList<IndexSearcher> searchers;

    public override void SetUp()
    {
        base.SetUp();

        // create a user index
        userindex = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        IndexWriter writer = new IndexWriter(userindex, new IndexWriterConfig(analyzer));

        for (int i = 0; i < 1000; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("field1", English.IntToEnglish(i), Field.Store.Yes));
            doc.Add(NewTextField("field2", English.IntToEnglish(i + 1), Field.Store.Yes)); // + word thousand
            doc.Add(NewTextField("field3", "fvei" + (i % 2 == 0 ? " five" : ""), Field.Store.Yes)); // + word thousand
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("field1", "eight", Field.Store.Yes)); // "eight" in
            // the index
            // twice
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("field1", "twenty-one twenty-one", Field.Store.Yes)); // "twenty-one" in the index thrice
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("field1", "twenty", Field.Store.Yes)); // "twenty"
            // in the
            // index
            // twice
            writer.AddDocument(doc);
        }

        writer.Dispose();
        searchers = Collections.SynchronizedList(new List<IndexSearcher>());
        // create the spellChecker
        spellindex = NewDirectory();
        spellChecker = new SpellCheckerMock(this, spellindex);
    }

    public override void TearDown()
    {
        userindex.Dispose();
        if (!spellChecker.IsClosed)
        {
            spellChecker.Dispose();
        }

        spellindex.Dispose();
        analyzer.Dispose();
        base.TearDown();
    }

    public virtual void TestBuild()
    {
        IndexReader r = DirectoryReader.Open(userindex);

        spellChecker.ClearIndex();

        Addwords(r, spellChecker, "field1");
        int num_field1 = this.Numdoc();

        Addwords(r, spellChecker, "field2");
        int num_field2 = this.Numdoc();

        AssertEquals(num_field2, num_field1 + 1);

        AssertLastSearcherOpen(4);

        CheckCommonSuggestions(r);
        CheckLevenshteinSuggestions(r);

        spellChecker.StringDistance = new JaroWinklerDistance();
        spellChecker.Accuracy = 0.8F;
        CheckCommonSuggestions(r);
        CheckJaroWinklerSuggestions();
        // the accuracy is set to 0.8 by default, but the best result has a score of 0.925
        string[] similar = spellChecker.SuggestSimilar("fvie", 2, 0.93F);
        AssertTrue(similar.Length == 0);
        similar = spellChecker.SuggestSimilar("fvie", 2, 0.92F);
        AssertTrue(similar.Length == 1);

        similar = spellChecker.SuggestSimilar("fiv", 2);
        AssertTrue(similar.Length > 0);
        AssertEquals(similar[0], "five");

        spellChecker.StringDistance = new NGramDistance(2);
        spellChecker.Accuracy = 0.5F;
        CheckCommonSuggestions(r);
        CheckNGramSuggestions();

        r.Dispose();
    }

    public virtual void TestComparator()
    {
        IndexReader r = DirectoryReader.Open(userindex);
        Directory compIdx = NewDirectory();
        SpellChecker compareSP = new SpellCheckerMock(this, compIdx, new LevenshteinDistance(), new SuggestWordFrequencyComparator());
        Addwords(r, compareSP, "field3");

        string[] similar = compareSP.SuggestSimilar("fvie", 2, r, "field3", SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length == 2);
        // five and fvei have the same score, but different frequencies.
        AssertEquals("fvei", similar[0]);
        AssertEquals("five", similar[1]);
        r.Dispose();
        if (!compareSP.IsClosed)
        {
            compareSP.Dispose();
        }

        compIdx.Dispose();
    }

    public virtual void TestBogusField()
    {
        IndexReader r = DirectoryReader.Open(userindex);
        Directory compIdx = NewDirectory();
        SpellChecker compareSP = new SpellCheckerMock(this, compIdx, new LevenshteinDistance(), new SuggestWordFrequencyComparator());
        Addwords(r, compareSP, "field3");

        string[] similar = compareSP.SuggestSimilar("fvie", 2, r, "bogusFieldBogusField", SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(0, similar.Length);
        r.Dispose();
        if (!compareSP.IsClosed)
        {
            compareSP.Dispose();
        }

        compIdx.Dispose();
    }

    public virtual void TestSuggestModes()
    {
        IndexReader r = DirectoryReader.Open(userindex);
        spellChecker.ClearIndex();
        Addwords(r, spellChecker, "field1");

        {
            string[] similar = spellChecker.SuggestSimilar("", 2, r, "field1", SuggestMode.SuggestWhenNotInIndex);
            AssertEquals(0, similar.Length);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("eighty", 2, r, "field1", SuggestMode.SuggestWhenNotInIndex);
            AssertEquals(1, similar.Length);
            AssertEquals("eighty", similar[0]);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("eight", 2, r, "field1", SuggestMode.SuggestWhenNotInIndex);
            AssertEquals(1, similar.Length);
            AssertEquals("eight", similar[0]);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("", 5, r, "field1", SuggestMode.SuggestMorePopular);
            AssertEquals(0, similar.Length);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("eighty", 5, r, "field1", SuggestMode.SuggestMorePopular);
            AssertEquals(5, similar.Length);
            AssertEquals("eight", similar[0]);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("twenty", 5, r, "field1", SuggestMode.SuggestMorePopular);
            AssertEquals(1, similar.Length);
            AssertEquals("twenty-one", similar[0]);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("eight", 5, r, "field1", SuggestMode.SuggestMorePopular);
            AssertEquals(0, similar.Length);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("", 5, r, "field1", SuggestMode.SuggestAlways);
            AssertEquals(0, similar.Length);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("eighty", 5, r, "field1", SuggestMode.SuggestAlways);
            AssertEquals(5, similar.Length);
            AssertEquals("eight", similar[0]);
        }

        {
            string[] similar = spellChecker.SuggestSimilar("eight", 5, r, "field1", SuggestMode.SuggestAlways);
            AssertEquals(5, similar.Length);
            AssertEquals("eighty", similar[0]);
        }

        r.Dispose();
    }

    private void CheckCommonSuggestions(IndexReader r)
    {
        string[] similar = spellChecker.SuggestSimilar("fvie", 2);
        AssertTrue(similar.Length > 0);
        AssertEquals(similar[0], "five");

        similar = spellChecker.SuggestSimilar("five", 2);
        if (similar.Length > 0)
        {
            AssertFalse(similar[0].Equals("five")); // don't suggest a word for itself
        }

        similar = spellChecker.SuggestSimilar("fiv", 2);
        AssertTrue(similar.Length > 0);
        AssertEquals(similar[0], "five");

        similar = spellChecker.SuggestSimilar("fives", 2);
        AssertTrue(similar.Length > 0);
        AssertEquals(similar[0], "five");

        AssertTrue(similar.Length > 0);
        similar = spellChecker.SuggestSimilar("fie", 2);
        AssertEquals(similar[0], "five");

        //  test restraint to a field
        similar = spellChecker.SuggestSimilar("tousand", 10, r, "field1", SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(0, similar.Length); // there isn't the term thousand in the field field1

        similar = spellChecker.SuggestSimilar("tousand", 10, r, "field2", SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(1, similar.Length); // there is the term thousand in the field field2
    }

    private void CheckLevenshteinSuggestions(IndexReader r)
    {
        // test small word
        string[] similar = spellChecker.SuggestSimilar("fvie", 2);
        AssertEquals(1, similar.Length);
        AssertEquals(similar[0], "five");

        similar = spellChecker.SuggestSimilar("five", 2);
        AssertEquals(1, similar.Length);
        AssertEquals(similar[0], "nine"); // don't suggest a word for itself

        similar = spellChecker.SuggestSimilar("fiv", 2);
        AssertEquals(1, similar.Length);
        AssertEquals(similar[0], "five");

        similar = spellChecker.SuggestSimilar("ive", 2);
        AssertEquals(2, similar.Length);
        AssertEquals(similar[0], "five");
        AssertEquals(similar[1], "nine");

        similar = spellChecker.SuggestSimilar("fives", 2);
        AssertEquals(1, similar.Length);
        AssertEquals(similar[0], "five");

        similar = spellChecker.SuggestSimilar("fie", 2);
        AssertEquals(2, similar.Length);
        AssertEquals(similar[0], "five");
        AssertEquals(similar[1], "nine");

        similar = spellChecker.SuggestSimilar("fi", 2);
        AssertEquals(1, similar.Length);
        AssertEquals(similar[0], "five");

        // test restraint to a field
        similar = spellChecker.SuggestSimilar("tousand", 10, r, "field1", SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(0, similar.Length); // there isn't the term thousand in the field field1

        similar = spellChecker.SuggestSimilar("tousand", 10, r, "field2", SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(1, similar.Length); // there is the term thousand in the field field2

        similar = spellChecker.SuggestSimilar("onety", 2);
        AssertEquals(2, similar.Length);
        AssertEquals(similar[0], "ninety");
        AssertEquals(similar[1], "one");
        // should not throw exception
        spellChecker.SuggestSimilar("tousand", 10, r, null, SuggestMode.SuggestWhenNotInIndex);
    }

    private void CheckJaroWinklerSuggestions()
    {
        string[] similar = spellChecker.SuggestSimilar("onety", 2);
        AssertEquals(2, similar.Length);
        AssertEquals(similar[0], "one");
        AssertEquals(similar[1], "ninety");
    }

    private void CheckNGramSuggestions()
    {
        string[] similar = spellChecker.SuggestSimilar("onety", 2);
        AssertEquals(2, similar.Length);
        AssertEquals(similar[0], "one");
        AssertEquals(similar[1], "ninety");
    }

    private void Addwords(IndexReader r, SpellChecker sc, string field)
    {
        sc.IndexDictionary(new LuceneDictionary(r, field), NewIndexWriterConfig(), false);
    }

    private int Numdoc()
    {
        IndexReader rs = DirectoryReader.Open(spellindex);
        int num = rs.NumDocs;
        AssertTrue(num != 0);
        // System.out.println("num docs: " + num);
        rs.Dispose();
        return num;
    }

    public virtual void TestClose()
    {
        IndexReader r = DirectoryReader.Open(userindex);
        spellChecker.ClearIndex();
        string field = "field1";
        Addwords(r, spellChecker, "field1");
        int num_field1 = this.Numdoc();
        Addwords(r, spellChecker, "field2");
        int num_field2 = this.Numdoc();
        AssertEquals(num_field2, num_field1 + 1);
        CheckCommonSuggestions(r);
        AssertLastSearcherOpen(4);
        spellChecker.Dispose();
        AssertSearchersClosed();

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            spellChecker.Dispose();
        });

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            CheckCommonSuggestions(r);
        });

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            spellChecker.ClearIndex();
        });

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            spellChecker.IndexDictionary(new LuceneDictionary(r, field), NewIndexWriterConfig(), false);
        });

        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            spellChecker.SetSpellIndex(spellindex);
        });

        AssertEquals(4, searchers.Count);
        AssertSearchersClosed();
        r.Dispose();
    }

    /*
    * tests if the internally shared indexsearcher is correctly closed
    * when the spellchecker is concurrently accessed and closed.
    */
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestConcurrentAccess()
    {
        AssertEquals(1, searchers.Count);
        IndexReader r = DirectoryReader.Open(userindex);
        spellChecker.ClearIndex();
        AssertEquals(2, searchers.Count);
        Addwords(r, spellChecker, "field1");
        AssertEquals(3, searchers.Count);
        int num_field1 = this.Numdoc();
        Addwords(r, spellChecker, "field2");
        AssertEquals(4, searchers.Count);
        int num_field2 = this.Numdoc();
        AssertEquals(num_field2, num_field1 + 1);
        int numThreads = AtLeast(2);
        SpellCheckWorker[] workers = new SpellCheckWorker[numThreads];
        Thread[] threads = new Thread[numThreads];
        for (int i = 0; i < numThreads; i++)
        {
            SpellCheckWorker spellCheckWorker = new SpellCheckWorker(this, r);
            workers[i] = spellCheckWorker;
            Thread thread = new Thread(spellCheckWorker.Run) { Name = "testConcurrentAccess-" + i, IsBackground = true };
            threads[i] = thread;
            thread.Start();
        }

        int iterations = AtLeast(3);
        for (int i = 0; i < iterations; i++)
        {
            Thread.Sleep(100);
            // concurrently reset the spell index
            spellChecker.SetSpellIndex(this.spellindex);
            // for debug - prints the internal open searchers
            // showSearchersOpen();
        }

        spellChecker.Dispose();
        // wait for 60 seconds - usually this is very fast but coverage runs could take quite long
        foreach (Thread thread in threads)
        {
            thread.Join(TimeSpan.FromSeconds(60));
        }

        for (int i = 0; i < workers.Length; i++)
        {
            AssertFalse(string.Format(Locale.Root, "worker thread {0} failed", i), workers[i].failed);
            AssertTrue(string.Format(Locale.Root, "worker thread {0} is still running but should be terminated", i), workers[i].terminated);
        }
        // 4 searchers more than iterations
        // 1. at creation
        // 2. clearIndex()
        // 2. and 3. during addwords
        AssertEquals(iterations + 4, searchers.Count);
        AssertSearchersClosed();
        r.Dispose();
    }

    private void AssertLastSearcherOpen(int numSearchers)
    {
        AssertEquals(numSearchers, searchers.Count);
        IndexSearcher[] searcherArray = searchers.ToArray();
        for (int i = 0; i < searcherArray.Length; i++)
        {
            if (i == searcherArray.Length - 1)
            {
                AssertTrue("expected last searcher open but was closed", searcherArray[i].IndexReader.RefCount > 0);
            }
            else
            {
                AssertFalse("expected closed searcher but was open - Index: " + i, searcherArray[i].IndexReader.RefCount > 0);
            }
        }
    }

    private void AssertSearchersClosed()
    {
        foreach (IndexSearcher searcher in searchers)
        {
            AssertEquals(0, searcher.IndexReader.RefCount);
        }
    }

    // For debug
    //  private void showSearchersOpen() {
    //    int count = 0;
    //    for (IndexSearcher searcher : searchers) {
    //      if(searcher.getIndexReader().getRefCount() > 0)
    //        ++count;
    //    }
    //    System.out.println(count);
    //  }
    private class SpellCheckWorker
    {
        private readonly TestSpellChecker pclass;
        private readonly IndexReader reader;
        internal volatile bool terminated = false;
        internal volatile bool failed = false;

        internal SpellCheckWorker(TestSpellChecker pclass, IndexReader reader)
        {
            this.pclass = pclass;
            this.reader = reader;
        }

        public virtual void Run()
        {
            try
            {
                while (true)
                {
                    try
                    {
                        pclass.CheckCommonSuggestions(reader);
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                    catch (Exception e)
                    {
                        e.PrintStackTrace();
                        failed = true;
                        return;
                    }
                }
            }
            finally
            {
                terminated = true;
            }
        }
    }

    internal class SpellCheckerMock(TestSpellChecker pclass, Directory spellIndex, IStringDistance sd, IComparer<SuggestWord> comparator) : SpellChecker(spellIndex, sd, comparator)
    {
        public SpellCheckerMock(TestSpellChecker pclass, Directory spellIndex) : this(pclass, spellIndex, new LevenshteinDistance(), SuggestWordQueue.DefaultComparator)
        {
        }

        public SpellCheckerMock(TestSpellChecker pclass, Directory spellIndex, IStringDistance sd) : this(pclass, spellIndex, sd, SuggestWordQueue.DefaultComparator)
        {
        }

        internal override IndexSearcher CreateSearcher(Directory dir)
        {
            IndexSearcher searcher = base.CreateSearcher(dir);
            pclass.searchers.Add(searcher);
            return searcher;
        }
    }
}
