using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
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
[SuppressCodecs("SimpleText", "Direct")]
public class TestLongPostings : LuceneTestCase
{
    // Produces a realistic unicode random string that
    // survives MockAnalyzer unchanged:
    private string GetRandomTerm(string other)
    {
        Analyzer a = new MockAnalyzer(Random());
        while (true)
        {
            string s = TestUtil.RandomRealisticUnicodeString(Random());
            if (other != null && s.Equals(other))
            {
                continue;
            }

            using (TokenStream ts = a.TokenStream("foo", s))
            {
                TermToBytesRefAttribute termAtt = ts.GetAttribute(typeof(TermToBytesRefAttribute));
                ts.Reset();
                int count = 0;
                bool changed = false;
                while (ts.IncrementToken())
                {
                    BytesRef termBytes = termAtt.GetBytesRef();
                    if (count == 0 && !termBytes.Utf8ToString().Equals(s))
                    {
                        // The value was changed during analysis.  Keep iterating so the
                        // tokenStream is exhausted.
                        changed = true;
                    }

                    count++;
                }

                ts.End();
                // Did we iterate just once and the value was unchanged?
                if (!changed && count == 1)
                {
                    return s;
                }
            }
        }
    }

    public virtual void TestLongPostings()
    {
        // Don't use _TestUtil.getTempDir so that we own the
        // randomness (ie same seed will point to same dir):
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("longpostings" + "." + Random().NextLong()));
        int NUM_DOCS = AtLeast(1000);
        if (VERBOSE)
        {
            System.@out.Println("TEST: NUM_DOCS=" + NUM_DOCS);
        }

        string s1 = GetRandomTerm(null);
        string s2 = GetRandomTerm(s1);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: s1=" + s1 + " s2=" + s2); /*
      for(int idx=0;idx<s1.length();idx++) {
        System.out.println("  s1 ch=0x" + Integer.toHexString(s1.charAt(idx)));
      }
      for(int idx=0;idx<s2.length();idx++) {
        System.out.println("  s2 ch=0x" + Integer.toHexString(s2.charAt(idx)));
      }
      */
        }

        FixedBitSet isS1 = new FixedBitSet(NUM_DOCS);
        for (int idx = 0; idx < NUM_DOCS; idx++)
        {
            if (Random().NextBoolean())
            {
                isS1.Set(idx);
            }
        }

        IndexReader r;
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetMergePolicy(NewLogMergePolicy());
        iwc.SetRAMBufferSizeMB(16.0 + 16.0 * Random().NextDouble());
        iwc.SetMaxBufferedDocs(-1);
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, iwc);
        for (int idx = 0; idx < NUM_DOCS; idx++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string s = isS1[idx] ? s1 : s2;
            Org.Apache.Lucene.Document.Field f = NewTextField("field", s, Field.Store.NO);
            int count = TestUtil.NextInt(Random(), 1, 4);
            for (int ct = 0; ct < count; ct++)
            {
                doc.Add(f);
            }

            riw.AddDocument(doc);
        }

        r = riw.GetReader();
        riw.Dispose();
        AssertEquals(NUM_DOCS, r.NumDocs());
        AssertTrue(r.DocFreq(new Term("field", s1)) > 0);
        AssertTrue(r.DocFreq(new Term("field", s2)) > 0);
        int num = AtLeast(1000);
        for (int iter = 0; iter < num; iter++)
        {
            string term;
            bool doS1;
            if (Random().NextBoolean())
            {
                term = s1;
                doS1 = true;
            }
            else
            {
                term = s2;
                doS1 = false;
            }

            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + iter + " doS1=" + doS1);
            }

            PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "field", new BytesRef(term));
            int docID = -1;
            while (docID < DocIdSetIterator.NO_MORE_DOCS)
            {
                int what = Random().NextInt(3);
                if (what == 0)
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: docID=" + docID + "; do next()");
                    }

                    // nextDoc
                    int expected = docID + 1;
                    while (true)
                    {
                        if (expected == NUM_DOCS)
                        {
                            expected = int.MaxValue;
                            break;
                        }
                        else if (isS1[expected] == doS1)
                        {
                            break;
                        }
                        else
                        {
                            expected++;
                        }
                    }

                    docID = postings.NextDoc();
                    if (VERBOSE)
                    {
                        System.@out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3)
                    {
                        if (VERBOSE)
                        {
                            System.@out.Println("    check positions");
                        }

                        int freq = postings.Freq();
                        AssertTrue(freq >= 1 && freq <= 4);
                        for (int pos = 0; pos < freq; pos++)
                        {
                            AssertEquals(pos, postings.NextPosition());
                            if (Random().NextBoolean())
                            {
                                postings.GetPayload();
                                if (Random().NextBoolean())
                                {
                                    // get it again
                                    postings.GetPayload();
                                }
                            }
                        }
                    }
                }
                else
                {
                    // advance
                    int targetDocID;
                    if (docID == -1)
                    {
                        targetDocID = Random().NextInt(NUM_DOCS + 1);
                    }
                    else
                    {
                        targetDocID = docID + TestUtil.NextInt(Random(), 1, NUM_DOCS - docID);
                    }

                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: docID=" + docID + "; do advance(" + targetDocID + ")");
                    }

                    int expected = targetDocID;
                    while (true)
                    {
                        if (expected == NUM_DOCS)
                        {
                            expected = int.MaxValue;
                            break;
                        }
                        else if (isS1[expected] == doS1)
                        {
                            break;
                        }
                        else
                        {
                            expected++;
                        }
                    }

                    docID = postings.Advance(targetDocID);
                    if (VERBOSE)
                    {
                        System.@out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3)
                    {
                        int freq = postings.Freq();
                        AssertTrue(freq >= 1 && freq <= 4);
                        for (int pos = 0; pos < freq; pos++)
                        {
                            AssertEquals(pos, postings.NextPosition());
                            if (Random().NextBoolean())
                            {
                                postings.GetPayload();
                                if (Random().NextBoolean())
                                {
                                    // get it again
                                    postings.GetPayload();
                                }
                            }
                        }
                    }
                }
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    // a weaker form of testLongPostings, that doesnt check positions
    public virtual void TestLongPostingsNoPositions()
    {
        DoTestLongPostingsNoPositions(IndexOptions.DOCS);
        DoTestLongPostingsNoPositions(IndexOptions.DOCS_AND_FREQS);
    }

    public virtual void DoTestLongPostingsNoPositions(IndexOptions options)
    {
        // Don't use _TestUtil.getTempDir so that we own the
        // randomness (ie same seed will point to same dir):
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("longpostings" + "." + Random().NextLong()));
        int NUM_DOCS = AtLeast(1000);
        if (VERBOSE)
        {
            System.@out.Println("TEST: NUM_DOCS=" + NUM_DOCS);
        }

        string s1 = GetRandomTerm(null);
        string s2 = GetRandomTerm(s1);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: s1=" + s1 + " s2=" + s2); /*
      for(int idx=0;idx<s1.length();idx++) {
        System.out.println("  s1 ch=0x" + Integer.toHexString(s1.charAt(idx)));
      }
      for(int idx=0;idx<s2.length();idx++) {
        System.out.println("  s2 ch=0x" + Integer.toHexString(s2.charAt(idx)));
      }
      */
        }

        FixedBitSet isS1 = new FixedBitSet(NUM_DOCS);
        for (int idx = 0; idx < NUM_DOCS; idx++)
        {
            if (Random().NextBoolean())
            {
                isS1.Set(idx);
            }
        }

        IndexReader r;
        if (true)
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetMergePolicy(NewLogMergePolicy());
            iwc.SetRAMBufferSizeMB(16.0 + 16.0 * Random().NextDouble());
            iwc.SetMaxBufferedDocs(-1);
            RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, iwc);
            FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
            ft.SetIndexOptions(options);
            for (int idx = 0; idx < NUM_DOCS; idx++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                string s = isS1[idx] ? s1 : s2;
                Org.Apache.Lucene.Document.Field f = NewField("field", s, ft);
                int count = TestUtil.NextInt(Random(), 1, 4);
                for (int ct = 0; ct < count; ct++)
                {
                    doc.Add(f);
                }

                riw.AddDocument(doc);
            }

            r = riw.GetReader();
            riw.Dispose();
        }
        else
        {
            r = DirectoryReader.Open(dir);
        }

        AssertEquals(NUM_DOCS, r.NumDocs());
        AssertTrue(r.DocFreq(new Term("field", s1)) > 0);
        AssertTrue(r.DocFreq(new Term("field", s2)) > 0);
        int num = AtLeast(1000);
        for (int iter = 0; iter < num; iter++)
        {
            string term;
            bool doS1;
            if (Random().NextBoolean())
            {
                term = s1;
                doS1 = true;
            }
            else
            {
                term = s2;
                doS1 = false;
            }

            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + iter + " doS1=" + doS1 + " term=" + term);
            }

            PostingsEnum docs;
            PostingsEnum postings;
            if (options == IndexOptions.DOCS)
            {
                docs = TestUtil.Docs(Random(), r, "field", new BytesRef(term), null, PostingsEnum.NONE);
                postings = null;
            }
            else
            {
                docs = postings = TestUtil.Docs(Random(), r, "field", new BytesRef(term), null, PostingsEnum.FREQS);
                if (!(postings != null))
                    Debug.Fail("postings!=null");
            }

            if (!(docs != null))
                Debug.Fail("docs!=null");
            int docID = -1;
            while (docID < DocIdSetIterator.NO_MORE_DOCS)
            {
                int what = Random().NextInt(3);
                if (what == 0)
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: docID=" + docID + "; do next()");
                    }

                    // nextDoc
                    int expected = docID + 1;
                    while (true)
                    {
                        if (expected == NUM_DOCS)
                        {
                            expected = int.MaxValue;
                            break;
                        }
                        else if (isS1[expected] == doS1)
                        {
                            break;
                        }
                        else
                        {
                            expected++;
                        }
                    }

                    docID = docs.NextDoc();
                    if (VERBOSE)
                    {
                        System.@out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3 && postings != null)
                    {
                        int freq = postings.Freq();
                        AssertTrue(freq >= 1 && freq <= 4);
                    }
                }
                else
                {
                    // advance
                    int targetDocID;
                    if (docID == -1)
                    {
                        targetDocID = Random().NextInt(NUM_DOCS + 1);
                    }
                    else
                    {
                        targetDocID = docID + TestUtil.NextInt(Random(), 1, NUM_DOCS - docID);
                    }

                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: docID=" + docID + "; do advance(" + targetDocID + ")");
                    }

                    int expected = targetDocID;
                    while (true)
                    {
                        if (expected == NUM_DOCS)
                        {
                            expected = int.MaxValue;
                            break;
                        }
                        else if (isS1[expected] == doS1)
                        {
                            break;
                        }
                        else
                        {
                            expected++;
                        }
                    }

                    docID = docs.Advance(targetDocID);
                    if (VERBOSE)
                    {
                        System.@out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3 && postings != null)
                    {
                        int freq = postings.Freq();
                        AssertTrue("got invalid freq=" + freq, freq >= 1 && freq <= 4);
                    }
                }
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}