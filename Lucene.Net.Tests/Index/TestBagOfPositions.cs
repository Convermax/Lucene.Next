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
public class TestBagOfPositions : LuceneTestCase
{
    public virtual void Test()
    {
        IList<string> postingsList = new List<string>();
        int numTerms = AtLeast(100);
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
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("bagofpositions"));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int threadCount = TestUtil.NextInt(Random(), 1, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println("config: " + iw.w.GetConfig());
            DummySystem.@out.Println("threadCount=" + threadCount);
        }

        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        if (Random().NextBoolean())
        {
            fieldType.SetOmitNorms(true);
        }

        int options = Random().NextInt(3);
        if (options == 0)
        {
            // we dont actually need positions
            fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
            fieldType.SetStoreTermVectors(true); // but enforce term vectors when we do this so we check SOMETHING
        }
        else if (options == 1)
        {
            fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        }

        ThreadWrapper[] threads = new ThreadWrapper[threadCount];
        CountDownLatch startingGun = new CountDownLatch(1);
        for (int threadID = 0; threadID < threadCount; threadID++)
        {
            Random threadRandom = new Random(Random().NextInt());
            Lucene.Document.Document document = new Lucene.Document.Document();
            Lucene.Document.Field field = new Lucene.Document.Field("field", "", fieldType);
            document.Add(field);
            threads[threadID] = new AnonymousThreadWrapper(startingGun, postings, threadRandom, maxTermsPerDoc, field, iw, document);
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
            AssertEquals(value, termsEnum.TotalTermFreq()); // don't really need to check more than this, as CheckIndex
        // will verify that totalTermFreq == total number of positions seen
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
                startingGun.Await();
                while (!postings.IsEmpty())
                {
                    StringBuilder text = new StringBuilder();
                    int numTerms = threadRandom.NextInt(maxTermsPerDoc);
                    for (int i = 0; i < numTerms; i++)
                    {
                        string token = postings.Poll();
                        if (token == null)
                        {
                            break;
                        }

                        text.Append(' ');
                        text.Append(token);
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
        private readonly Random threadRandom;
        private readonly int maxTermsPerDoc;
        private readonly Lucene.Document.Field field;
        private readonly RandomIndexWriter iw;
        private readonly Lucene.Document.Document document;
        public AnonymousThreadWrapper(CountDownLatch startingGun, ConcurrentQueue<string> postings, Random threadRandom, int maxTermsPerDoc, Lucene.Document.Field field, RandomIndexWriter iw, Lucene.Document.Document document)
        {
            this.startingGun = startingGun;
            this.postings = postings;
            this.threadRandom = threadRandom;
            this.maxTermsPerDoc = maxTermsPerDoc;
            this.field = field;
            this.iw = iw;
            this.document = document;
        }
    }
}