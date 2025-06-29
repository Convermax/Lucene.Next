using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Analysis.Sinks;
public class TestTeeSinkTokenFilter : BaseTokenStreamTestCase
{
    protected StringBuilder buffer1;
    protected StringBuilder buffer2;
    protected string[] tokens1;
    protected string[] tokens2;
    public override void SetUp()
    {
        base.SetUp();
        tokens1 = new string[]
        {
            "The",
            "quick",
            "Burgundy",
            "Fox",
            "jumped",
            "over",
            "the",
            "lazy",
            "Red",
            "Dogs"
        };
        tokens2 = new string[]
        {
            "The",
            "Lazy",
            "Dogs",
            "should",
            "stay",
            "on",
            "the",
            "porch"
        };
        buffer1 = new StringBuilder();
        for (int i = 0; i < tokens1.Length; i++)
        {
            buffer1.Append(tokens1[i]).Append(' ');
        }

        buffer2 = new StringBuilder();
        for (int i = 0; i < tokens2.Length; i++)
        {
            buffer2.Append(tokens2[i]).Append(' ');
        }
    }

    // LUCENE-1448
    // TODO: instead of testing it this way, we can test
    // with BaseTokenStreamTestCase now...
    public virtual void TestEndOffsetPositionWithTeeSinkTokenFilter()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        TokenStream tokenStream = analyzer.TokenStream("field", "abcd   ");
        TeeSinkTokenFilter tee = new TeeSinkTokenFilter(tokenStream);
        TokenStream sink = tee.NewSinkTokenStream();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorOffsets(true);
        ft.SetStoreTermVectorPositions(true);
        Lucene.Document.Field f1 = new Lucene.Document.Field("field", tee, ft);
        Lucene.Document.Field f2 = new Lucene.Document.Field("field", sink, ft);
        doc.Add(f1);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Terms vector = r.TermVectors()[0].Terms("field");
        AssertEquals(1, vector.Size());
        Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
        termsEnum.Next();
        AssertEquals(2, termsEnum.TotalTermFreq());
        PostingsEnum positions = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertTrue(positions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(2, positions.Freq());
        positions.NextPosition();
        AssertEquals(0, positions.StartOffset());
        AssertEquals(4, positions.EndOffset());
        positions.NextPosition();
        AssertEquals(8, positions.StartOffset());
        AssertEquals(12, positions.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, positions.NextDoc());
        r.Dispose();
        dir.Dispose();
        analyzer.Dispose();
    }

    public virtual void TestGeneral()
    {
        TeeSinkTokenFilter source = new TeeSinkTokenFilter(WhitespaceMockTokenizer(buffer1.ToString()));
        TokenStream sink = source.NewSinkTokenStream();
        source.AddAttribute<CheckClearAttributesAttribute>(typeof(CheckClearAttributesAttribute));
        sink.AddAttribute<CheckClearAttributesAttribute>(typeof(CheckClearAttributesAttribute));
        AssertTokenStreamContents(source, tokens1);
        AssertTokenStreamContents(sink, tokens1);
    }

    public virtual void TestMultipleSources()
    {
        TeeSinkTokenFilter tee1 = new TeeSinkTokenFilter(WhitespaceMockTokenizer(buffer1.ToString()));
        TokenStream source1 = new CachingTokenFilter(tee1);
        tee1.AddAttribute<CheckClearAttributesAttribute>(typeof(CheckClearAttributesAttribute));
        MockTokenizer tokenizer = new MockTokenizer(tee1.GetAttributeFactory(), MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader(buffer2.ToString()));
        TeeSinkTokenFilter tee2 = new TeeSinkTokenFilter(tokenizer);
        TokenStream source2 = tee2;
        AssertTokenStreamContents(source1, tokens1);
        AssertTokenStreamContents(source2, tokens2);
        TokenStream lowerCasing = new LowerCaseFilter(source1);
        string[] lowerCaseTokens = new string[tokens1.Length];
        for (int i = 0; i < tokens1.Length; i++)
            lowerCaseTokens[i] = tokens1[i].ToLowerCase(Locale.ROOT);
        AssertTokenStreamContents(lowerCasing, lowerCaseTokens);
    }

    private StandardTokenizer StandardTokenizer(StringBuilder builder)
    {
        StandardTokenizer tokenizer = new StandardTokenizer();
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        return tokenizer;
    }

    /// <summary>
    /// Not an explicit test, just useful to print out some info on performance
    /// </summary>
    public virtual void Performance()
    {
        int[] tokCount = new[]
        {
            100,
            500,
            1000,
            2000,
            5000,
            10000
        };
        int[] modCounts = new[]
        {
            1,
            2,
            5,
            10,
            20,
            50,
            100,
            200,
            500
        };
        for (int k = 0; k < tokCount.Length; k++)
        {
            StringBuilder buffer = new StringBuilder();
            DummySystem.@out.Println("-----Tokens: " + tokCount[k] + "-----");
            for (int i = 0; i < tokCount[k]; i++)
            {
                buffer.Append(English.IntToEnglish(i).ToUpperCase(Locale.ROOT)).Append(' ');
            }

            // make sure we produce the same tokens
            TeeSinkTokenFilter teeStream = new TeeSinkTokenFilter(StandardTokenizer(buffer));
            TokenStream sink = new ModuloTokenFilter(teeStream.NewSinkTokenStream(), 100);
            teeStream.ConsumeAllTokens();
            TokenStream stream = new ModuloTokenFilter(StandardTokenizer(buffer), 100);
            CharTermAttribute tfTok = stream.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            CharTermAttribute sinkTok = sink.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            for (int i = 0; stream.IncrementToken(); i++)
            {
                AssertTrue(sink.IncrementToken());
                AssertTrue(tfTok + " is not equal to " + sinkTok + " at token: " + i, tfTok.Equals(sinkTok) == true);
            }

            // simulate two fields, each being analyzed once, for 20 documents
            for (int j = 0; j < modCounts.Length; j++)
            {
                int tfPos = 0;
                long start = DummySystem.NanoTime();
                for (int i = 0; i < 20; i++)
                {
                    stream = StandardTokenizer(buffer);
                    PositionIncrementAttribute posIncrAtt = stream.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                    while (stream.IncrementToken())
                    {
                        tfPos += posIncrAtt.GetPositionIncrement();
                    }

                    stream = new ModuloTokenFilter(StandardTokenizer(buffer), modCounts[j]);
                    posIncrAtt = stream.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                    while (stream.IncrementToken())
                    {
                        tfPos += posIncrAtt.GetPositionIncrement();
                    }
                }

                long finish = DummySystem.NanoTime();
                DummySystem.@out.Println(("ModCount: " + modCounts[j]) + (" Two fields took " + TimeUnit.NANOSECONDS.ToMillis(finish - start) + " ms"));
                int sinkPos = 0;
                // simulate one field with one sink
                start = DummySystem.NanoTime();
                for (int i = 0; i < 20; i++)
                {
                    teeStream = new TeeSinkTokenFilter(StandardTokenizer(buffer));
                    sink = new ModuloTokenFilter(teeStream.NewSinkTokenStream(), modCounts[j]);
                    PositionIncrementAttribute posIncrAtt = teeStream.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                    while (teeStream.IncrementToken())
                    {
                        sinkPos += posIncrAtt.GetPositionIncrement();
                    }

                    // System.out.println("Modulo--------");
                    posIncrAtt = sink.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                    while (sink.IncrementToken())
                    {
                        sinkPos += posIncrAtt.GetPositionIncrement();
                    }
                }

                finish = DummySystem.NanoTime();
                DummySystem.@out.Println(("ModCount: " + modCounts[j]) + (" Tee fields took " + TimeUnit.NANOSECONDS.ToMillis(finish - start) + " ms"));
                AssertTrue(sinkPos + " does not equal: " + tfPos, sinkPos == tfPos);
            }

            DummySystem.@out.Println("- End Tokens: " + tokCount[k] + "-----");
        }
    }

    internal class ModuloTokenFilter : TokenFilter
    {
        internal int modCount;
        internal ModuloTokenFilter(TokenStream input, int mc) : base(input)
        {
            modCount = mc;
        }

        internal int count = 0;
        // return every 100 tokens
        public override bool IncrementToken()
        {
            bool hasNext;
            for (hasNext = input.IncrementToken(); hasNext && count % modCount != 0; hasNext = input.IncrementToken())
            {
                count++;
            }

            count++;
            return hasNext;
        }
    }

    internal class ModuloSinkFilter : FilteringTokenFilter
    {
        internal int count = 0;
        internal int modCount;
        internal ModuloSinkFilter(TokenStream input, int mc) : base(input)
        {
            modCount = mc;
        }

        protected override bool Accept()
        {
            bool b = count % modCount == 0;
            count++;
            return b;
        }
    }
}