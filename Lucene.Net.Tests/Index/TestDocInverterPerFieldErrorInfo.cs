using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestDocInverterPerFieldErrorInfo : LuceneTestCase
{
    private static readonly FieldType storedTextType = new FieldType(TextField.TYPE_NOT_STORED);
    private class BadNews : Exception
    {
        private BadNews(string message) : base(message)
        {
        }
    }

    private class ThrowingAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            if (fieldName.Equals("distinctiveFieldName"))
            {
                TokenFilter tosser = new AnonymousTokenFilter(tokenizer);
                return new TokenStreamComponents(tokenizer, tosser);
            }
            else
            {
                return new TokenStreamComponents(tokenizer);
            }
        }

        private sealed class AnonymousTokenFilter : TokenFilter
        {
            public override bool IncrementToken()
            {
                throw new BadNews("Something is icky.");
            }
        }
    }

    public virtual void TestInfoStreamGetsFieldName()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer;
        Org.Apache.Lucene.Index.IndexWriterConfig c = new Org.Apache.Lucene.Index.IndexWriterConfig(new ThrowingAnalyzer());
        System.IO.MemoryStream infoBytes = new System.IO.MemoryStream();
        System.IO.Stream infoPrintStream = new System.IO.Stream(infoBytes, true, UTF_8);
        PrintStreamInfoStream printStreamInfoStream = new PrintStreamInfoStream(infoPrintStream);
        c.SetInfoStream(printStreamInfoStream);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, c);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("distinctiveFieldName", "aaa ", storedTextType));
        ExpectThrows(typeof(BadNews), (() => writer.AddDocument(doc)));
        infoPrintStream.Flush();
        string infoStream = infoBytes.ToString(UTF_8);
        AssertTrue(infoStream.Contains("distinctiveFieldName"));
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoExtraNoise()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer;
        Org.Apache.Lucene.Index.IndexWriterConfig c = new Org.Apache.Lucene.Index.IndexWriterConfig(new ThrowingAnalyzer());
        System.IO.MemoryStream infoBytes = new System.IO.MemoryStream();
        System.IO.Stream infoPrintStream = new System.IO.Stream(infoBytes, true, UTF_8);
        PrintStreamInfoStream printStreamInfoStream = new PrintStreamInfoStream(infoPrintStream);
        c.SetInfoStream(printStreamInfoStream);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, c);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewField("boringFieldName", "aaa ", storedTextType));
        // should not throw BadNews
        writer.AddDocument(doc);
        infoPrintStream.Flush();
        string infoStream = infoBytes.ToString(UTF_8);
        AssertFalse(infoStream.Contains("boringFieldName"));
        writer.Dispose();
        dir.Dispose();
    }
}