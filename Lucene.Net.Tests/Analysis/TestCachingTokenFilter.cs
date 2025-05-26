using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Analysis;
public class TestCachingTokenFilter : BaseTokenStreamTestCase
{
    private string[] tokens = new string[]
    {
        "term1",
        "term2",
        "term3",
        "term2"
    };
    public virtual void TestCaching()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        AtomicInt32 resetCount = new AtomicInt32(0);
        TokenStream stream = new AnonymousTokenStream(this, resetCount);
        stream = new CachingTokenFilter(stream);
        doc.Add(new TextField("preanalyzed", stream));
        // 1) we consume all tokens twice before we add the doc to the index
        AssertFalse(((CachingTokenFilter)(stream)).IsCached());
        stream.Reset();
        AssertFalse(((CachingTokenFilter)(stream)).IsCached());
        CheckTokens(stream);
        stream.Reset();
        CheckTokens(stream);
        AssertTrue(((CachingTokenFilter)(stream)).IsCached());
        // 2) now add the document to the index and verify if all tokens are indexed
        //    don't reset the stream here, the DocumentWriter should do that implicitly
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        PostingsEnum termPositions = MultiTerms.GetTermPostingsEnum(reader, "preanalyzed", new BytesRef("term1"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, termPositions.Freq());
        AssertEquals(0, termPositions.NextPosition());
        termPositions = MultiTerms.GetTermPostingsEnum(reader, "preanalyzed", new BytesRef("term2"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(2, termPositions.Freq());
        AssertEquals(1, termPositions.NextPosition());
        AssertEquals(3, termPositions.NextPosition());
        termPositions = MultiTerms.GetTermPostingsEnum(reader, "preanalyzed", new BytesRef("term3"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, termPositions.Freq());
        AssertEquals(2, termPositions.NextPosition());
        reader.Dispose();
        writer.Dispose();
        // 3) reset stream and consume tokens again
        stream.Reset();
        CheckTokens(stream);
        AssertEquals(1, resetCount.Get());
        dir.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        private int index = 0;
        private CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
        public override void Reset()
        {
            base.Reset();
            resetCount.IncrementAndGet();
        }

        public override bool IncrementToken()
        {
            if (index == this.pclass.tokens.length)
            {
                return false;
            }
            else
            {
                ClearAttributes();
                termAtt.Append(this.pclass.tokens[index++]);
                offsetAtt.SetOffset(0, 0);
                return true;
            }
        }

        private readonly TestCachingTokenFilter pclass;
        private readonly AtomicInt32 resetCount;
        public AnonymousTokenStream(TestCachingTokenFilter pclass, AtomicInt32 resetCount)
        {
            this.pclass = pclass;
            this.resetCount = resetCount;
        }
    }

    public virtual void TestDoubleResetFails()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        TokenStream input = analyzer.TokenStream("field", "abc");
        CachingTokenFilter buffer = new CachingTokenFilter(input);
        // ok
        buffer.Reset();
        InvalidOperationException e = ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            // bad (this used to work which we don't want)
            buffer.Reset();
        }));
        AssertEquals("double reset()", e.GetMessage());
    }

    private void CheckTokens(TokenStream stream)
    {
        int count = 0;
        CharTermAttribute termAtt = stream.GetAttribute(typeof(CharTermAttribute));
        while (stream.IncrementToken())
        {
            AssertTrue(count < tokens.Length);
            AssertEquals(tokens[count], termAtt.ToString());
            count++;
        }

        AssertEquals(tokens.Length, count);
    }
}