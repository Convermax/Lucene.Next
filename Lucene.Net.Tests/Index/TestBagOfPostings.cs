using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
[SuppressCodecs("Direct")]
public class TestBagOfPostings : LuceneTestCase
{
    public virtual void Test()
    {
        IList<string> postingsList = new List();
        int numTerms = AtLeast(300);
        int maxTermsPerDoc = TestUtil.NextInt(Random(), 10, 20);
        bool isSimpleText = "SimpleText".Equals(TestUtil.GetPostingsFormat("field"));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), new MockAnalyzer(Random()));
        if ((isSimpleText || iwc.GetMergePolicy() is MockRandomMergePolicy) && (TEST_NIGHTLY || RANDOM_MULTIPLIER > 1))
        {
            // Otherwise test can take way too long (> 2 hours)
            numTerms /= 2;
        }

        if (VERBOSE)
        {
            System.@out.Println("maxTermsPerDoc=" + maxTermsPerDoc);
            System.@out.Println("numTerms=" + numTerms);
        }

        for (int i = 0; i < numTerms; i++)
        {
            string term = Convert.ToString(i);
            for (int j = 0; j < i; j++)
            {
                postingsList.Add(term);
            }
        }

        Collections.Shuffle(postingsList, Random());
        ConcurrentQueue<string> postings = new ConcurrentQueue(postingsList);
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("bagofpostings"));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int threadCount = TestUtil.NextInt(Random(), 1, 5);
        if (VERBOSE)
        {
            System.@out.Println("config: " + iw.w.GetConfig());
            System.@out.Println("threadCount=" + threadCount);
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
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        AssertEquals(1, ir.Leaves().Count);
        LeafReader air = ir.Leaves()[0].Reader();
        Terms terms = air.Terms("field");
        // numTerms-1 because there cannot be a term 0 with 0 postings:
        AssertEquals(numTerms - 1, terms.Count);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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
        public void Run()
        {
            try
            {
                Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
                Org.Apache.Lucene.Document.Field field = NewTextField("field", "", Field.Store.NO);
                document.Add(field);
                startingGun.Await();
                while (!postings.IsEmpty())
                {
                    StringBuilder text = new StringBuilder();
                    HashSet<string> visited = new HashSet();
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
                throw new Exception(e);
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