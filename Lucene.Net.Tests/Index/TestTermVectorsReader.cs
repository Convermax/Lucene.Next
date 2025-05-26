using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Codecs;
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
public class TestTermVectorsReader : LuceneTestCase
{
    // Must be lexicographically sorted, will do in setup, versus trying to maintain here
    private string[] testFields = new[]
    {
        "f1",
        "f2",
        "f3",
        "f4"
    };
    private bool[] testFieldsStorePos = new[]
    {
        true,
        false,
        true,
        false
    };
    private bool[] testFieldsStoreOff = new[]
    {
        true,
        false,
        false,
        true
    };
    private string[] testTerms = new[]
    {
        "this",
        "is",
        "a",
        "test"
    };
    private int[][] positions = new int[testTerms.length][];
    private Org.Apache.Lucene.Store.Directory dir;
    private SegmentCommitInfo seg;
    private FieldInfos fieldInfos = FieldInfos.EMPTY;
    private static int TERM_FREQ = 3;
    private class TestToken : IComparable<TestToken>
    {
        internal string text;
        internal int pos;
        internal int startOffset;
        internal int endOffset;
        public virtual int CompareTo(TestToken other)
        {
            return pos - other.pos;
        }
    }

    internal TestToken[] tokens = new TestToken[testTerms.length * TERM_FREQ];
    public override void SetUp()
    {
        base.SetUp();
        DummyArrays.Sort(testTerms);
        int tokenUpto = 0;
        Random rnd = Random();
        for (int i = 0; i < testTerms.Length; i++)
        {
            positions[i] = new int[TERM_FREQ];
            // first position must be 0
            for (int j = 0; j < TERM_FREQ; j++)
            {
                // positions are always sorted in increasing order
                positions[i][j] = (int)((j * 10 + rnd.NextDouble() * 10));
                TestToken token = tokens[tokenUpto++] = new TestToken();
                token.text = testTerms[i];
                token.pos = positions[i][j];
                token.startOffset = j * 10;
                token.endOffset = j * 10 + testTerms[i].Length();
            }
        }

        DummyArrays.Sort(tokens);
        dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MyAnalyzer()).SetMaxBufferedDocs(-1).SetMergePolicy(NewLogMergePolicy(false, 10)).SetUseCompoundFile(false));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        for (int i = 0; i < testFields.Length; i++)
        {
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            if (testFieldsStorePos[i] && testFieldsStoreOff[i])
            {
                customType.SetStoreTermVectors(true);
                customType.SetStoreTermVectorPositions(true);
                customType.SetStoreTermVectorOffsets(true);
            }
            else if (testFieldsStorePos[i] && !testFieldsStoreOff[i])
            {
                customType.SetStoreTermVectors(true);
                customType.SetStoreTermVectorPositions(true);
            }
            else if (!testFieldsStorePos[i] && testFieldsStoreOff[i])
            {
                customType.SetStoreTermVectors(true);
                customType.SetStoreTermVectorPositions(true);
                customType.SetStoreTermVectorOffsets(true);
            }
            else
            {
                customType.SetStoreTermVectors(true);
            }

            doc.Add(new Org.Apache.Lucene.Document.Field(testFields[i], "", customType));
        }

        // Create 5 documents for testing, they all have the same
        // terms
        for (int j = 0; j < 5; j++)
        {
            writer.AddDocument(doc);
        }

        writer.Commit();
        seg = writer.NewestSegment();
        writer.Dispose();
        fieldInfos = IndexWriter.ReadFieldInfos(seg);
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }

    private class MyTokenizer : Tokenizer
    {
        private int tokenUpto;
        private readonly CharTermAttribute termAtt;
        private readonly PositionIncrementAttribute posIncrAtt;
        private readonly OffsetAttribute offsetAtt;
        public MyTokenizer() : base()
        {
            termAtt = AddAttribute(typeof(CharTermAttribute));
            posIncrAtt = AddAttribute(typeof(PositionIncrementAttribute));
            offsetAtt = AddAttribute(typeof(OffsetAttribute));
        }

        public override bool IncrementToken()
        {
            if (tokenUpto >= this.pclass.tokens.length)
            {
                return false;
            }
            else
            {
                TestToken testToken = this.pclass.tokens[tokenUpto++];
                ClearAttributes();
                termAtt.Append(testToken.text);
                offsetAtt.SetOffset(testToken.startOffset, testToken.endOffset);
                if (tokenUpto > 1)
                {
                    posIncrAtt.SetPositionIncrement(testToken.pos - this.pclass.tokens[tokenUpto - 2].pos);
                }
                else
                {
                    posIncrAtt.SetPositionIncrement(testToken.pos + 1);
                }

                return true;
            }
        }

        public override void Reset()
        {
            base.Reset();
            this.tokenUpto = 0;
        }

        private readonly TestTermVectorsReader pclass;
    }

    private class MyAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MyTokenizer());
        }
    }

    public virtual void Test()
    {
        // Check to see the files were created properly in setup
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            SegmentReader sr = (SegmentReader)(ctx.Reader());
            AssertTrue(sr.GetFieldInfos().HasTermVectors());
        }

        reader.Dispose();
    }

    public virtual void TestReader()
    {
        TermVectorsReader reader = Codec.GetDefault().TermVectorsFormat().VectorsReader(dir, seg.info, fieldInfos, NewIOContext(Random()));
        for (int j = 0; j < 5; j++)
        {
            Terms vector = reader[j].Terms(testFields[0]);
            AssertNotNull(vector);
            AssertEquals(testTerms.Length, vector.Count);
            Org.Apache.Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
            for (int i = 0; i < testTerms.Length; i++)
            {
                BytesRef text = termsEnum.Next();
                AssertNotNull(text);
                string term = text.Utf8ToString();
                // System.out.println("Term: " + term);
                AssertEquals(testTerms[i], term);
            }

            AssertNull(termsEnum.Next());
        }

        reader.Dispose();
    }

    public virtual void TestDocsEnum()
    {
        TermVectorsReader reader = Codec.GetDefault().TermVectorsFormat().VectorsReader(dir, seg.info, fieldInfos, NewIOContext(Random()));
        for (int j = 0; j < 5; j++)
        {
            Terms vector = reader[j].Terms(testFields[0]);
            AssertNotNull(vector);
            AssertEquals(testTerms.Length, vector.Count);
            Org.Apache.Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
            PostingsEnum postingsEnum = null;
            for (int i = 0; i < testTerms.Length; i++)
            {
                BytesRef text = termsEnum.Next();
                AssertNotNull(text);
                string term = text.Utf8ToString();
                // System.out.println("Term: " + term);
                AssertEquals(testTerms[i], term);
                postingsEnum = TestUtil.Docs(Random(), termsEnum, postingsEnum, PostingsEnum.NONE);
                AssertNotNull(postingsEnum);
                int doc = postingsEnum.DocID();
                AssertEquals(-1, doc);
                AssertTrue(postingsEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postingsEnum.NextDoc());
            }

            AssertNull(termsEnum.Next());
        }

        reader.Dispose();
    }

    public virtual void TestPositionReader()
    {
        TermVectorsReader reader = Codec.GetDefault().TermVectorsFormat().VectorsReader(dir, seg.info, fieldInfos, NewIOContext(Random()));
        Terms vector = reader[0].Terms(testFields[0]);
        AssertNotNull(vector);
        AssertEquals(testTerms.Length, vector.Count);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
        PostingsEnum dpEnum = null;
        for (int i = 0; i < testTerms.Length; i++)
        {
            BytesRef text = termsEnum.Next();
            AssertNotNull(text);
            string term = text.Utf8ToString();
            // System.out.println("Term: " + term);
            AssertEquals(testTerms[i], term);
            dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
            AssertNotNull(dpEnum);
            int doc = dpEnum.DocID();
            AssertEquals(-1, doc);
            AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertEquals(dpEnum.Freq(), positions[i].Length);
            for (int j = 0; j < positions[i].Length; j++)
            {
                AssertEquals(positions[i][j], dpEnum.NextPosition());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
            dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
            doc = dpEnum.DocID();
            AssertEquals(-1, doc);
            AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertNotNull(dpEnum);
            AssertEquals(dpEnum.Freq(), positions[i].Length);
            for (int j = 0; j < positions[i].Length; j++)
            {
                AssertEquals(positions[i][j], dpEnum.NextPosition());
                AssertEquals(j * 10, dpEnum.StartOffset());
                AssertEquals(j * 10 + testTerms[i].Length(), dpEnum.EndOffset());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        }

        // no pos, no offset
        Terms freqVector = reader[0].Terms(testFields[1]);
        AssertNotNull(freqVector);
        AssertEquals(testTerms.Length, freqVector.Count);
        termsEnum = freqVector.GetEnumerator();
        AssertNotNull(termsEnum);
        for (int i = 0; i < testTerms.Length; i++)
        {
            BytesRef text = termsEnum.Next();
            AssertNotNull(text);
            string term = text.Utf8ToString();
            // System.out.println("Term: " + term);
            AssertEquals(testTerms[i], term);
            AssertNotNull(termsEnum.Postings(null));
            AssertNotNull(termsEnum.Postings(null, PostingsEnum.ALL));
        }

        reader.Dispose();
    }

    public virtual void TestOffsetReader()
    {
        TermVectorsReader reader = Codec.GetDefault().TermVectorsFormat().VectorsReader(dir, seg.info, fieldInfos, NewIOContext(Random()));
        Terms vector = reader[0].Terms(testFields[0]);
        AssertNotNull(vector);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
        AssertNotNull(termsEnum);
        AssertEquals(testTerms.Length, vector.Count);
        PostingsEnum dpEnum = null;
        for (int i = 0; i < testTerms.Length; i++)
        {
            BytesRef text = termsEnum.Next();
            AssertNotNull(text);
            string term = text.Utf8ToString();
            AssertEquals(testTerms[i], term);
            dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
            AssertNotNull(dpEnum);
            AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertEquals(dpEnum.Freq(), positions[i].Length);
            for (int j = 0; j < positions[i].Length; j++)
            {
                AssertEquals(positions[i][j], dpEnum.NextPosition());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
            dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
            AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertNotNull(dpEnum);
            AssertEquals(dpEnum.Freq(), positions[i].Length);
            for (int j = 0; j < positions[i].Length; j++)
            {
                AssertEquals(positions[i][j], dpEnum.NextPosition());
                AssertEquals(j * 10, dpEnum.StartOffset());
                AssertEquals(j * 10 + testTerms[i].Length(), dpEnum.EndOffset());
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        }

        reader.Dispose();
    }

    public virtual void TestIllegalPayloadsWithoutPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPayloads(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot index term vector payloads without term vector positions (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalOffsetsWithoutVectors()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(false);
        ft.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot index term vector offsets when term vectors are not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalPositionsWithoutVectors()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(false);
        ft.SetStoreTermVectorPositions(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot index term vector positions when term vectors are not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalVectorPayloadsWithoutVectors()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(false);
        ft.SetStoreTermVectorPayloads(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot index term vector payloads when term vectors are not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalVectorsWithoutIndexed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(StoredField.TYPE);
        ft.SetStoreTermVectors(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot store term vectors for a field that is not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalVectorPositionsWithoutIndexed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(StoredField.TYPE);
        ft.SetStoreTermVectorPositions(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot store term vector positions for a field that is not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalVectorOffsetsWithoutIndexed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(StoredField.TYPE);
        ft.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot store term vector offsets for a field that is not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalVectorPayloadsWithoutIndexed()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer a = new MockAnalyzer(Random());
        a.SetEnableChecks(false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        FieldType ft = new FieldType(StoredField.TYPE);
        ft.SetStoreTermVectorPayloads(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("cannot store term vector payloads for a field that is not indexed (field=\"field\")", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }
}