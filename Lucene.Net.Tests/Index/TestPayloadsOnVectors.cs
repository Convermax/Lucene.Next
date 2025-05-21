using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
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
public class TestPayloadsOnVectors : LuceneTestCase
{
    /// <summary>
    /// some docs have payload att, some not
    /// </summary>
    public virtual void TestMixupDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorPayloads(true);
        customType.SetStoreTermVectorOffsets(Random().NextBoolean());
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("here we go"));
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", ts, customType);
        doc.Add(field);
        writer.AddDocument(doc);
        Token withPayload = new Token("withPayload", 0, 11);
        withPayload.SetPayload(new BytesRef("test"));
        ts = new CannedTokenStream(withPayload);
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        field.SetTokenStream(ts);
        writer.AddDocument(doc);
        ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("another"));
        field.SetTokenStream(ts);
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        Terms terms = reader.TermVectors().Get(1, "field");
        if (!(terms != null))
            Debug.Fail("terms!=null");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("withPayload")));
        PostingsEnum de = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, de.NextDoc());
        AssertEquals(0, de.NextPosition());
        AssertEquals(new BytesRef("test"), de.GetPayload());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// some field instances have payload att, some not
    /// </summary>
    public virtual void TestMixupMultiValued()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorPayloads(true);
        customType.SetStoreTermVectorOffsets(Random().NextBoolean());
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("here we go"));
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", ts, customType);
        doc.Add(field);
        Token withPayload = new Token("withPayload", 0, 11);
        withPayload.SetPayload(new BytesRef("test"));
        ts = new CannedTokenStream(withPayload);
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        Org.Apache.Lucene.Document.Field field2 = new Org.Apache.Lucene.Document.Field("field", ts, customType);
        doc.Add(field2);
        ts = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("nopayload"));
        Org.Apache.Lucene.Document.Field field3 = new Org.Apache.Lucene.Document.Field("field", ts, customType);
        doc.Add(field3);
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        Terms terms = reader.TermVectors().Get(0, "field");
        if (!(terms != null))
            Debug.Fail("terms!=null");
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertTrue(termsEnum.SeekExact(new BytesRef("withPayload")));
        PostingsEnum de = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, de.NextDoc());
        AssertEquals(3, de.NextPosition());
        AssertEquals(new BytesRef("test"), de.GetPayload());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPayloadsWithoutPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(false);
        customType.SetStoreTermVectorPayloads(true);
        customType.SetStoreTermVectorOffsets(Random().NextBoolean());
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "foo", customType));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            writer.AddDocument(doc);
        }));
        writer.Dispose();
        dir.Dispose();
    }
}