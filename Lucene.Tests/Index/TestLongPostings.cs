using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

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

            using (TokenStream ts = a.GetTokenStream("foo", s))
            {
                ITermToBytesRefAttribute termAtt = ts.GetAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
                ts.Reset();
                int count = 0;
                bool changed = false;
                while (ts.IncrementToken())
                {
                    BytesRef termBytes = termAtt.BytesRef;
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

    public virtual void DoTestLongPostings()
    {
        // Don't use _TestUtil.getTempDir so that we own the
        // randomness (ie same seed will point to same dir):
        Directory dir = NewFSDirectory(CreateTempDir("longpostings" + "." + Random().NextLong()));
        int NUM_DOCS = AtLeast(1000);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: NUM_DOCS=" + NUM_DOCS);
        }

        string s1 = GetRandomTerm(null);
        string s2 = GetRandomTerm(s1);
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: s1=" + s1 + " s2=" + s2);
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
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.MergePolicy = NewLogMergePolicy();
        iwc.RAMBufferSizeMB = 16.0 + 16.0 * Random().NextDouble();
        iwc.MaxBufferedDocs = -1;
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, iwc);
        for (int idx = 0; idx < NUM_DOCS; idx++)
        {
            Document doc = new Document();
            string s = isS1[idx] ? s1 : s2;
            Field f = NewTextField("field", s, Field.Store.No);
            int count = TestUtil.NextInt(Random(), 1, 4);
            for (int ct = 0; ct < count; ct++)
            {
                doc.Add(f);
            }

            riw.AddDocument(doc);
        }

        r = riw.GetReader();
        riw.Dispose();
        AssertEquals(NUM_DOCS, r.NumDocs);
        AssertTrue(r.GetDocFreq(new Term("field", s1)) > 0);
        AssertTrue(r.GetDocFreq(new Term("field", s2)) > 0);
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

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter + " doS1=" + doS1);
            }

            PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "field", new BytesRef(term));
            int docID = -1;
            while (docID < DocIdSetIterator.NoMoreDocs)
            {
                int what = Random().NextInt(3);
                if (what == 0)
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: docID=" + docID + "; do next()");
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NoMoreDocs)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3)
                    {
                        if (Verbose)
                        {
                            JavaSystem.Out.Println("    check positions");
                        }

                        int freq = postings.Freq;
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

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: docID=" + docID + "; do advance(" + targetDocID + ")");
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NoMoreDocs)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3)
                    {
                        int freq = postings.Freq;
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
        DoTestLongPostingsNoPositions(IndexOptions.Docs);
        DoTestLongPostingsNoPositions(IndexOptions.DocsAndFreqs);
    }

    public virtual void DoTestLongPostingsNoPositions(IndexOptions options)
    {
        // Don't use _TestUtil.getTempDir so that we own the
        // randomness (ie same seed will point to same dir):
        Directory dir = NewFSDirectory(CreateTempDir("longpostings" + "." + Random().NextLong()));
        int NUM_DOCS = AtLeast(1000);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: NUM_DOCS=" + NUM_DOCS);
        }

        string s1 = GetRandomTerm(null);
        string s2 = GetRandomTerm(s1);
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: s1=" + s1 + " s2=" + s2);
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
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.OpenMode = OpenMode.Create;
            iwc.MergePolicy = NewLogMergePolicy();
            iwc.RAMBufferSizeMB = 16.0 + 16.0 * Random().NextDouble();
            iwc.MaxBufferedDocs = -1;
            RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, iwc);
            FieldType ft = new FieldType(TextField.TypeNotStored);
            ft.IndexOptions = options;
            for (int idx = 0; idx < NUM_DOCS; idx++)
            {
                Document doc = new Document();
                string s = isS1[idx] ? s1 : s2;
                Field f = NewField("field", s, ft);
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

        AssertEquals(NUM_DOCS, r.NumDocs);
        AssertTrue(r.GetDocFreq(new Term("field", s1)) > 0);
        AssertTrue(r.GetDocFreq(new Term("field", s2)) > 0);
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

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter + " doS1=" + doS1 + " term=" + term);
            }

            PostingsEnum docs;
            PostingsEnum postings;
            if (options == IndexOptions.Docs)
            {
                docs = TestUtil.Docs(Random(), r, "field", new BytesRef(term), null, PostingsEnum.None);
                postings = null;
            }
            else
            {
                docs = postings = TestUtil.Docs(Random(), r, "field", new BytesRef(term), null, PostingsEnum.Freqs);
                if (Asserts.Enabled && !(postings != null))
                    throw new InvalidOperationException("postings!=null");
            }

            if (Asserts.Enabled && !(docs != null))
                throw new InvalidOperationException("docs!=null");
            int docID = -1;
            while (docID < DocIdSetIterator.NoMoreDocs)
            {
                int what = Random().NextInt(3);
                if (what == 0)
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: docID=" + docID + "; do next()");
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NoMoreDocs)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3 && postings != null)
                    {
                        int freq = postings.Freq;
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

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: docID=" + docID + "; do advance(" + targetDocID + ")");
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
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  got docID=" + docID);
                    }

                    AssertEquals(expected, docID);
                    if (docID == DocIdSetIterator.NoMoreDocs)
                    {
                        break;
                    }

                    if (Random().NextInt(6) == 3 && postings != null)
                    {
                        int freq = postings.Freq;
                        AssertTrue("got invalid freq=" + freq, freq >= 1 && freq <= 4);
                    }
                }
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}
