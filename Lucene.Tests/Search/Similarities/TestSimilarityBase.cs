using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.Similarities.SimilarityBase;

namespace Lucene.Search.Similarities;

public class TestSimilarityBase : LuceneTestCase
{
    private static readonly string FieldBody = "body";
    private static readonly string FieldId = "id";
    /// <summary>
    /// The tolerance range for float equality.
    /// </summary>
    private static readonly float FloatEpsilon = 1E-5F;
    /// <summary>
    /// The DFR basic models to test.
    /// </summary>
    internal static readonly BasicModel[] BasicModels = new BasicModel[]
    {
        new BasicModelG(),
        new BasicModelIF(),
        new BasicModelIn(),
        new BasicModelIne()
    };
    /// <summary>
    /// The DFR aftereffects to test.
    /// </summary>
    internal static readonly AfterEffect[] AfterEffects = new AfterEffect[]
    {
        new AfterEffectB(),
        new AfterEffectL()
    };
    /// <summary>
    /// The DFR normalizations to test.
    /// </summary>
    internal static readonly Normalization[] Normalizations = new Normalization[]
    {
        new NormalizationH1(),
        new NormalizationH2(),
        new NormalizationH3(),
        new NormalizationZ(),
        new Normalization.NoNormalization()
    };
    /// <summary>
    /// The distributions for IB.
    /// </summary>
    internal static readonly Distribution[] Distributions = new Distribution[]
    {
        new DistributionLL(),
        new DistributionSPL()
    };
    /// <summary>
    /// Lambdas for IB.
    /// </summary>
    internal static readonly Lambda[] Lambdas = new Lambda[]
    {
        new LambdaDF(),
        new LambdaTTF()
    };
    /// <summary>
    /// Independence measures for DFI
    /// </summary>
    internal static readonly Independence[] IndependenceMeasures = new Independence[]
    {
        new IndependenceStandardized(),
        new IndependenceSaturated(),
        new IndependenceChiSquared()
    };
    private IndexSearcher searcher;
    private Directory dir;
    private IndexReader reader;
    /// <summary>
    /// The list of similarities to test.
    /// </summary>
    private IList<SimilarityBase> sims;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < docs.Length; i++)
        {
            Document d = new Document();
            FieldType ft = new FieldType(TextField.TypeStored);
            ft.SetIndexOptions(IndexOptions.None);
            d.Add(NewField(FieldId, Convert.ToString(i), ft));
            d.Add(NewTextField(FieldBody, docs[i], Field.Store.Yes));
            writer.AddDocument(d);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
        sims = new List<SimilarityBase>();
        foreach (BasicModel basicModel in BasicModels)
        {
            foreach (AfterEffect afterEffect in AfterEffects)
            {
                foreach (Normalization normalization in Normalizations)
                {
                    sims.Add(new DFRSimilarity(basicModel, afterEffect, normalization));
                }
            }
        }

        foreach (Distribution distribution in Distributions)
        {
            foreach (Lambda lambda in Lambdas)
            {
                foreach (Normalization normalization in Normalizations)
                {
                    sims.Add(new IBSimilarity(distribution, lambda, normalization));
                }
            }
        }

        sims.Add(new LMDirichletSimilarity());
        sims.Add(new LMJelinekMercerSimilarity(0.1F));
        sims.Add(new LMJelinekMercerSimilarity(0.7F));
        foreach (Independence independence in IndependenceMeasures)
        {
            sims.Add(new DFISimilarity(independence));
        }
    }

    // ------------------------------- Unit tests --------------------------------
    /// <summary>
    /// The default number of documents in the unit tests.
    /// </summary>
    private static readonly int NumberOfDocuments = 100;
    /// <summary>
    /// The default total number of tokens in the field in the unit tests.
    /// </summary>
    private static readonly long NumberOfFieldTokens = 5000;
    /// <summary>
    /// The default average field length in the unit tests.
    /// </summary>
    private static readonly float AvgFieldLength = 50;
    /// <summary>
    /// The default document frequency in the unit tests.
    /// </summary>
    private static readonly int DocFreq = 10;
    /// <summary>
    /// The default total number of occurrences of this term across all documents in the unit tests.
    /// </summary>
    private static readonly long TotalTermFreq = 70;
    /// <summary>
    /// The default tf in the unit tests.
    /// </summary>
    private static readonly float Freq = 7;
    /// <summary>
    /// The default document length in the unit tests.
    /// </summary>
    private static readonly int DocLen = 40;
    /// <summary>
    /// Creates the default statistics object that the specific tests modify.
    /// </summary>
    private BasicStats CreateStats()
    {
        BasicStats stats = new BasicStats("spoof", 1F);
        stats.NumberOfDocuments = NumberOfDocuments;
        stats.NumberOfFieldTokens = NumberOfFieldTokens;
        stats.AvgFieldLength = AvgFieldLength;
        stats.DocFreq = DocFreq;
        stats.TotalTermFreq = TotalTermFreq;
        return stats;
    }

    private FieldStats ToFieldStats(BasicStats stats)
    {
        long sumTtf = stats.NumberOfFieldTokens;
        long sumDf;
        if (sumTtf == -1)
        {
            sumDf = TestUtil.NextLong(Random(), stats.NumberOfDocuments, 2L * stats.NumberOfDocuments);
        }
        else
        {
            sumDf = TestUtil.NextLong(Random(), Math.Min(stats.NumberOfDocuments, sumTtf), sumTtf);
        }

        int docCount = checked((int)Math.Min(sumDf, stats.NumberOfDocuments));
        int maxDoc = TestUtil.NextInt(Random(), docCount, docCount + 10);
        return new FieldStats(stats.field, maxDoc, docCount, sumTtf, sumDf);
    }

    private TermStats ToTermStats(BasicStats stats)
    {
        return new TermStats(new BytesRef("spoofyText"), stats.DocFreq, stats.TotalTermFreq);
    }

    /// <summary>
    /// The generic test core called by all unit test methods. It calls the {@link
    /// SimilarityBase#score(BasicStats, double, double)} method of all Similarities in {@link #sims}
    /// and checks if the score is valid; i.e. it is a finite positive real number.
    /// </summary>
    private void UnitTestCore(BasicStats stats, float freq, int docLen)
    {
        foreach (SimilarityBase sim in sims)
        {
            BasicStats realStats = ((BasicSimScorer)sim.GetScorer((float)stats.Boost, ToFieldStats(stats), ToTermStats(stats))).stats;
            float score = (float)sim.Score(realStats, freq, docLen);
            float explScore = sim.Explain(realStats, Explanation.Match(freq, "freq"), docLen).Value.FloatValue;
            AssertFalse("Score infinite: " + sim.ToString(), float.IsInfinity(score));
            AssertFalse("Score NaN: " + sim.ToString(), float.IsNaN(score));
            AssertTrue("Score negative: " + sim.ToString(), score >= 0);
            AssertEquals("score() and explain() return different values: " + sim.ToString(), score, explScore, FloatEpsilon);
        }
    }

    /// <summary>
    /// Runs the unit test with the default statistics.
    /// </summary>
    public virtual void TestDefault()
    {
        UnitTestCore(CreateStats(), Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code numberOfDocuments = numberOfFieldTokens}.
    /// </summary>
    public virtual void TestSparseDocuments()
    {
        BasicStats stats = CreateStats();
        stats.NumberOfFieldTokens = stats.NumberOfDocuments;
        stats.TotalTermFreq = stats.DocFreq;
        stats.AvgFieldLength = (float)stats.NumberOfFieldTokens / stats.NumberOfDocuments;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code numberOfDocuments > numberOfFieldTokens}.
    /// </summary>
    public virtual void TestVerySparseDocuments()
    {
        BasicStats stats = CreateStats();
        stats.NumberOfFieldTokens = stats.NumberOfDocuments * 2 / 3;
        stats.TotalTermFreq = stats.DocFreq;
        stats.AvgFieldLength = (float)stats.NumberOfFieldTokens / stats.NumberOfDocuments;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code NumberOfDocuments = 1}.
    /// </summary>
    public virtual void TestOneDocument()
    {
        BasicStats stats = CreateStats();
        stats.NumberOfDocuments = 1;
        stats.NumberOfFieldTokens = DocLen;
        stats.AvgFieldLength = DocLen;
        stats.DocFreq = 1;
        stats.TotalTermFreq = (int)Freq;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code docFreq = numberOfDocuments}.
    /// </summary>
    public virtual void TestAllDocumentsRelevant()
    {
        BasicStats stats = CreateStats();
        float mult = (0.0F + stats.NumberOfDocuments) / stats.DocFreq;
        stats.TotalTermFreq = (int)(stats.TotalTermFreq * mult);
        stats.DocFreq = stats.NumberOfDocuments;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code docFreq > numberOfDocuments / 2}.
    /// </summary>
    public virtual void TestMostDocumentsRelevant()
    {
        BasicStats stats = CreateStats();
        float mult = (0.6F * stats.NumberOfDocuments) / stats.DocFreq;
        stats.TotalTermFreq = (int)(stats.TotalTermFreq * mult);
        stats.DocFreq = (int)(stats.NumberOfDocuments * 0.6);
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code docFreq = 1}.
    /// </summary>
    public virtual void TestOnlyOneRelevantDocument()
    {
        BasicStats stats = CreateStats();
        stats.DocFreq = 1;
        stats.TotalTermFreq = (int)Freq + 3;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = numberOfFieldTokens}.
    /// </summary>
    public virtual void TestAllTermsRelevant()
    {
        BasicStats stats = CreateStats();
        stats.TotalTermFreq = stats.NumberOfFieldTokens;
        UnitTestCore(stats, DocLen, DocLen);
        stats.AvgFieldLength = DocLen + 10;
        UnitTestCore(stats, DocLen, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq > numberOfDocuments}.
    /// </summary>
    public virtual void TestMoreTermsThanDocuments()
    {
        BasicStats stats = CreateStats();
        stats.TotalTermFreq = stats.TotalTermFreq + stats.NumberOfDocuments;
        UnitTestCore(stats, 2 * Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = numberOfDocuments}.
    /// </summary>
    public virtual void TestNumberOfTermsAsDocuments()
    {
        BasicStats stats = CreateStats();
        stats.TotalTermFreq = stats.NumberOfDocuments;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = 1}.
    /// </summary>
    public virtual void TestOneTerm()
    {
        BasicStats stats = CreateStats();
        stats.DocFreq = 1;
        stats.TotalTermFreq = 1;
        UnitTestCore(stats, 1, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = freq}.
    /// </summary>
    public virtual void TestOneRelevantDocument()
    {
        BasicStats stats = CreateStats();
        stats.DocFreq = 1;
        stats.TotalTermFreq = (int)Freq;
        UnitTestCore(stats, Freq, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code numberOfFieldTokens = freq}.
    /// </summary>
    public virtual void TestAllTermsRelevantOnlyOneDocument()
    {
        BasicStats stats = CreateStats();
        stats.NumberOfDocuments = 10;
        stats.NumberOfFieldTokens = 50;
        stats.AvgFieldLength = 5;
        stats.DocFreq = 1;
        stats.TotalTermFreq = 50;
        UnitTestCore(stats, 50, 50);
    }

    /// <summary>
    /// Tests correct behavior when there is only one document with a single term in the collection.
    /// </summary>
    public virtual void TestOnlyOneTermOneDocument()
    {
        BasicStats stats = CreateStats();
        stats.NumberOfDocuments = 1;
        stats.NumberOfFieldTokens = 1;
        stats.AvgFieldLength = 1;
        stats.DocFreq = 1;
        stats.TotalTermFreq = 1;
        UnitTestCore(stats, 1, 1);
    }

    /// <summary>
    /// Tests correct behavior when there is only one term in the field, but more than one documents.
    /// </summary>
    public virtual void TestOnlyOneTerm()
    {
        BasicStats stats = CreateStats();
        stats.NumberOfFieldTokens = 1;
        stats.AvgFieldLength = 1.0F / stats.NumberOfDocuments;
        stats.DocFreq = 1;
        stats.TotalTermFreq = 1;
        UnitTestCore(stats, 1, DocLen);
    }

    /// <summary>
    /// Tests correct behavior when {@code avgFieldLength = docLen}.
    /// </summary>
    public virtual void TestDocumentLengthAverage()
    {
        BasicStats stats = CreateStats();
        UnitTestCore(stats, Freq, (int)stats.AvgFieldLength);
    }

    // ---------------------------- Correctness tests ----------------------------
    /// <summary>
    /// Correctness test for the Dirichlet LM model.
    /// </summary>
    public virtual void TestLMDirichlet()
    {
        float p = (Freq + 2000.0F * (TotalTermFreq + 1) / (NumberOfFieldTokens + 1.0F)) / (DocLen + 2000.0F);
        float a = 2000.0F / (DocLen + 2000.0F);
        float gold = (float)(Math.Log(p / (a * (TotalTermFreq + 1) / (NumberOfFieldTokens + 1.0F))) + Math.Log(a));
        CorrectnessTestCore(new LMDirichletSimilarity(), gold);
    }

    /// <summary>
    /// Correctness test for the Jelinek-Mercer LM model.
    /// </summary>
    public virtual void TestLMJelinekMercer()
    {
        float p = (1 - 0.1F) * Freq / DocLen + 0.1F * (TotalTermFreq + 1) / (NumberOfFieldTokens + 1.0F);
        float gold = (float)Math.Log(p / (0.1F * (TotalTermFreq + 1) / (NumberOfFieldTokens + 1.0F)));
        CorrectnessTestCore(new LMJelinekMercerSimilarity(0.1F), gold);
    }

    /// <summary>
    /// Correctness test for the LL IB model with DF-based lambda and no normalization.
    /// </summary>
    public virtual void TestLLForIB()
    {
        SimilarityBase sim = new IBSimilarity(new DistributionLL(), new LambdaDF(), new Normalization.NoNormalization());
        CorrectnessTestCore(sim, 4.178574562072754F);
    }

    /// <summary>
    /// Correctness test for the SPL IB model with TTF-based lambda and no normalization.
    /// </summary>
    public virtual void TestSPLForIB()
    {
        SimilarityBase sim = new IBSimilarity(new DistributionSPL(), new LambdaTTF(), new Normalization.NoNormalization());
        CorrectnessTestCore(sim, 2.2387237548828125F);
    }

    /// <summary>
    /// Correctness test for the IneB2 DFR model.
    /// </summary>
    public virtual void TestIneB2()
    {
        SimilarityBase sim = new DFRSimilarity(new BasicModelIne(), new AfterEffectB(), new NormalizationH2());
        CorrectnessTestCore(sim, 5.747603416442871F);
    }

    /// <summary>
    /// Correctness test for the GL1 DFR model.
    /// </summary>
    public virtual void TestGL1()
    {
        SimilarityBase sim = new DFRSimilarity(new BasicModelG(), new AfterEffectL(), new NormalizationH1());
        CorrectnessTestCore(sim, 1.6390540599822998F);
    }

    /// <summary>
    /// Correctness test for the In2 DFR model with no aftereffect.
    /// </summary>
    public virtual void TestIn2()
    {
        SimilarityBase sim = new DFRSimilarity(new BasicModelIn(), new AfterEffectL(), new NormalizationH2());
        float tfn = (float)(Freq * SimilarityBase.Log2(1 + AvgFieldLength / DocLen));
        float gold = (float)(tfn * SimilarityBase.Log2((NumberOfDocuments + 1) / (DocFreq + 0.5)) / (1 + tfn));
        CorrectnessTestCore(sim, gold);
    }

    /// <summary>
    /// Correctness test for the IFB DFR model with no normalization.
    /// </summary>
    public virtual void TestIFB()
    {
        SimilarityBase sim = new DFRSimilarity(new BasicModelIF(), new AfterEffectB(), new Normalization.NoNormalization());
        // 0.8875
        float B = (TotalTermFreq + 1f + 1f) / ((DocFreq + 1f) * (Freq + 1f));
        float IF = (float)(Freq * SimilarityBase.Log2(1 + (NumberOfDocuments + 1f) / (TotalTermFreq + 0.5)));
        // 7.96761458307
        float gold = B * IF;
        CorrectnessTestCore(sim, gold);
    }

    /// <summary>
    /// The generic test core called by all correctness test methods. It calls the {@link
    /// SimilarityBase#score(BasicStats, double, double)} method of all Similarities in {@link #sims}
    /// and compares the score against the manually computed {@code gold}.
    /// </summary>
    private void CorrectnessTestCore(SimilarityBase sim, float gold)
    {
        BasicStats stats = CreateStats();
        BasicStats realStats = ((BasicSimScorer)sim.GetScorer((float)stats.Boost, ToFieldStats(stats), ToTermStats(stats))).stats;
        float score = (float)sim.Score(realStats, Freq, DocLen);
        AssertEquals(sim.ToString() + " score not correct.", gold, score, FloatEpsilon);
    }

    // ---------------------------- Integration tests ----------------------------
    /// <summary>
    /// The "collection" for the integration tests.
    /// </summary>
    internal string[] docs = new string[]
    {
        "Tiger, tiger burning bright   In the forest of the night   What immortal hand or eye   Could frame thy fearful symmetry ?",
        "In what distant depths or skies   Burnt the fire of thine eyes ?   On what wings dare he aspire ?   What the hands the seize the fire ?",
        "And what shoulder and what art   Could twist the sinews of thy heart ?   And when thy heart began to beat What dread hand ? And what dread feet ?",
        "What the hammer? What the chain ?   In what furnace was thy brain ?   What the anvil ? And what dread grasp   Dare its deadly terrors clasp ?",
        "And when the stars threw down their spears   And water'd heaven with their tear   Did he smile his work to see ?   Did he, who made the lamb, made thee ?",
        "Tiger, tiger burning bright   In the forest of the night   What immortal hand or eye   Dare frame thy fearful symmetry ?",
        "Cruelty has a human heart   And jealousy a human face   Terror the human form divine   And Secrecy the human dress .",
        "The human dress is forg'd iron   The human form a fiery forge   The human face a furnace seal'd   The human heart its fiery gorge ."
    };
    /// <summary>
    /// Tests whether all similarities return three documents for the query word "heart".
    /// </summary>
    public virtual void TestHeartList()
    {
        Query q = new TermQuery(new Term(FieldBody, "heart"));
        foreach (SimilarityBase sim in sims)
        {
            searcher.Similarity = sim;
            TopDocs topDocs = searcher.Search(q, 1000);
            AssertEquals("Failed: " + sim.ToString(), 3, topDocs.TotalHits.Value);
        }
    }

    /// <summary>
    /// Test whether all similarities return document 3 before documents 7 and 8.
    /// </summary>
    public virtual void TestHeartRanking()
    {
        Query q = new TermQuery(new Term(FieldBody, "heart"));
        foreach (SimilarityBase sim in sims)
        {
            searcher.Similarity = sim;
            TopDocs topDocs = searcher.Search(q, 1000);
            AssertEquals("Failed: " + sim.ToString(), "2", reader.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc)[FieldId]);
        }
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    // LUCENE-5221
    public virtual void TestDiscountOverlapsBoost()
    {
        BM25Similarity expected0 = new BM25Similarity(false);
        SimilarityBase actual0 = new DFRSimilarity(new BasicModelIne(), new AfterEffectB(), new NormalizationH2(), false);
        FieldInvertState state = new FieldInvertState(Version.Latest.Major, "foo", IndexOptions.DocsAndFreqs);
        state.Length = 5;
        state.NumOverlap = 2;
        AssertEquals(expected0.ComputeNorm(state), actual0.ComputeNorm(state));
        BM25Similarity expected1 = new BM25Similarity(true);
        SimilarityBase actual1 = new DFRSimilarity(new BasicModelIne(), new AfterEffectB(), new NormalizationH2(), true);
        AssertEquals(expected1.ComputeNorm(state), actual1.ComputeNorm(state));
    }
}
