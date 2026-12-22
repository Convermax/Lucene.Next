using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Queries.Spans;
public class TestSpanSimilarity : LuceneTestCase
{
    private IList<Similarity> sims;
    /// <summary>
    /// The DFR basic models to test.
    /// </summary>
    private static readonly BasicModel[] BASIC_MODELS = new BasicModel[]
    {
        new BasicModelG(),
        new BasicModelIF(),
        new BasicModelIn(),
        new BasicModelIne()
    };
    /// <summary>
    /// The DFR aftereffects to test.
    /// </summary>
    private static readonly AfterEffect[] AFTER_EFFECTS = new AfterEffect[]
    {
        new AfterEffectB(),
        new AfterEffectL()
    };
    private static readonly Normalization[] NORMALIZATIONS = new Normalization[]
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
    private static readonly Distribution[] DISTRIBUTIONS = new Distribution[]
    {
        new DistributionLL(),
        new DistributionSPL()
    };
    /// <summary>
    /// Lambdas for IB.
    /// </summary>
    private static readonly Lambda[] LAMBDAS = new Lambda[]
    {
        new LambdaDF(),
        new LambdaTTF()
    };
    /// <summary>
    /// Independence measures for DFI
    /// </summary>
    private static readonly Independence[] INDEPENDENCE_MEASURES = new Independence[]
    {
        new IndependenceStandardized(),
        new IndependenceSaturated(),
        new IndependenceChiSquared()
    };
    public override void SetUp()
    {
        base.SetUp();
        sims = new List<Similarity>();
        sims.Add(new ClassicSimilarity());
        sims.Add(new BM25Similarity());
        sims.Add(new BooleanSimilarity());
        sims.Add(new AxiomaticF1EXP());
        sims.Add(new AxiomaticF1LOG());
        sims.Add(new AxiomaticF2EXP());
        sims.Add(new AxiomaticF2LOG());
        sims.Add(new AxiomaticF3EXP(0.25F, 3));
        sims.Add(new AxiomaticF3LOG(0.25F, 3));
        // TODO: not great that we dup this all with TestSimilarityBase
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

    /// <summary>
    /// make sure all sims work with spanOR(termX, termY) where termY does not exist
    /// </summary>
    public virtual void TestCrazySpans()
    {
        // historically this was a problem, but sim's no longer have to score terms that dont exist
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        doc.Add(NewField("foo", "bar", ft));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            SpanTermQuery s1 = new SpanTermQuery(new Term("foo", "bar"));
            SpanTermQuery s2 = new SpanTermQuery(new Term("foo", "baz"));
            Query query = new SpanOrQuery(s1, s2);
            TopDocs td = @is.Search(query, 10);
            AssertEquals(1, td.totalHits.value);
            float score = td.scoreDocs[0].score;
            AssertFalse("negative score for " + sim, score < 0.0F);
            AssertFalse("inf score for " + sim, float.IsInfinity(score));
            AssertFalse("nan score for " + sim, float.IsNaN(score));
        }

        ir.Dispose();
        dir.Dispose();
    }
}