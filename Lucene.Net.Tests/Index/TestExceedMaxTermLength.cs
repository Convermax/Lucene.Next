using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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
public class TestExceedMaxTermLength : LuceneTestCase
{
    private static readonly int minTestTermLength = IndexWriter.MAX_TERM_LENGTH + 1;
    private static readonly int maxTestTermLength = IndexWriter.MAX_TERM_LENGTH * 2;
    internal Lucene.Store.Directory dir = null;
    [Before]
    public virtual void CreateDir()
    {
        dir = NewDirectory();
    }

    [After]
    public virtual void DestroyDir()
    {
        dir.Dispose();
        dir = null;
    }

    public virtual void TestTokenStream()
    {
        MockAnalyzer mockAnalyzer = new MockAnalyzer(Random());
        mockAnalyzer.SetMaxTokenLength(int.MaxValue);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(Random(), mockAnalyzer));
        try
        {
            FieldType ft = new FieldType();
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            ft.SetStored(Random().NextBoolean());
            ft.Freeze();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                // totally ok short field value
                doc.Add(new Lucene.Document.Field(TestUtil.RandomSimpleString(Random(), 1, 10), TestUtil.RandomSimpleString(Random(), 1, 10), ft));
            }

            // problematic field
            string name = TestUtil.RandomSimpleString(Random(), 1, 50);
            string value = TestUtil.RandomSimpleString(Random(), minTestTermLength, maxTestTermLength);
            Lucene.Document.Field f = new Lucene.Document.Field(name, value, ft);
            if (Random().NextBoolean())
            {
                // totally ok short field value
                doc.Add(new Lucene.Document.Field(TestUtil.RandomSimpleString(Random(), 1, 10), TestUtil.RandomSimpleString(Random(), 1, 10), ft));
            }

            doc.Add(f);
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                w.AddDocument(doc);
            }));
            string maxLengthMsg = Convert.ToString(IndexWriter.MAX_TERM_LENGTH);
            string msg = expected.GetMessage();
            AssertTrue("IllegalArgumentException didn't mention 'immense term': " + msg, msg.Contains("immense term"));
            AssertTrue("IllegalArgumentException didn't mention max length (" + maxLengthMsg + "): " + msg, msg.Contains(maxLengthMsg));
            AssertTrue("IllegalArgumentException didn't mention field name (" + name + "): " + msg, msg.Contains(name));
            AssertTrue("IllegalArgumentException didn't mention original message: " + msg, msg.Contains("bytes can be at most") && msg.Contains("in length; got"));
        }
        finally
        {
            w.Dispose();
        }
    }

    public virtual void TestBinaryValue()
    {
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        try
        {
            FieldType ft = new FieldType();
            ft.SetIndexOptions(RandomPicks.RandomFrom(Random(), DummyArrays.AsList(IndexOptions.DOCS, IndexOptions.DOCS_AND_FREQS)));
            ft.SetStored(Random().NextBoolean());
            ft.SetTokenized(false);
            ft.Freeze();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                // totally ok short field value
                doc.Add(new Lucene.Document.Field(TestUtil.RandomSimpleString(Random(), 1, 10), TestUtil.RandomBinaryTerm(Random(), 10), ft));
            }

            // problematic field
            string name = TestUtil.RandomSimpleString(Random(), 1, 50);
            BytesRef value = TestUtil.RandomBinaryTerm(Random(), TestUtil.NextInt(Random(), minTestTermLength, maxTestTermLength));
            Lucene.Document.Field f = new Lucene.Document.Field(name, value, ft);
            if (Random().NextBoolean())
            {
                // totally ok short field value
                doc.Add(new Lucene.Document.Field(TestUtil.RandomSimpleString(Random(), 1, 10), TestUtil.RandomBinaryTerm(Random(), 10), ft));
            }

            doc.Add(f);
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                w.AddDocument(doc);
            }));
            string maxLengthMsg = Convert.ToString(IndexWriter.MAX_TERM_LENGTH);
            string msg = expected.GetMessage();
            AssertTrue("IllegalArgumentException didn't mention 'immense term': " + msg, msg.Contains("immense term"));
            AssertTrue("IllegalArgumentException didn't mention max length (" + maxLengthMsg + "): " + msg, msg.Contains(maxLengthMsg));
            AssertTrue("IllegalArgumentException didn't mention field name (" + name + "): " + msg, msg.Contains(name));
            AssertTrue("IllegalArgumentException didn't mention original message: " + msg, msg.Contains("bytes can be at most") && msg.Contains("in length; got"));
        }
        finally
        {
            w.Dispose();
        }
    }
}