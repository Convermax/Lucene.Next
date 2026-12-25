using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A <see cref="Rescorer"/> that uses provided DoubleValuesSource to rescore first pass hits.
/// </summary>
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
        ScoreDoc[] hits = (ScoreDoc[])firstPassTopDocs.ScoreDocs.Clone();
        Arrays.Sort(hits, WrapperUtils.Create<ScoreDoc>((a, b) => a.Doc - b.Doc));
        IList<LeafReaderContext> leaves = searcher.IndexReader.Leaves;
        LeafReaderContext ctx = leaves[0];
        int currLeaf = 0;
        int leafEnd = ctx.DocBase + ctx.Reader.MaxDoc;
        // find leaf holding this doc
        foreach (ScoreDoc hit in hits)
        {
            while (hit.Doc >= leafEnd)
            {
                if (currLeaf == leaves.Count - 1)
                {
                    throw new InvalidOperationException("hit docId=" + hit.Doc + "greater than last searcher leaf maxDoc=" + leafEnd + " Ensure firstPassTopDocs were produced by the searcher provided to rescore.");
                }

                ctx = leaves[++currLeaf];
                leafEnd = ctx.DocBase + ctx.Reader.MaxDoc;
            }

            int targetDoc = hit.Doc - ctx.DocBase;
            DoubleValues values = source.GetValues(ctx, null);
            bool scorePresent = values.AdvanceExact(targetDoc);
            double secondPassScore = scorePresent ? values.DoubleValue() : 0.0F;
            hit.Score = Combine(hit.Score, scorePresent, secondPassScore);
        }

        if (topN < hits.Length)
        {
            ArrayUtil.Select(hits, 0, hits.Length, topN, ScoreDoc.Comparator);
            hits = ArrayUtil.CopyOfSubArray(hits, 0, topN);
        }

        Arrays.Sort(hits, ScoreDoc.Comparator);
        return new TopDocs(firstPassTopDocs.TotalHits, hits);
    }

    public override Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID)
    {
        Explanation first = Explanation.Match(firstPassExplanation.Value, "first pass score", firstPassExplanation);
        LeafReaderContext leafWithDoc = null;
        foreach (LeafReaderContext ctx in searcher.IndexReader.Leaves)
        {
            if (docID >= ctx.DocBase && docID < (ctx.DocBase + ctx.Reader.MaxDoc))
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
        Explanation doubleValuesMatch = source.Explain(leafWithDoc, docID - leafWithDoc.DocBase, Explanation.NoMatch("DoubleValuesSource was not initialized with query scores"));
        Explanation second = doubleValuesMatch.IsMatch ? Explanation.Match(doubleValuesMatch.Value, "value from DoubleValuesSource", doubleValuesMatch) : Explanation.NoMatch("no value in DoubleValuesSource");
        float score = Combine(first.Value.FloatValue, doubleValuesMatch.IsMatch, doubleValuesMatch.Value.DoubleValue);
        string desc = "combined score from firstPass and DoubleValuesSource=" + source.GetType() + " using " + GetType();
        return Explanation.Match(score, desc, first, second);
    }
}
