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
public class TestPayloadTermQuery : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static readonly Similarity similarity = new BoostingSimilarity();
    private static readonly byte[] payloadField = new byte[]
    {
        1
    };
    private static readonly byte[] payloadMultiField1 = new byte[]
    {
        2
    };
    private static readonly byte[] payloadMultiField2 = new byte[]
    {
        4
    };
    protected static Lucene.Store.Directory directory;
    private class PayloadAnalyzer : Analyzer
    {
        public PayloadAnalyzer() : base(PER_FIELD_REUSE_STRATEGY)
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(result, new PayloadFilter(result, fieldName));
        }
    }

    private class PayloadFilter : TokenFilter
    {
        private readonly string fieldName;
        private int numSeen = 0;
        private readonly PayloadAttribute payloadAtt;
        public PayloadFilter(TokenStream input, string fieldName) : base(input)
        {
            this.fieldName = fieldName;
            payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        }

        public override bool IncrementToken()
        {
            bool hasNext = input.IncrementToken();
            if (hasNext)
            {
                if (fieldName.Equals("field"))
                {
                    payloadAtt.SetPayload(new BytesRef(payloadField));
                }
                else if (fieldName.Equals("multiField"))
                {
                    if (numSeen % 2 == 0)
                    {
                        payloadAtt.SetPayload(new BytesRef(payloadMultiField1));
                    }
                    else
                    {
                        payloadAtt.SetPayload(new BytesRef(payloadMultiField2));
                    }

                    numSeen++;
                }

                return true;
            }
            else
            {
                return false;
            }
        }

        public override void Reset()
        {
            base.Reset();
            this.numSeen = 0;
        }
    }

    public TestPayloadTermQuery()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new PayloadAnalyzer()).SetSimilarity(similarity).SetMergePolicy(NewLogMergePolicy()));
        // writer.infoStream = System.out;
        for (int i = 0; i < 1000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field noPayloadField = NewTextField(PayloadHelper.NO_PAYLOAD_FIELD, English.IntToEnglish(i), Field.Store.YES);
            // noPayloadField.setBoost(0);
            doc.Add(noPayloadField);
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.YES));
            doc.Add(NewTextField("multiField", English.IntToEnglish(i) + "  " + English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
        searcher.SetSimilarity(similarity);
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

    public virtual void Test()
    {
        SpanQuery query = new PayloadScoreQuery(new SpanTermQuery(new Term("field", "seventy")), new MaxPayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        TopDocs hits = searcher.Search(query, 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.totalHits.value + " is not: " + 100, hits.totalHits.value == 100);
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            ScoreDoc doc = hits.scoreDocs[i];
            AssertTrue(doc.score + " does not equal: " + 1, doc.score == 1);
        }

        CheckHits.CheckExplanations(query, PayloadHelper.FIELD, searcher, true);
        Lucene.Queries.Spans.Spans spans = query.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertTrue("spans is null and it shouldn't be", spans != null); /*float score = hits.score(0);
    for (int i =1; i < hits.length(); i++)
    {
      assertTrue("scores are not equal and they should be", score == hits.score(i));
    }*/
    }

    public virtual void TestQuery()
    {
        SpanQuery boostingFuncTermQuery = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.MULTI_FIELD, "seventy")), new MaxPayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        QueryUtils.Check(boostingFuncTermQuery);
        SpanTermQuery spanTermQuery = new SpanTermQuery(new Term(PayloadHelper.MULTI_FIELD, "seventy"));
        AssertTrue(boostingFuncTermQuery.Equals(spanTermQuery) == spanTermQuery.Equals(boostingFuncTermQuery));
        SpanQuery boostingFuncTermQuery2 = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.MULTI_FIELD, "seventy")), new AveragePayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        QueryUtils.CheckUnequal(boostingFuncTermQuery, boostingFuncTermQuery2);
    }

    public virtual void TestMultipleMatchesPerDoc()
    {
        SpanQuery query = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.MULTI_FIELD, "seventy")), new MaxPayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        TopDocs hits = searcher.Search(query, 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.totalHits.value + " is not: " + 100, hits.totalHits.value == 100);
        // they should all have the exact same score, because they all contain seventy once, and we set
        // all the other similarity factors to be 1
        // System.out.println("Hash: " + seventyHash + " Twice Hash: " + 2*seventyHash);
        // there should be exactly 10 items that score a 4, all the rest should score a 2
        // The 10 items are: 70 + i*100 where i in [0-9]
        int numTens = 0;
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            ScoreDoc doc = hits.scoreDocs[i];
            if (doc.doc % 10 == 0)
            {
                numTens++;
                AssertTrue(doc.score + " does not equal: " + 4.0, doc.score == 4.0);
            }
            else
            {
                AssertTrue(doc.score + " does not equal: " + 2, doc.score == 2);
            }
        }

        AssertTrue(numTens + " does not equal: " + 10, numTens == 10);
        CheckHits.CheckExplanations(query, "field", searcher, true);
        Lucene.Queries.Spans.Spans spans = query.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F).GetSpans(searcher.GetIndexReader().Leaves()[0], SpanWeight.Postings.POSITIONS);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        // should be two matches per document
        int count = 0;
        // 100 hits times 2 matches per hit, we should have 200 in count
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NO_MORE_DOCS)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NO_MORE_POSITIONS)
            {
                count++;
            }
        }

        AssertTrue(count + " does not equal: " + 200, count == 200);
    }

    public virtual void TestNoMatch()
    {
        SpanQuery query = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.FIELD, "junk")), new MaxPayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        TopDocs hits = searcher.Search(query, 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.totalHits.value + " is not: " + 0, hits.totalHits.value == 0);
    }

    public virtual void TestNoPayload()
    {
        SpanQuery q1 = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.NO_PAYLOAD_FIELD, "zero")), new MaxPayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        SpanQuery q2 = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.NO_PAYLOAD_FIELD, "foo")), new MaxPayloadFunction(), PayloadDecoder.FLOAT_DECODER);
        BooleanClause c1 = new BooleanClause(q1, BooleanClause.Occur.MUST);
        BooleanClause c2 = new BooleanClause(q2, BooleanClause.Occur.MUST_NOT);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(c1);
        query.Add(c2);
        TopDocs hits = searcher.Search(query.Build(), 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.totalHits.value + " is not: " + 1, hits.totalHits.value == 1);
        int[] results = new int[1];
        // hits.scoreDocs[0].doc;
        results[0] = 0;
        CheckHits.CheckHitCollector(Random(), query.Build(), PayloadHelper.NO_PAYLOAD_FIELD, searcher, results);
    }

    internal class BoostingSimilarity : ClassicSimilarity
    {
        // !!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!
        // Make everything else 1 so we see the effect of the payload
        // !!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!
        public override float LengthNorm(int length)
        {
            return 1;
        }

        public override float Idf(long docFreq, long docCount)
        {
            return 1;
        }

        public override float Tf(float freq)
        {
            return freq == 0 ? 0 : 1;
        }
    }
}