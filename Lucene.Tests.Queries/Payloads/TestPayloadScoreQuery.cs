using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Payloads;
public class TestPayloadScoreQuery : LuceneTestCase
{
    private static void CheckQuery(SpanQuery query, PayloadFunction function, int[] expectedDocs, float[] expectedScores)
    {
        CheckQuery(query, function, true, expectedDocs, expectedScores);
    }

    private static void CheckQuery(SpanQuery query, PayloadFunction function, bool includeSpanScore, int[] expectedDocs, float[] expectedScores)
    {
        AssertTrue("Expected docs and scores arrays must be the same length!", expectedDocs.Length == expectedScores.Length);
        PayloadScoreQuery psq = new PayloadScoreQuery(query, function, PayloadDecoder.FLOAT_DECODER, includeSpanScore);
        TopDocs hits = searcher.Search(psq, expectedDocs.Length);
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            if (i > expectedDocs.Length - 1)
            {
                Fail("Unexpected hit in document " + hits.scoreDocs[i].doc);
            }

            if (hits.scoreDocs[i].doc != expectedDocs[i])
                Fail("Unexpected hit in document " + hits.scoreDocs[i].doc);
            AssertEquals("Bad score in document " + expectedDocs[i], expectedScores[i], hits.scoreDocs[i].score, 0.000001);
        }

        if (hits.scoreDocs.Length > expectedDocs.Length)
            Fail("Unexpected hit in document " + hits.scoreDocs[expectedDocs.Length]);
        QueryUtils.Check(Random(), psq, searcher);
    }

    public virtual void TestTermQuery()
    {
        SpanTermQuery q = new SpanTermQuery(new Term("field", "eighteen"));
        foreach (PayloadFunction fn in new PayloadFunction[]
        {
            new AveragePayloadFunction(),
            new MaxPayloadFunction(),
            new MinPayloadFunction()
        }

        )
        {
            CheckQuery(q, fn, new int[] { 118, 218, 18 }, new float[] { 4.0F, 4.0F, 2.0F });
        }
    }

    public virtual void TestOrQuery()
    {
        SpanOrQuery q = new SpanOrQuery(new SpanTermQuery(new Term("field", "eighteen")), new SpanTermQuery(new Term("field", "nineteen")));
        foreach (PayloadFunction fn in new PayloadFunction[]
        {
            new AveragePayloadFunction(),
            new MaxPayloadFunction(),
            new MinPayloadFunction()
        }

        )
        {
            CheckQuery(q, fn, new int[] { 118, 119, 218, 219, 18, 19 }, new float[] { 4.0F, 4.0F, 4.0F, 4.0F, 2.0F, 2.0F });
        }
    }

    public virtual void TestNearQuery()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("field", "twenty")), new SpanTermQuery(new Term("field", "two")) }, 0, true);
        CheckQuery(q, new MaxPayloadFunction(), new int[] { 22, 122, 222 }, new float[] { 4.0F, 4.0F, 4.0F });
        CheckQuery(q, new MinPayloadFunction(), new int[] { 122, 222, 22 }, new float[] { 4.0F, 4.0F, 2.0F });
        CheckQuery(q, new AveragePayloadFunction(), new int[] { 122, 222, 22 }, new float[] { 4.0F, 4.0F, 3.0F });
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestNestedNearQuery()
    {
        SpanNearQuery q = new SpanNearQuery(new SpanQuery[] { new SpanOrQuery(new SpanTermQuery(new Term("field", "one")), new SpanTermQuery(new Term("field", "hundred"))), new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("field", "twenty")), new SpanTermQuery(new Term("field", "two")) }, 0, true) }, 1, true);
        // check includeSpanScore makes a difference here
        searcher.SetSimilarity(new ClassicSimilarity());
        try
        {
            CheckQuery(q, new MaxPayloadFunction(), new int[] { 122, 222 }, new float[] { 20.901256561279297F, 17.06580352783203F });
            CheckQuery(q, new MinPayloadFunction(), new int[] { 222, 122 }, new float[] { 17.06580352783203F, 10.450628280639648F });
            CheckQuery(q, new AveragePayloadFunction(), new int[] { 122, 222 }, new float[] { 19.15948486328125F, 17.06580352783203F });
            CheckQuery(q, new MaxPayloadFunction(), false, new int[] { 122, 222 }, new float[] { 4.0F, 4.0F });
            CheckQuery(q, new MinPayloadFunction(), false, new int[] { 222, 122 }, new float[] { 4.0F, 2.0F });
            CheckQuery(q, new AveragePayloadFunction(), false, new int[] { 222, 122 }, new float[] { 4.0F, 3.666666F });
        }
        finally
        {
            searcher.SetSimilarity(similarity);
        }
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestSpanContainingQuery()
    {
        // twenty WITHIN ((one OR hundred) NEAR two)~2
        SpanContainingQuery q = new SpanContainingQuery(new SpanNearQuery(new SpanQuery[] { new SpanOrQuery(new SpanTermQuery(new Term("field", "one")), new SpanTermQuery(new Term("field", "hundred"))), new SpanTermQuery(new Term("field", "two")) }, 2, true), new SpanTermQuery(new Term("field", "twenty")));
        CheckQuery(q, new AveragePayloadFunction(), new int[] { 222, 122 }, new float[] { 4.0F, 3.666666F });
        CheckQuery(q, new MaxPayloadFunction(), new int[] { 122, 222 }, new float[] { 4.0F, 4.0F });
        CheckQuery(q, new MinPayloadFunction(), new int[] { 222, 122 }, new float[] { 4.0F, 2.0F });
    }

    public virtual void TestEquality()
    {
        SpanQuery sq1 = new SpanTermQuery(new Term("field", "one"));
        SpanQuery sq2 = new SpanTermQuery(new Term("field", "two"));
        PayloadFunction minFunc = new MinPayloadFunction();
        PayloadFunction maxFunc = new MaxPayloadFunction();
        PayloadScoreQuery query1 = new PayloadScoreQuery(sq1, minFunc, PayloadDecoder.FLOAT_DECODER, true);
        PayloadScoreQuery query2 = new PayloadScoreQuery(sq2, minFunc, PayloadDecoder.FLOAT_DECODER, true);
        PayloadScoreQuery query3 = new PayloadScoreQuery(sq2, maxFunc, PayloadDecoder.FLOAT_DECODER, true);
        PayloadScoreQuery query4 = new PayloadScoreQuery(sq2, maxFunc, PayloadDecoder.FLOAT_DECODER, false);
        PayloadScoreQuery query5 = new PayloadScoreQuery(sq1, minFunc, PayloadDecoder.FLOAT_DECODER);
        AssertEquals(query1, query5);
        AssertFalse(query1.Equals(query2));
        AssertFalse(query1.Equals(query3));
        AssertFalse(query1.Equals(query4));
        AssertFalse(query2.Equals(query3));
        AssertFalse(query2.Equals(query4));
        AssertFalse(query3.Equals(query4));
    }

    public virtual void TestRewrite()
    {
        SpanMultiTermQueryWrapper<WildcardQuery> xyz = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("field", "xyz*")));
        PayloadScoreQuery psq = new PayloadScoreQuery(xyz, new AveragePayloadFunction(), PayloadDecoder.FLOAT_DECODER, false);
        // if query wasn't rewritten properly, the query would have failed with "Rewrite first!"
        searcher.Search(psq, 1);
    }

    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static Lucene.Store.Directory directory;
    private static readonly JustScorePayloadSimilarity similarity = new JustScorePayloadSimilarity();
    private static readonly byte[] payload2 = new byte[]
    {
        2
    };
    private static readonly byte[] payload4 = new byte[]
    {
        4
    };
    private class PayloadAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(result, new PayloadFilter(result));
        }
    }

    private class PayloadFilter : TokenFilter
    {
        private int numSeen = 0;
        private readonly PayloadAttribute payAtt;
        public PayloadFilter(TokenStream input) : base(input)
        {
            payAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        }

        public override bool IncrementToken()
        {
            bool result = false;
            if (input.IncrementToken())
            {
                if (numSeen % 4 == 0)
                {
                    payAtt.SetPayload(new BytesRef(payload2));
                }
                else
                {
                    payAtt.SetPayload(new BytesRef(payload4));
                }

                numSeen++;
                result = true;
            }

            return result;
        }

        public override void Reset()
        {
            base.Reset();
            this.numSeen = 0;
        }
    }

    public TestPayloadScoreQuery()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new PayloadAnalyzer()).SetMergePolicy(NoMergePolicy.INSTANCE));
        // writer.infoStream = System.out;
        for (int i = 0; i < 300; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.YES));
            string txt = English.IntToEnglish(i) + ' ' + English.IntToEnglish(i + 1);
            doc.Add(NewTextField("field2", txt, Field.Store.YES));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
        searcher.SetSimilarity(new JustScorePayloadSimilarity());
    }
    public override void Dispose()
    {
        base.Dispose();
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    internal class JustScorePayloadSimilarity : ClassicSimilarity
    {
        // !!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!
        // Make everything else 1 so we see the effect of the payload
        // !!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!
        public override float LengthNorm(int length)
        {
            return 1;
        }

        public override float Tf(float freq)
        {
            return 1.0F;
        }

        // idf used for phrase queries
        public override Explanation IdfExplain(FieldStats fieldStats, TermStats[] termStats)
        {
            return Explanation.Match(1.0F, "Inexplicable");
        }

        public override Explanation IdfExplain(FieldStats fieldStats, TermStats termStats)
        {
            return Explanation.Match(1.0F, "Inexplicable");
        }
    }
}