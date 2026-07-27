using Lucene.Index;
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

namespace Lucene.Search;
public abstract class DoubleValuesSourceRescorer : Rescorer
{
    private readonly DoubleValuesSource valuesSource;
    public DoubleValuesSourceRescorer(DoubleValuesSource valuesSource)
    {
        this.valuesSource = valuesSource;
    }

    /// <summary>
    /// Implement this in a subclass to combine the first pass scores with values from the
    /// DoubleValuesSource
    /// </summary>
    /// <param name = "firstPassScore">Score from firstPassTopDocs</param>
    /// <param name = "valuePresent">true if DoubleValuesSource has a value for the hit from first pass</param>
    /// <param name = "sourceValue">Value returned from DoubleValuesSource</param>
    protected abstract float Combine(float firstPassScore, bool valuePresent, double sourceValue);
    public override TopDocs Rescore(IndexSearcher searcher, TopDocs firstPassTopDocs, int topN)
    {
        DoubleValuesSource source = valuesSource.Rewrite(searcher);
        // this will still alter scores, we clone to retain hits ordering in firstPassTopDocs
        ScoreDoc[] hits = (ScoreDoc[])firstPassTopDocs.scoreDocs.Clone();
        DummyArrays.Sort(hits, WrapperUtils.Create<ScoreDoc> ((a, b) => a.doc - b.doc));
        IList<LeafReaderContext> leaves = searcher.GetIndexReader().Leaves();
        LeafReaderContext ctx = leaves[0];
        int currLeaf = 0;
        int leafEnd = ctx.docBase + ctx.Reader().MaxDoc();
        // find leaf holding this doc
        foreach (ScoreDoc hit in hits)
        {
            while (hit.doc >= leafEnd)
            {
                if (currLeaf == leaves.Count - 1)
                {
                    throw new InvalidOperationException("hit docId=" + hit.doc + "greater than last searcher leaf maxDoc=" + leafEnd + " Ensure firstPassTopDocs were produced by the searcher provided to rescore.");
                }

                ctx = leaves[++currLeaf];
                leafEnd = ctx.docBase + ctx.Reader().MaxDoc();
            }

            int targetDoc = hit.doc - ctx.docBase;
            DoubleValues values = source.GetValues(ctx, null);
            bool scorePresent = values.AdvanceExact(targetDoc);
            double secondPassScore = scorePresent ? values.DoubleValue() : 0.0F;
            hit.score = Combine(hit.score, scorePresent, secondPassScore);
        }

        if (topN < hits.Length)
        {
            ArrayUtil.Select(hits, 0, hits.Length, topN, ScoreDoc.COMPARATOR);
            hits = ArrayUtil.CopyOfSubArray(hits, 0, topN);
        }

        DummyArrays.Sort(hits, ScoreDoc.COMPARATOR);
        return new TopDocs(firstPassTopDocs.totalHits, hits);
    }

    public override Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID)
    {
        Explanation first = Explanation.Match(firstPassExplanation.GetValue(), "first pass score", firstPassExplanation);
        LeafReaderContext leafWithDoc = null;
        foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
        {
            if (docID >= ctx.docBase && docID < (ctx.docBase + ctx.Reader().MaxDoc()))
            {
                leafWithDoc = ctx;
                break;
            }
        }

        if (leafWithDoc == null)
        {
            throw new ArgumentException("docId=" + docID + " not found in any leaf in provided searcher");
        }

        DoubleValuesSource source = valuesSource.Rewrite(searcher);
        Explanation doubleValuesMatch = source.Explain(leafWithDoc, docID - leafWithDoc.docBase, Explanation.NoMatch("DoubleValuesSource was not initialized with query scores"));
        Explanation second = doubleValuesMatch.IsMatch() ? Explanation.Match(doubleValuesMatch.GetValue(), "value from DoubleValuesSource", doubleValuesMatch) : Explanation.NoMatch("no value in DoubleValuesSource");
        float score = Combine(first.GetValue().FloatValue(), doubleValuesMatch.IsMatch(), doubleValuesMatch.GetValue().DoubleValue());
        string desc = "combined score from firstPass and DoubleValuesSource=" + source.GetType() + " using " + GetType();
        return Explanation.Match(score, desc, first, second);
    }
}