using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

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
    protected static Directory directory;
    private class PayloadAnalyzer : Analyzer
    {
        public PayloadAnalyzer() : base(PerFieldReuseStrategy)
        {
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.Simple, true);
            return new TokenStreamComponents(result, new PayloadFilter(result, fieldName));
        }
    }

    private class PayloadFilter : TokenFilter
    {
        private readonly string fieldName;
        private int numSeen = 0;
        private readonly IPayloadAttribute payloadAtt;
        public PayloadFilter(TokenStream input, string fieldName) : base(input)
        {
            this.fieldName = fieldName;
            payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        }

        public override bool IncrementToken()
        {
            bool hasNext = input.IncrementToken();
            if (hasNext)
            {
                if (fieldName.Equals("field"))
                {
                    payloadAtt.Payload = new BytesRef(payloadField);
                }
                else if (fieldName.Equals("multiField"))
                {
                    if (numSeen % 2 == 0)
                    {
                        payloadAtt.Payload = new BytesRef(payloadMultiField1);
                    }
                    else
                    {
                        payloadAtt.Payload = new BytesRef(payloadMultiField2);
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
        IndexWriterConfig iwc = NewIndexWriterConfig(new PayloadAnalyzer());
        iwc.Similarity = similarity;
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        // writer.infoStream = System.out;
        for (int i = 0; i < 1000; i++)
        {
            Document doc = new Document();
            Field noPayloadField = NewTextField(PayloadHelper.NoPayloadField, English.IntToEnglish(i), Field.Store.Yes);
            // noPayloadField.setBoost(0);
            doc.Add(noPayloadField);
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.Yes));
            doc.Add(NewTextField("multiField", English.IntToEnglish(i) + "  " + English.IntToEnglish(i), Field.Store.Yes));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(GetOnlyLeafReader(reader));
        searcher.Similarity = similarity;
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
        SpanQuery query = new PayloadScoreQuery(new SpanTermQuery(new Term("field", "seventy")), new MaxPayloadFunction(), IPayloadDecoder.FloatDecoder);
        TopDocs hits = searcher.Search(query, 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.TotalHits.Value + " is not: " + 100, hits.TotalHits.Value == 100);
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            ScoreDoc doc = hits.ScoreDocs[i];
            AssertTrue(doc.Score + " does not equal: " + 1, doc.Score == 1);
        }

        CheckHits.CheckExplanations(query, PayloadHelper.FieldName, searcher, true);
        Lucene.Queries.Spans.Spans spans = query.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.IndexReader.Leaves[0], SpanWeight.Postings.Positions);
        AssertTrue("spans is null and it shouldn't be", spans != null); /*float score = hits.score(0);
    for (int i =1; i < hits.length(); i++)
    {
      assertTrue("scores are not equal and they should be", score == hits.score(i));
    }*/
    }

    public virtual void TestQuery()
    {
        SpanQuery boostingFuncTermQuery = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.MultiField, "seventy")), new MaxPayloadFunction(), IPayloadDecoder.FloatDecoder);
        QueryUtils.Check(boostingFuncTermQuery);
        SpanTermQuery spanTermQuery = new SpanTermQuery(new Term(PayloadHelper.MultiField, "seventy"));
        AssertTrue(boostingFuncTermQuery.Equals(spanTermQuery) == spanTermQuery.Equals(boostingFuncTermQuery));
        SpanQuery boostingFuncTermQuery2 = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.MultiField, "seventy")), new AveragePayloadFunction(), IPayloadDecoder.FloatDecoder);
        QueryUtils.CheckUnequal(boostingFuncTermQuery, boostingFuncTermQuery2);
    }

    public virtual void TestMultipleMatchesPerDoc()
    {
        SpanQuery query = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.MultiField, "seventy")), new MaxPayloadFunction(), IPayloadDecoder.FloatDecoder);
        TopDocs hits = searcher.Search(query, 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.TotalHits.Value + " is not: " + 100, hits.TotalHits.Value == 100);
        // they should all have the exact same score, because they all contain seventy once, and we set
        // all the other similarity factors to be 1
        // System.out.println("Hash: " + seventyHash + " Twice Hash: " + 2*seventyHash);
        // there should be exactly 10 items that score a 4, all the rest should score a 2
        // The 10 items are: 70 + i*100 where i in [0-9]
        int numTens = 0;
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            ScoreDoc doc = hits.ScoreDocs[i];
            if (doc.Doc % 10 == 0)
            {
                numTens++;
                AssertTrue(doc.Score + " does not equal: " + 4.0, doc.Score == 4.0);
            }
            else
            {
                AssertTrue(doc.Score + " does not equal: " + 2, doc.Score == 2);
            }
        }

        AssertTrue(numTens + " does not equal: " + 10, numTens == 10);
        CheckHits.CheckExplanations(query, "field", searcher, true);
        Lucene.Queries.Spans.Spans spans = query.CreateWeight(searcher, ScoreMode.CompleteNoScores, 1F).GetSpans(searcher.IndexReader.Leaves[0], SpanWeight.Postings.Positions);
        AssertTrue("spans is null and it shouldn't be", spans != null);
        // should be two matches per document
        int count = 0;
        // 100 hits times 2 matches per hit, we should have 200 in count
        while (spans.NextDoc() != Lucene.Queries.Spans.Spans.NoMoreDocs)
        {
            while (spans.NextStartPosition() != Lucene.Queries.Spans.Spans.NoMorePositions)
            {
                count++;
            }
        }

        AssertTrue(count + " does not equal: " + 200, count == 200);
    }

    public virtual void TestNoMatch()
    {
        SpanQuery query = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.FieldName, "junk")), new MaxPayloadFunction(), IPayloadDecoder.FloatDecoder);
        TopDocs hits = searcher.Search(query, 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.TotalHits.Value + " is not: " + 0, hits.TotalHits.Value == 0);
    }

    public virtual void TestNoPayload()
    {
        SpanQuery q1 = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.NoPayloadField, "zero")), new MaxPayloadFunction(), IPayloadDecoder.FloatDecoder);
        SpanQuery q2 = new PayloadScoreQuery(new SpanTermQuery(new Term(PayloadHelper.NoPayloadField, "foo")), new MaxPayloadFunction(), IPayloadDecoder.FloatDecoder);
        BooleanClause c1 = new BooleanClause(q1, Occur.Must);
        BooleanClause c2 = new BooleanClause(q2, Occur.MustNot);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(c1);
        query.Add(c2);
        TopDocs hits = searcher.Search(query.Build(), 100);
        AssertTrue("hits is null and it shouldn't be", hits != null);
        AssertTrue("hits Size: " + hits.TotalHits.Value + " is not: " + 1, hits.TotalHits.Value == 1);
        int[] results = new int[1];
        // hits.scoreDocs[0].doc;
        results[0] = 0;
        CheckHits.CheckHitCollector(Random(), query.Build(), PayloadHelper.NoPayloadField, searcher, results);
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
