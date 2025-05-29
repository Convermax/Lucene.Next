using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestSameScoresWithThreads : LuceneTestCase
{
    public virtual void Test()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, analyzer);
        LineFileDocs docs = new LineFileDocs(Random());
        int charsToIndex = AtLeast(100000);
        int charsIndexed = 0;
        // System.out.println("bytesToIndex=" + charsToIndex);
        while (charsIndexed < charsToIndex)
        {
            Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
            charsIndexed += doc["body"].Length();
            w.AddDocument(doc); // System.out.println("  bytes=" + charsIndexed + " add: " + doc);
        }

        IndexReader r = w.GetReader();
        // System.out.println("numDocs=" + r.numDocs());
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        Terms terms = MultiTerms.GetTerms(r, "body");
        int termCount = 0;
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        while (termsEnum.Next() != null)
        {
            termCount++;
        }

        AssertTrue(termCount > 0);
        // Target ~10 terms to search:
        double chance = 10.0 / termCount;
        termsEnum = terms.GetEnumerator();
        Dictionary<BytesRef, TopDocs> answers = new Dictionary();
        while (termsEnum.Next() != null)
        {
            if (Random().NextDouble() <= chance)
            {
                BytesRef term = BytesRef.DeepCopyOf(termsEnum.Term());
                answers.Put(term, s.Search(new TermQuery(new Term("body", term)), 100));
            }
        }

        if (!answers.IsEmpty())
        {
            CountDownLatch startingGun = new CountDownLatch(1);
            int numThreads = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 2, 5) : 2;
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
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < 20; i++)
                {
                    IList<KeyValuePair<BytesRef, TopDocs>> shuffled = new List(answers.EntrySet());
                    Collections.Shuffle(shuffled, Random());
                    foreach (KeyValuePair<BytesRef, TopDocs> ent in shuffled)
                    {
                        TopDocs actual = s.Search(new TermQuery(new Term("body", ent.GetKey())), 100);
                        TopDocs expected = ent.GetValue();
                        AssertEquals(expected.totalHits.Value(), actual.totalHits.Value());
                        AssertEquals("query=" + ent.GetKey().Utf8ToString(), expected.scoreDocs.Length, actual.scoreDocs.Length);
                        for (int hit = 0; hit < expected.scoreDocs.Length; hit++)
                        {
                            AssertEquals(expected.scoreDocs[hit].doc, actual.scoreDocs[hit].doc);
                            // Floats really should be identical:
                            AssertTrue(expected.scoreDocs[hit].score == actual.scoreDocs[hit].score);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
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