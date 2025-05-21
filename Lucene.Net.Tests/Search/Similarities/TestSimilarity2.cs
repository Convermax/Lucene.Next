using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search.Similarities;
public class TestSimilarity2 : LuceneTestCase
{
    internal IList<Similarity> sims;
    public override void SetUp()
    {
        base.SetUp();
        sims = new List();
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
        foreach (BasicModel basicModel in TestSimilarityBase.BASIC_MODELS)
        {
            foreach (AfterEffect afterEffect in TestSimilarityBase.AFTER_EFFECTS)
            {
                foreach (Normalization normalization in TestSimilarityBase.NORMALIZATIONS)
                {
                    sims.Add(new DFRSimilarity(basicModel, afterEffect, normalization));
                }
            }
        }

        foreach (Distribution distribution in TestSimilarityBase.DISTRIBUTIONS)
        {
            foreach (Lambda lambda in TestSimilarityBase.LAMBDAS)
            {
                foreach (Normalization normalization in TestSimilarityBase.NORMALIZATIONS)
                {
                    sims.Add(new IBSimilarity(distribution, lambda, normalization));
                }
            }
        }

        sims.Add(new LMDirichletSimilarity());
        sims.Add(new LMJelinekMercerSimilarity(0.1F));
        sims.Add(new LMJelinekMercerSimilarity(0.7F));
        foreach (Independence independence in TestSimilarityBase.INDEPENDENCE_MEASURES)
        {
            sims.Add(new DFISimilarity(independence));
        }
    }

    /// <summary>
    /// because of stupid things like querynorm, it's possible we computeStats on a field that doesnt
    /// exist at all test this against a totally empty index, to make sure sims handle it
    /// </summary>
    public virtual void TestEmptyIndex()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            AssertEquals(0, @is.Search(new TermQuery(new Term("foo", "bar")), 10).totalHits.Value());
        }

        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// similar to the above, but ORs the query with a real field
    /// </summary>
    public virtual void TestEmptyField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("foo", "bar", Field.Store.NO));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
            query.Add(new TermQuery(new Term("bar", "baz")), BooleanClause.Occur.SHOULD);
            AssertEquals(1, @is.Search(query.Build(), 10).totalHits.Value());
        }

        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// similar to the above, however the field exists, but we query with a term that doesnt exist too
    /// </summary>
    public virtual void TestEmptyTerm()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("foo", "bar", Field.Store.NO));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
            query.Add(new TermQuery(new Term("foo", "baz")), BooleanClause.Occur.SHOULD);
            AssertEquals(1, @is.Search(query.Build(), 10).totalHits.Value());
        }

        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// make sure we can retrieve when norms are disabled
    /// </summary>
    public virtual void TestNoNorms()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetOmitNorms(true);
        ft.Freeze();
        doc.Add(NewField("foo", "bar", ft));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
            AssertEquals(1, @is.Search(query.Build(), 10).totalHits.Value());
        }

        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// make sure scores are not skewed by docs not containing the field
    /// </summary>
    public virtual void TestNoFieldSkew()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // an evil merge policy could reorder our docs for no reason
        Org.Apache.Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("foo", "bar baz somethingelse", Field.Store.NO));
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        IndexSearcher @is = NewSearcher(ir);
        BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder();
        queryBuilder.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
        queryBuilder.Add(new TermQuery(new Term("foo", "baz")), BooleanClause.Occur.SHOULD);
        Query query = queryBuilder.Build();
        // collect scores
        IList<Explanation> scores = new List();
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            scores.Add(@is.Explain(query, 0));
        }

        ir.Dispose();
        // add some additional docs without the field
        int numExtraDocs = TestUtil.NextInt(Random(), 1, 1000);
        for (int i = 0; i < numExtraDocs; i++)
        {
            iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        // check scores are the same
        ir = iw.GetReader();
        @is = NewSearcher(ir);
        for (int i = 0; i < sims.Count; i++)
        {
            @is.SetSimilarity(sims[i]);
            Explanation expected = scores[i];
            Explanation actual = @is.Explain(query, 0);
            AssertEquals(sims[i].ToString() + ": actual=" + actual + ",expected=" + expected, expected.GetValue(), actual.GetValue());
        }

        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// make sure all sims work if TF is omitted
    /// </summary>
    public virtual void TestOmitTF()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS);
        ft.Freeze();
        Org.Apache.Lucene.Document.Field f = NewField("foo", "bar", ft);
        doc.Add(f);
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
            AssertEquals(1, @is.Search(query.Build(), 10).totalHits.Value());
        }

        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// make sure all sims work if TF and norms is omitted
    /// </summary>
    public virtual void TestOmitTFAndNorms()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS);
        ft.SetOmitNorms(true);
        ft.Freeze();
        Org.Apache.Lucene.Document.Field f = NewField("foo", "bar", ft);
        doc.Add(f);
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        foreach (Similarity sim in sims)
        {
            @is.SetSimilarity(sim);
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
            AssertEquals(1, @is.Search(query.Build(), 10).totalHits.Value());
        }

        ir.Dispose();
        dir.Dispose();
    }
}