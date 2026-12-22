using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.Similarities.SimilarityBase;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Search.Similarities;
public class TestSimilarityBase : LuceneTestCase
{
    private static readonly string FIELD_BODY = "body";
    private static readonly string FIELD_ID = "id";
    /// <summary>
    /// The tolerance range for float equality.
    /// </summary>
    private static readonly float FLOAT_EPSILON = 1E-5F;
    /// <summary>
    /// The DFR basic models to test.
    /// </summary>
    internal static readonly BasicModel[] BASIC_MODELS = new BasicModel[]
    {
        new BasicModelG(),
        new BasicModelIF(),
        new BasicModelIn(),
        new BasicModelIne()
    };
    /// <summary>
    /// The DFR aftereffects to test.
    /// </summary>
    internal static readonly AfterEffect[] AFTER_EFFECTS = new AfterEffect[]
    {
        new AfterEffectB(),
        new AfterEffectL()
    };
    /// <summary>
    /// The DFR normalizations to test.
    /// </summary>
    internal static readonly Normalization[] NORMALIZATIONS = new Normalization[]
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
    internal static readonly Distribution[] DISTRIBUTIONS = new Distribution[]
    {
        new DistributionLL(),
        new DistributionSPL()
    };
    /// <summary>
    /// Lambdas for IB.
    /// </summary>
    internal static readonly Lambda[] LAMBDAS = new Lambda[]
    {
        new LambdaDF(),
        new LambdaTTF()
    };
    /// <summary>
    /// Independence measures for DFI
    /// </summary>
    internal static readonly Independence[] INDEPENDENCE_MEASURES = new Independence[]
    {
        new IndependenceStandardized(),
        new IndependenceSaturated(),
        new IndependenceChiSquared()
    };
    private IndexSearcher searcher;
    private Lucene.Store.Directory dir;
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
            Lucene.Document.Document d = new Lucene.Document.Document();
            FieldType ft = new FieldType(TextField.TYPE_STORED);
            ft.SetIndexOptions(IndexOptions.NONE);
            d.Add(NewField(FIELD_ID, Convert.ToString(i), ft));
            d.Add(NewTextField(FIELD_BODY, docs[i], Field.Store.YES));
            writer.AddDocument(d);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
        sims = new List<SimilarityBase>();
        foreach (BasicModel basicModel in BASIC_MODELS)
        {
            foreach (AfterEffect afterEffect in AFTER_EFFECTS)
            {
                foreach (Normalization normalization in NORMALIZATIONS)
                {
                    sims.Add(new DFRSimilarity(basicModel, afterEffect, normalization));
                }
            }
        }

        foreach (Distribution distribution in DISTRIBUTIONS)
        {
            foreach (Lambda lambda in LAMBDAS)
            {
                foreach (Normalization normalization in NORMALIZATIONS)
                {
                    sims.Add(new IBSimilarity(distribution, lambda, normalization));
                }
            }
        }

        sims.Add(new LMDirichletSimilarity());
        sims.Add(new LMJelinekMercerSimilarity(0.1F));
        sims.Add(new LMJelinekMercerSimilarity(0.7F));
        foreach (Independence independence in INDEPENDENCE_MEASURES)
        {
            sims.Add(new DFISimilarity(independence));
        }
    }

    // ------------------------------- Unit tests --------------------------------
    /// <summary>
    /// The default number of documents in the unit tests.
    /// </summary>
    private static readonly int NUMBER_OF_DOCUMENTS = 100;
    /// <summary>
    /// The default total number of tokens in the field in the unit tests.
    /// </summary>
    private static readonly long NUMBER_OF_FIELD_TOKENS = 5000;
    /// <summary>
    /// The default average field length in the unit tests.
    /// </summary>
    private static readonly float AVG_FIELD_LENGTH = 50;
    /// <summary>
    /// The default document frequency in the unit tests.
    /// </summary>
    private static readonly int DOC_FREQ = 10;
    /// <summary>
    /// The default total number of occurrences of this term across all documents in the unit tests.
    /// </summary>
    private static readonly long TOTAL_TERM_FREQ = 70;
    /// <summary>
    /// The default tf in the unit tests.
    /// </summary>
    private static readonly float FREQ = 7;
    /// <summary>
    /// The default document length in the unit tests.
    /// </summary>
    private static readonly int DOC_LEN = 40;
    /// <summary>
    /// Creates the default statistics object that the specific tests modify.
    /// </summary>
    private BasicStats CreateStats()
    {
        BasicStats stats = new BasicStats("spoof", 1F);
        stats.SetNumberOfDocuments(NUMBER_OF_DOCUMENTS);
        stats.SetNumberOfFieldTokens(NUMBER_OF_FIELD_TOKENS);
        stats.SetAvgFieldLength(AVG_FIELD_LENGTH);
        stats.SetDocFreq(DOC_FREQ);
        stats.SetTotalTermFreq(TOTAL_TERM_FREQ);
        return stats;
    }

    private FieldStats ToFieldStats(BasicStats stats)
    {
        long sumTtf = stats.GetNumberOfFieldTokens();
        long sumDf;
        if (sumTtf == -1)
        {
            sumDf = TestUtil.NextLong(Random(), stats.GetNumberOfDocuments(), 2L * stats.GetNumberOfDocuments());
        }
        else
        {
            sumDf = TestUtil.NextLong(Random(), Math.Min(stats.GetNumberOfDocuments(), sumTtf), sumTtf);
        }

        int docCount = checked((int)Math.Min(sumDf, stats.GetNumberOfDocuments()));
        int maxDoc = TestUtil.NextInt(Random(), docCount, docCount + 10);
        return new FieldStats(stats.field, maxDoc, docCount, sumTtf, sumDf);
    }

    private TermStats ToTermStats(BasicStats stats)
    {
        return new TermStats(new BytesRef("spoofyText"), stats.GetDocFreq(), stats.GetTotalTermFreq());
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
            BasicStats realStats = ((BasicSimScorer)(sim.Scorer((float)(stats.GetBoost()), ToFieldStats(stats), ToTermStats(stats)))).stats;
            float score = (float)(sim.Score(realStats, freq, docLen));
            float explScore = sim.Explain(realStats, Explanation.Match(freq, "freq"), docLen).GetValue().FloatValue();
            AssertFalse("Score infinite: " + sim.ToString(), float.IsInfinity(score));
            AssertFalse("Score NaN: " + sim.ToString(), float.IsNaN(score));
            AssertTrue("Score negative: " + sim.ToString(), score >= 0);
            AssertEquals("score() and explain() return different values: " + sim.ToString(), score, explScore, FLOAT_EPSILON);
        }
    }

    /// <summary>
    /// Runs the unit test with the default statistics.
    /// </summary>
    public virtual void TestDefault()
    {
        UnitTestCore(CreateStats(), FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code numberOfDocuments = numberOfFieldTokens}.
    /// </summary>
    public virtual void TestSparseDocuments()
    {
        BasicStats stats = CreateStats();
        stats.SetNumberOfFieldTokens(stats.GetNumberOfDocuments());
        stats.SetTotalTermFreq(stats.GetDocFreq());
        stats.SetAvgFieldLength((float)(stats.GetNumberOfFieldTokens()) / stats.GetNumberOfDocuments());
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code numberOfDocuments > numberOfFieldTokens}.
    /// </summary>
    public virtual void TestVerySparseDocuments()
    {
        BasicStats stats = CreateStats();
        stats.SetNumberOfFieldTokens(stats.GetNumberOfDocuments() * 2 / 3);
        stats.SetTotalTermFreq(stats.GetDocFreq());
        stats.SetAvgFieldLength((float)(stats.GetNumberOfFieldTokens()) / stats.GetNumberOfDocuments());
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code NumberOfDocuments = 1}.
    /// </summary>
    public virtual void TestOneDocument()
    {
        BasicStats stats = CreateStats();
        stats.SetNumberOfDocuments(1);
        stats.SetNumberOfFieldTokens(DOC_LEN);
        stats.SetAvgFieldLength(DOC_LEN);
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq((int)(FREQ));
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code docFreq = numberOfDocuments}.
    /// </summary>
    public virtual void TestAllDocumentsRelevant()
    {
        BasicStats stats = CreateStats();
        float mult = (0.0F + stats.GetNumberOfDocuments()) / stats.GetDocFreq();
        stats.SetTotalTermFreq((int)((stats.GetTotalTermFreq() * mult)));
        stats.SetDocFreq(stats.GetNumberOfDocuments());
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code docFreq > numberOfDocuments / 2}.
    /// </summary>
    public virtual void TestMostDocumentsRelevant()
    {
        BasicStats stats = CreateStats();
        float mult = (0.6F * stats.GetNumberOfDocuments()) / stats.GetDocFreq();
        stats.SetTotalTermFreq((int)((stats.GetTotalTermFreq() * mult)));
        stats.SetDocFreq((int)((stats.GetNumberOfDocuments() * 0.6)));
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code docFreq = 1}.
    /// </summary>
    public virtual void TestOnlyOneRelevantDocument()
    {
        BasicStats stats = CreateStats();
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq((int)(FREQ) + 3);
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = numberOfFieldTokens}.
    /// </summary>
    public virtual void TestAllTermsRelevant()
    {
        BasicStats stats = CreateStats();
        stats.SetTotalTermFreq(stats.GetNumberOfFieldTokens());
        UnitTestCore(stats, DOC_LEN, DOC_LEN);
        stats.SetAvgFieldLength(DOC_LEN + 10);
        UnitTestCore(stats, DOC_LEN, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq > numberOfDocuments}.
    /// </summary>
    public virtual void TestMoreTermsThanDocuments()
    {
        BasicStats stats = CreateStats();
        stats.SetTotalTermFreq(stats.GetTotalTermFreq() + stats.GetNumberOfDocuments());
        UnitTestCore(stats, 2 * FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = numberOfDocuments}.
    /// </summary>
    public virtual void TestNumberOfTermsAsDocuments()
    {
        BasicStats stats = CreateStats();
        stats.SetTotalTermFreq(stats.GetNumberOfDocuments());
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = 1}.
    /// </summary>
    public virtual void TestOneTerm()
    {
        BasicStats stats = CreateStats();
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq(1);
        UnitTestCore(stats, 1, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code totalTermFreq = freq}.
    /// </summary>
    public virtual void TestOneRelevantDocument()
    {
        BasicStats stats = CreateStats();
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq((int)(FREQ));
        UnitTestCore(stats, FREQ, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code numberOfFieldTokens = freq}.
    /// </summary>
    public virtual void TestAllTermsRelevantOnlyOneDocument()
    {
        BasicStats stats = CreateStats();
        stats.SetNumberOfDocuments(10);
        stats.SetNumberOfFieldTokens(50);
        stats.SetAvgFieldLength(5);
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq(50);
        UnitTestCore(stats, 50, 50);
    }

    /// <summary>
    /// Tests correct behavior when there is only one document with a single term in the collection.
    /// </summary>
    public virtual void TestOnlyOneTermOneDocument()
    {
        BasicStats stats = CreateStats();
        stats.SetNumberOfDocuments(1);
        stats.SetNumberOfFieldTokens(1);
        stats.SetAvgFieldLength(1);
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq(1);
        UnitTestCore(stats, 1, 1);
    }

    /// <summary>
    /// Tests correct behavior when there is only one term in the field, but more than one documents.
    /// </summary>
    public virtual void TestOnlyOneTerm()
    {
        BasicStats stats = CreateStats();
        stats.SetNumberOfFieldTokens(1);
        stats.SetAvgFieldLength(1.0F / stats.GetNumberOfDocuments());
        stats.SetDocFreq(1);
        stats.SetTotalTermFreq(1);
        UnitTestCore(stats, 1, DOC_LEN);
    }

    /// <summary>
    /// Tests correct behavior when {@code avgFieldLength = docLen}.
    /// </summary>
    public virtual void TestDocumentLengthAverage()
    {
        BasicStats stats = CreateStats();
        UnitTestCore(stats, FREQ, (int)(stats.GetAvgFieldLength()));
    }

    // ---------------------------- Correctness tests ----------------------------
    /// <summary>
    /// Correctness test for the Dirichlet LM model.
    /// </summary>
    public virtual void TestLMDirichlet()
    {
        float p = (FREQ + 2000.0F * (TOTAL_TERM_FREQ + 1) / (NUMBER_OF_FIELD_TOKENS + 1.0F)) / (DOC_LEN + 2000.0F);
        float a = 2000.0F / (DOC_LEN + 2000.0F);
        float gold = (float)((Math.Log(p / (a * (TOTAL_TERM_FREQ + 1) / (NUMBER_OF_FIELD_TOKENS + 1.0F))) + Math.Log(a)));
        CorrectnessTestCore(new LMDirichletSimilarity(), gold);
    }

    /// <summary>
    /// Correctness test for the Jelinek-Mercer LM model.
    /// </summary>
    public virtual void TestLMJelinekMercer()
    {
        float p = (1 - 0.1F) * FREQ / DOC_LEN + 0.1F * (TOTAL_TERM_FREQ + 1) / (NUMBER_OF_FIELD_TOKENS + 1.0F);
        float gold = (float)((Math.Log(p / (0.1F * (TOTAL_TERM_FREQ + 1) / (NUMBER_OF_FIELD_TOKENS + 1.0F)))));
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
        float tfn = (float)((FREQ * SimilarityBase.Log2(1 + AVG_FIELD_LENGTH / DOC_LEN)));
        float gold = (float)((tfn * SimilarityBase.Log2((NUMBER_OF_DOCUMENTS + 1) / (DOC_FREQ + 0.5)) / (1 + tfn)));
        CorrectnessTestCore(sim, gold);
    }

    /// <summary>
    /// Correctness test for the IFB DFR model with no normalization.
    /// </summary>
    public virtual void TestIFB()
    {
        SimilarityBase sim = new DFRSimilarity(new BasicModelIF(), new AfterEffectB(), new Normalization.NoNormalization());
        // 0.8875
        float B = (TOTAL_TERM_FREQ + 1f + 1f) / ((DOC_FREQ + 1f) * (FREQ + 1f));
        float IF = (float)((FREQ * SimilarityBase.Log2(1 + (NUMBER_OF_DOCUMENTS + 1f) / (TOTAL_TERM_FREQ + 0.5))));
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
        BasicStats realStats = ((BasicSimScorer)(sim.Scorer((float)(stats.GetBoost()), ToFieldStats(stats), ToTermStats(stats)))).stats;
        float score = (float)(sim.Score(realStats, FREQ, DOC_LEN));
        AssertEquals(sim.ToString() + " score not correct.", gold, score, FLOAT_EPSILON);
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
        Query q = new TermQuery(new Term(FIELD_BODY, "heart"));
        foreach (SimilarityBase sim in sims)
        {
            searcher.SetSimilarity(sim);
            TopDocs topDocs = searcher.Search(q, 1000);
            AssertEquals("Failed: " + sim.ToString(), 3, topDocs.totalHits.value);
        }
    }

    /// <summary>
    /// Test whether all similarities return document 3 before documents 7 and 8.
    /// </summary>
    public virtual void TestHeartRanking()
    {
        Query q = new TermQuery(new Term(FIELD_BODY, "heart"));
        foreach (SimilarityBase sim in sims)
        {
            searcher.SetSimilarity(sim);
            TopDocs topDocs = searcher.Search(q, 1000);
            AssertEquals("Failed: " + sim.ToString(), "2", reader.StoredFields().Document(topDocs.scoreDocs[0].doc)[FIELD_ID]);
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
        FieldInvertState state = new FieldInvertState(Util.Version.LATEST.major, "foo", IndexOptions.DOCS_AND_FREQS);
        state.SetLength(5);
        state.SetNumOverlap(2);
        AssertEquals(expected0.ComputeNorm(state), actual0.ComputeNorm(state));
        BM25Similarity expected1 = new BM25Similarity(true);
        SimilarityBase actual1 = new DFRSimilarity(new BasicModelIne(), new AfterEffectB(), new NormalizationH2(), true);
        AssertEquals(expected1.ComputeNorm(state), actual1.ComputeNorm(state));
    }
}