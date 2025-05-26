using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Index;
public class TestPostingsOffsets : LuceneTestCase
{
    internal Org.Apache.Lucene.Index.IndexWriterConfig iwc;
    public override void SetUp()
    {
        base.SetUp();
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
    }

    public virtual void TestBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        if (Random().NextBoolean())
        {
            ft.SetStoreTermVectors(true);
            ft.SetStoreTermVectorPositions(Random().NextBoolean());
            ft.SetStoreTermVectorOffsets(Random().NextBoolean());
        }

        Token[] tokens = new Token[]
        {
            MakeToken("a", 1, 0, 6),
            MakeToken("b", 1, 8, 9),
            MakeToken("a", 1, 9, 17),
            MakeToken("c", 1, 19, 50)
        };
        doc.Add(new Org.Apache.Lucene.Document.Field("content", new CannedTokenStream(tokens), ft));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        PostingsEnum dp = MultiTerms.GetTermPostingsEnum(r, "content", new BytesRef("a"));
        AssertNotNull(dp);
        AssertEquals(0, dp.NextDoc());
        AssertEquals(2, dp.Freq());
        AssertEquals(0, dp.NextPosition());
        AssertEquals(0, dp.StartOffset());
        AssertEquals(6, dp.EndOffset());
        AssertEquals(2, dp.NextPosition());
        AssertEquals(9, dp.StartOffset());
        AssertEquals(17, dp.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dp.NextDoc());
        dp = MultiTerms.GetTermPostingsEnum(r, "content", new BytesRef("b"));
        AssertNotNull(dp);
        AssertEquals(0, dp.NextDoc());
        AssertEquals(1, dp.Freq());
        AssertEquals(1, dp.NextPosition());
        AssertEquals(8, dp.StartOffset());
        AssertEquals(9, dp.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dp.NextDoc());
        dp = MultiTerms.GetTermPostingsEnum(r, "content", new BytesRef("c"));
        AssertNotNull(dp);
        AssertEquals(0, dp.NextDoc());
        AssertEquals(1, dp.Freq());
        AssertEquals(3, dp.NextPosition());
        AssertEquals(19, dp.StartOffset());
        AssertEquals(50, dp.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dp.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestSkipping()
    {
        DoTestNumbers(false);
    }

    public virtual void TestPayloads()
    {
        DoTestNumbers(true);
    }

    public virtual void DoTestNumbers(bool withPayloads)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = withPayloads ? new MockPayloadAnalyzer() : new MockAnalyzer(Random());
        iwc = NewIndexWriterConfig(analyzer);
        // will rely on docids a bit for skipping
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        if (Random().NextBoolean())
        {
            ft.SetStoreTermVectors(true);
            ft.SetStoreTermVectorOffsets(Random().NextBoolean());
            ft.SetStoreTermVectorPositions(Random().NextBoolean());
        }

        int numDocs = AtLeast(500);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new Org.Apache.Lucene.Document.Field("numbers", English.IntToEnglish(i), ft));
            doc.Add(new Org.Apache.Lucene.Document.Field("oddeven", (i % 2) == 0 ? "even" : "odd", ft));
            doc.Add(new StringField("id", "" + i, Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        string[] terms = new[]
        {
            "one",
            "two",
            "three",
            "four",
            "five",
            "six",
            "seven",
            "eight",
            "nine",
            "ten",
            "hundred"
        };
        foreach (string term in terms)
        {
            PostingsEnum dp = MultiTerms.GetTermPostingsEnum(reader, "numbers", new BytesRef(term));
            StoredFields storedFields = reader.StoredFields();
            int doc;
            while ((doc = dp.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                string storedNumbers = storedFields.Document(doc)["numbers"];
                int freq = dp.Freq();
                for (int i = 0; i < freq; i++)
                {
                    dp.NextPosition();
                    int start = dp.StartOffset();
                    if (!(start >= 0))
                        Debug.Fail("start>=0");
                    int end = dp.EndOffset();
                    if (!(end >= 0 && end >= start))
                        Debug.Fail("end>=0&&end>=start");
                    // check that the offsets correspond to the term in the src text
                    AssertTrue(storedNumbers.Substring(start, end).Equals(term));
                    if (withPayloads)
                    {
                        // check that we have a payload and it starts with "pos"
                        AssertNotNull(dp.GetPayload());
                        BytesRef payload = dp.GetPayload();
                        AssertTrue(payload.Utf8ToString().StartsWith("pos:"));
                    } // note: withPayloads=false doesnt necessarily mean we dont have them from MockAnalyzer!
                }
            }
        }

        // check we can skip correctly
        int numSkippingTests = AtLeast(50);
        for (int j = 0; j < numSkippingTests; j++)
        {
            int num = TestUtil.NextInt(Random(), 100, Math.Min(numDocs - 1, 999));
            PostingsEnum dp = MultiTerms.GetTermPostingsEnum(reader, "numbers", new BytesRef("hundred"));
            StoredFields storedFields = reader.StoredFields();
            int doc = dp.Advance(num);
            AssertEquals(num, doc);
            int freq = dp.Freq();
            for (int i = 0; i < freq; i++)
            {
                string storedNumbers = storedFields.Document(doc)["numbers"];
                dp.NextPosition();
                int start = dp.StartOffset();
                if (!(start >= 0))
                    Debug.Fail("start>=0");
                int end = dp.EndOffset();
                if (!(end >= 0 && end >= start))
                    Debug.Fail("end>=0&&end>=start");
                // check that the offsets correspond to the term in the src text
                AssertTrue(storedNumbers.Substring(start, end).Equals("hundred"));
                if (withPayloads)
                {
                    // check that we have a payload and it starts with "pos"
                    AssertNotNull(dp.GetPayload());
                    BytesRef payload = dp.GetPayload();
                    AssertTrue(payload.Utf8ToString().StartsWith("pos:"));
                } // note: withPayloads=false doesnt necessarily mean we dont have them from MockAnalyzer!
            }
        }

        for (int i = 0; i < numDocs; i++)
        {
            PostingsEnum dp = MultiTerms.GetTermPostingsEnum(reader, "id", new BytesRef("" + i), 0);
            AssertEquals(i, dp.NextDoc());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dp.NextDoc());
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        // token -> docID -> tokens
        Dictionary<string, Dictionary<int, IList<Token>>> actualTokens = new Dictionary();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = AtLeast(20);
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        // TODO: randomize what IndexOptions we use; also test
        // changing this up in one IW buffered segment...:
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        if (Random().NextBoolean())
        {
            ft.SetStoreTermVectors(true);
            ft.SetStoreTermVectorOffsets(Random().NextBoolean());
            ft.SetStoreTermVectorPositions(Random().NextBoolean());
        }

        for (int docCount = 0; docCount < numDocs; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("id", docCount));
            IList<Token> tokens = new List();
            int numTokens = AtLeast(100);
            // final int numTokens = atLeast(20);
            int pos = -1;
            int offset = 0;
            // System.out.println("doc id=" + docCount);
            for (int tokenCount = 0; tokenCount < numTokens; tokenCount++)
            {
                string text;
                if (Random().NextBoolean())
                {
                    text = "a";
                }
                else if (Random().NextBoolean())
                {
                    text = "b";
                }
                else if (Random().NextBoolean())
                {
                    text = "c";
                }
                else
                {
                    text = "d";
                }

                int posIncr = Random().NextBoolean() ? 1 : Random().NextInt(5);
                if (tokenCount == 0 && posIncr == 0)
                {
                    posIncr = 1;
                }

                int offIncr = Random().NextBoolean() ? 0 : Random().NextInt(5);
                int tokenOffset = Random().NextInt(5);
                Token token = MakeToken(text, posIncr, offset + offIncr, offset + offIncr + tokenOffset);
                if (!actualTokens.ContainsKey(text))
                {
                    actualTokens.Put(text, new Dictionary<int, IList<Token>>());
                }

                Dictionary<int, IList<Token>> postingsByDoc = actualTokens[text];
                if (!postingsByDoc.ContainsKey(docCount))
                {
                    postingsByDoc.Put(docCount, new List<Token>());
                }

                postingsByDoc[docCount].Add(token);
                tokens.Add(token);
                pos += posIncr;
                // stuff abs position into type:
                token.SetType("" + pos);
                offset += offIncr + tokenOffset; // System.out.println("  " + token + " posIncr=" + token.getPositionIncrement() + " pos=" +
            // pos + " off=" + token.startOffset() + "/" + token.endOffset() + " (freq=" +
            // postingsByDoc.get(docCount).size() + ")");
            }

            doc.Add(new Org.Apache.Lucene.Document.Field("content", new CannedTokenStream(tokens.ToArray(new Token[tokens.Count])), ft));
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        string[] terms = new string[]
        {
            "a",
            "b",
            "c",
            "d"
        };
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            // TODO: improve this
            LeafReader sub = ctx.Reader();
            // System.out.println("\nsub=" + sub);
            Org.Apache.Lucene.Index.TermsEnum termsEnum = sub.Terms("content").GetEnumerator();
            PostingsEnum docs = null;
            PostingsEnum docsAndPositions = null;
            PostingsEnum docsAndPositionsAndOffsets = null;
            int[] docIDToID = new int[sub.MaxDoc()];
            NumericDocValues values = DocValues.GetNumeric(sub, "id");
            for (int i = 0; i < sub.MaxDoc(); i++)
            {
                AssertEquals(i, values.NextDoc());
                docIDToID[i] = (int)(values.LongValue());
            }

            foreach (string term in terms)
            {
                // System.out.println("  term=" + term);
                if (termsEnum.SeekExact(new BytesRef(term)))
                {
                    docs = termsEnum.Postings(docs);
                    AssertNotNull(docs);
                    int doc;
                    // System.out.println("    doc/freq");
                    while ((doc = docs.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        IList<Token> expected = actualTokens[term][docIDToID[doc]];
                        // System.out.println("      doc=" + docIDToID[doc] + " docID=" + doc + " " +
                        // expected.size() + " freq");
                        AssertNotNull(expected);
                        AssertEquals(expected.Count, docs.Freq());
                    }

                    // explicitly exclude offsets here
                    docsAndPositions = termsEnum.Postings(docsAndPositions, PostingsEnum.ALL);
                    AssertNotNull(docsAndPositions);
                    // System.out.println("    doc/freq/pos");
                    while ((doc = docsAndPositions.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        IList<Token> expected = actualTokens[term][docIDToID[doc]];
                        // System.out.println("      doc=" + docIDToID[doc] + " " + expected.size() + " freq");
                        AssertNotNull(expected);
                        AssertEquals(expected.Count, docsAndPositions.Freq());
                        foreach (Token token in expected)
                        {
                            int pos = int.Parse(token.Type());
                            // System.out.println("        pos=" + pos);
                            AssertEquals(pos, docsAndPositions.NextPosition());
                        }
                    }

                    docsAndPositionsAndOffsets = termsEnum.Postings(docsAndPositions, PostingsEnum.ALL);
                    AssertNotNull(docsAndPositionsAndOffsets);
                    // System.out.println("    doc/freq/pos/offs");
                    while ((doc = docsAndPositionsAndOffsets.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        IList<Token> expected = actualTokens[term][docIDToID[doc]];
                        // System.out.println("      doc=" + docIDToID[doc] + " " + expected.size() + " freq");
                        AssertNotNull(expected);
                        AssertEquals(expected.Count, docsAndPositionsAndOffsets.Freq());
                        foreach (Token token in expected)
                        {
                            int pos = int.Parse(token.Type());
                            // System.out.println("        pos=" + pos);
                            AssertEquals(pos, docsAndPositionsAndOffsets.NextPosition());
                            AssertEquals(token.StartOffset(), docsAndPositionsAndOffsets.StartOffset());
                            AssertEquals(token.EndOffset(), docsAndPositionsAndOffsets.EndOffset());
                        }
                    }
                }
            } // TODO: test advance:
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddFieldTwice()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType3 = new FieldType(TextField.TYPE_STORED);
        customType3.SetStoreTermVectors(true);
        customType3.SetStoreTermVectorPositions(true);
        customType3.SetStoreTermVectorOffsets(true);
        customType3.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        doc.Add(new Org.Apache.Lucene.Document.Field("content3", "here is more content with aaa aaa aaa", customType3));
        doc.Add(new Org.Apache.Lucene.Document.Field("content3", "here is more content with aaa aaa aaa", customType3));
        iw.AddDocument(doc);
        iw.Dispose();
        // checkindex
        dir.Dispose();
    }

    // NOTE: the next two tests aren't that good as we need an EvilToken...
    public virtual void TestNegativeOffsets()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            CheckTokens(new Token[] { MakeToken("foo", 1, -1, -1) });
        }));
    }

    public virtual void TestIllegalOffsets()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            CheckTokens(new Token[] { MakeToken("foo", 1, 1, 0) });
        }));
    }

    public virtual void TestIllegalOffsetsAcrossFieldInstances()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            CheckTokens(new Token[] { MakeToken("use", 1, 150, 160) }, new Token[] { MakeToken("use", 1, 50, 60) });
        }));
    }

    public virtual void TestBackwardsOffsets()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            CheckTokens(new Token[] { MakeToken("foo", 1, 0, 3), MakeToken("foo", 1, 4, 7), MakeToken("foo", 0, 3, 6) });
        }));
    }

    public virtual void TestStackedTokens()
    {
        CheckTokens(new Token[] { MakeToken("foo", 1, 0, 3), MakeToken("foo", 0, 0, 3), MakeToken("foo", 0, 0, 3) });
    }

    public virtual void TestCrazyOffsetGap()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer));
        // add good document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar", ft));
            doc.Add(new Org.Apache.Lucene.Document.Field("foo", "bar", ft));
            iw.AddDocument(doc);
        }));
        iw.Commit();
        iw.Dispose();
        // make sure we see our good doc
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.KEYWORD, false));
        }

        public override int GetOffsetGap(string fieldName)
        {
            return -10;
        }
    }

    public virtual void TestLegalbutVeryLargeOffsets()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Token t1 = new Token("foo", 0, int.MaxValue - 500);
        if (Random().NextBoolean())
        {
            t1.SetPayload(new BytesRef("test"));
        }

        Token t2 = new Token("foo", int.MaxValue - 500, int.MaxValue);
        TokenStream tokenStream = new CannedTokenStream(new Token[] { t1, t2 });
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        // store some term vectors for the checkindex cross-check
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(true);
        ft.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("foo", tokenStream, ft);
        doc.Add(field);
        iw.AddDocument(doc);
        iw.Dispose();
        dir.Dispose();
    }

    private void CheckTokens(Token[] field1, Token[] field2)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, iwc);
        bool success = false;
        try
        {
            FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            // store some term vectors for the checkindex cross-check
            ft.SetStoreTermVectors(true);
            ft.SetStoreTermVectorPositions(true);
            ft.SetStoreTermVectorOffsets(true);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new Org.Apache.Lucene.Document.Field("body", new CannedTokenStream(field1), ft));
            doc.Add(new Org.Apache.Lucene.Document.Field("body", new CannedTokenStream(field2), ft));
            riw.AddDocument(doc);
            riw.Dispose();
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(dir);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(riw, dir);
            }
        }
    }

    private void CheckTokens(Token[] tokens)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, iwc);
        bool success = false;
        try
        {
            FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            // store some term vectors for the checkindex cross-check
            ft.SetStoreTermVectors(true);
            ft.SetStoreTermVectorPositions(true);
            ft.SetStoreTermVectorOffsets(true);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new Org.Apache.Lucene.Document.Field("body", new CannedTokenStream(tokens), ft));
            riw.AddDocument(doc);
            riw.Dispose();
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(dir);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(riw, dir);
            }
        }
    }

    private Token MakeToken(string text, int posIncr, int startOffset, int endOffset)
    {
        Token t = new Token();
        t.Append(text);
        t.SetPositionIncrement(posIncr);
        t.SetOffset(startOffset, endOffset);
        return t;
    }
}