using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Index;
[SuppressCodecs("Direct")]
public class TestBagOfPostings : LuceneTestCase
{
    // TODO: incredibly slow (sometimes, maybe simpletext)
    [Nightly]
    public virtual void Test()
    {
        IList<string> postingsList = new List<string>();
        int numTerms = AtLeast(300);
        int maxTermsPerDoc = TestUtil.NextInt(Random(), 10, 20);
        bool isSimpleText = "SimpleText".Equals(TestUtil.GetPostingsFormat("field"));
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), new MockAnalyzer(Random()));
        if ((isSimpleText || iwc.GetMergePolicy() is MockRandomMergePolicy) && (TEST_NIGHTLY || RANDOM_MULTIPLIER > 1))
        {
            // Otherwise test can take way too long (> 2 hours)
            numTerms /= 2;
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("maxTermsPerDoc=" + maxTermsPerDoc);
            DummySystem.@out.Println("numTerms=" + numTerms);
        }

        for (int i = 0; i < numTerms; i++)
        {
            string subterm = Convert.ToString(i);
            for (int j = 0; j < i; j++)
            {
                postingsList.Add(subterm);
            }
        }

        Collections.Shuffle(postingsList, Random());
        ConcurrentQueue<string> postings = new ConcurrentQueue<string>(postingsList);
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("bagofpostings"));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int threadCount = TestUtil.NextInt(Random(), 1, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println("config: " + iw.w.GetConfig());
            DummySystem.@out.Println("threadCount=" + threadCount);
        }

        ThreadWrapper[] threads = new ThreadWrapper[threadCount];
        CountDownLatch startingGun = new CountDownLatch(1);
        for (int threadID = 0; threadID < threadCount; threadID++)
        {
            threads[threadID] = new AnonymousThreadWrapper(startingGun, postings, maxTermsPerDoc, iw);
            threads[threadID].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        iw.ForceMerge(1);
        Lucene.Index.DirectoryReader ir = iw.GetReader();
        AssertEquals(1, ir.Leaves().Count);
        LeafReader air = ir.Leaves()[0].Reader();
        Terms terms = air.Terms("field");
        // numTerms-1 because there cannot be a term 0 with 0 postings:
        AssertEquals(numTerms - 1, terms.Size());
        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        BytesRef term;
        while ((term = termsEnum.Next()) != null)
        {
            int value = int.Parse(term.Utf8ToString());
            AssertEquals(value, termsEnum.DocFreq()); // don't really need to check more than this, as CheckIndex
        // will verify that docFreq == actual number of documents seen
        // from a postingsEnum.
        }

        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                Lucene.Document.Document document = new Lucene.Document.Document();
                Lucene.Document.Field field = NewTextField("field", "", Field.Store.NO);
                document.Add(field);
                startingGun.Await();
                while (!postings.IsEmpty())
                {
                    StringBuilder text = new StringBuilder();
                    HashSet<string> visited = new HashSet<string>();
                    for (int i = 0; i < maxTermsPerDoc; i++)
                    {
                        string token = postings.Poll();
                        if (token == null)
                        {
                            break;
                        }

                        if (visited.Contains(token))
                        {
                            // Put it back:
                            postings.Add(token);
                            break;
                        }

                        text.Append(' ');
                        text.Append(token);
                        visited.Add(token);
                    }

                    field.SetStringValue(text.ToString());
                    iw.AddDocument(document);
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly ConcurrentQueue<string> postings;
        private readonly int maxTermsPerDoc;
        private readonly RandomIndexWriter iw;
        public AnonymousThreadWrapper(CountDownLatch startingGun, ConcurrentQueue<string> postings, int maxTermsPerDoc, RandomIndexWriter iw)
        {
            this.startingGun = startingGun;
            this.postings = postings;
            this.maxTermsPerDoc = maxTermsPerDoc;
            this.iw = iw;
        }
    }
}