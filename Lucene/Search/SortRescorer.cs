using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <see cref="Rescorer"/> that re-sorts according to a provided Sort.
/// </summary>
public class SortRescorer : Rescorer
{
    private readonly Sort sort;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SortRescorer(Sort sort)
    {
        this.sort = sort;
    }

    public override TopDocs Rescore(IndexSearcher searcher, TopDocs firstPassTopDocs, int topN)
    {
        // Copy ScoreDoc[] and sort by ascending docID:
        ScoreDoc[] hits = (ScoreDoc[])firstPassTopDocs.ScoreDocs.Clone();
        IComparer<ScoreDoc> docIdComparator = Comparator.ComparingInt<ScoreDoc>((sd) => sd.Doc);
        Arrays.Sort(hits, docIdComparator);
        IList<LeafReaderContext> leaves = searcher.IndexReader.Leaves;
        TopFieldCollector collector = new TopFieldCollectorManager(sort, topN, null, int.MaxValue).NewCollector();
        // Now merge sort docIDs from hits, with reader's leaves:
        int hitUpto = 0;
        int readerUpto = -1;
        int endDoc = 0;
        int docBase = 0;
        ILeafCollector leafCollector = null;
        SimpleScorable score = new SimpleScorable();
        while (hitUpto < hits.Length)
        {
            ScoreDoc hit = hits[hitUpto];
            int docID = hit.Doc;
            LeafReaderContext readerContext = null;
            while (docID >= endDoc)
            {
                readerUpto++;
                readerContext = leaves[readerUpto];
                endDoc = readerContext.DocBase + readerContext.Reader.MaxDoc;
            }

            if (readerContext != null)
            {
                // We advanced to another segment:
                leafCollector = collector.GetLeafCollector(readerContext);
                leafCollector.SetScorer(score);
                docBase = readerContext.DocBase;
            }

            score.score = hit.Score;
            leafCollector.Collect(docID - docBase);
            hitUpto++;
        }

        TopDocs rescoredDocs = collector.GetTopDocs();
        // set scores from the original score docs
        if (Asserts.Enabled && !(hits.Length == rescoredDocs.ScoreDocs.Length))
            throw new InvalidOperationException("hits.length==rescoredDocs.scoreDocs.length");
        ScoreDoc[] rescoredDocsClone = (ScoreDoc[])rescoredDocs.ScoreDocs.Clone();
        Arrays.Sort(rescoredDocsClone, docIdComparator);
        for (int i = 0; i < rescoredDocsClone.Length; ++i)
        {
            rescoredDocsClone[i].Score = hits[i].Score;
        }

        return rescoredDocs;
    }

    public override Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID)
    {
        TopDocs oneHit = new TopDocs(new TotalHits(1, TotalHitsRelation.EqualTo), new ScoreDoc[] { new ScoreDoc(docID, firstPassExplanation.Value.FloatValue) });
        TopDocs hits = Rescore(searcher, oneHit, 1);
        if (Asserts.Enabled && !(hits.TotalHits.Value == 1))
            throw new InvalidOperationException("hits.totalHits.Value()==1");
        IList<Explanation> subs = new List<Explanation>();
        // Add first pass:
        Explanation first = Explanation.Match(firstPassExplanation.Value, "first pass score", firstPassExplanation);
        subs.Add(first);
        FieldDoc fieldDoc = (FieldDoc)hits.ScoreDocs[0];
        // Add sort values:
        SortField[] sortFields = sort.GetSort();
        for (int i = 0; i < sortFields.Length; i++)
        {
            subs.Add(Explanation.Match(0F, "sort field " + sortFields[i].ToString() + " value=" + JavaText.Format(fieldDoc.Fields.GetValue(i))));
        }

        // TODO: if we could ask the Sort to explain itself then
        // we wouldn't need the separate ExpressionRescorer...
        return Explanation.Match(0.0F, "sort field values for sort=" + sort.ToString(), subs);
    }
}
