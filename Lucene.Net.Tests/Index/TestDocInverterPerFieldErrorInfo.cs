using Lucene.Analysis;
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
public class TestDocInverterPerFieldErrorInfo : LuceneTestCase
{
    private static readonly FieldType storedTextType = new FieldType(TextField.TYPE_NOT_STORED);
    private class BadNews : Exception
    {
        public BadNews(string message) : base(message)
        {
        }
    }

    private class ThrowingAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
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
            public AnonymousTokenFilter(TokenStream input) : base(input)
            {
            }

            public override bool IncrementToken()
            {
                throw new BadNews("Something is icky.");
            }
        }
    }

    public virtual void TestInfoStreamGetsFieldName()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer;
        Lucene.Index.IndexWriterConfig c = new Lucene.Index.IndexWriterConfig(new ThrowingAnalyzer());
        System.IO.MemoryStream infoBytes = new System.IO.MemoryStream();
        System.IO.StreamWriter infoPrintStream = new System.IO.StreamWriter(infoBytes, Encoding.UTF8);
        infoPrintStream.AutoFlush = true;
        PrintStreamInfoStream printStreamInfoStream = new PrintStreamInfoStream(infoPrintStream);
        c.SetInfoStream(printStreamInfoStream);
        writer = new Lucene.Index.IndexWriter(dir, c);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewField("distinctiveFieldName", "aaa ", storedTextType));
        ExpectThrows<BadNews>(typeof(BadNews), (() => writer.AddDocument(doc)));
        infoPrintStream.Flush();
        string infoStream = infoBytes.ToString(Encoding.UTF8);
        AssertTrue(infoStream.Contains("distinctiveFieldName"));
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoExtraNoise()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer;
        Lucene.Index.IndexWriterConfig c = new Lucene.Index.IndexWriterConfig(new ThrowingAnalyzer());
        System.IO.MemoryStream infoBytes = new System.IO.MemoryStream();
        System.IO.StreamWriter infoPrintStream = new System.IO.StreamWriter(infoBytes, Encoding.UTF8);
        infoPrintStream.AutoFlush = true;
        PrintStreamInfoStream printStreamInfoStream = new PrintStreamInfoStream(infoPrintStream);
        c.SetInfoStream(printStreamInfoStream);
        writer = new Lucene.Index.IndexWriter(dir, c);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewField("boringFieldName", "aaa ", storedTextType));
        // should not throw BadNews
        writer.AddDocument(doc);
        infoPrintStream.Flush();
        string infoStream = infoBytes.ToString(Encoding.UTF8);
        AssertFalse(infoStream.Contains("boringFieldName"));
        writer.Dispose();
        dir.Dispose();
    }
}