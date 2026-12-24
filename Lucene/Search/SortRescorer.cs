using Lucene.Index;
using static Lucene.Search.TotalHits;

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
        ScoreDoc[] hits = (ScoreDoc[])firstPassTopDocs.scoreDocs.Clone();
        IComparer<ScoreDoc> docIdComparator = Comparator.ComparingInt<ScoreDoc>((sd) => sd.doc);
        Arrays.Sort(hits, docIdComparator);
        IList<LeafReaderContext> leaves = searcher.GetIndexReader().Leaves();
        TopFieldCollector collector = new TopFieldCollectorManager(sort, topN, null, int.MaxValue).NewCollector();
        // Now merge sort docIDs from hits, with reader's leaves:
        int hitUpto = 0;
        int readerUpto = -1;
        int endDoc = 0;
        int docBase = 0;
        LeafCollector leafCollector = null;
        SimpleScorable score = new SimpleScorable();
        while (hitUpto < hits.Length)
        {
            ScoreDoc hit = hits[hitUpto];
            int docID = hit.doc;
            LeafReaderContext readerContext = null;
            while (docID >= endDoc)
            {
                readerUpto++;
                readerContext = leaves[readerUpto];
                endDoc = readerContext.docBase + readerContext.Reader().MaxDoc();
            }

            if (readerContext != null)
            {
                // We advanced to another segment:
                leafCollector = collector.GetLeafCollector(readerContext);
                leafCollector.SetScorer(score);
                docBase = readerContext.docBase;
            }

            score.score = hit.score;
            leafCollector.Collect(docID - docBase);
            hitUpto++;
        }

        TopDocs rescoredDocs = collector.TopDocs();
        // set scores from the original score docs
        if (Asserts.Enabled && !(hits.Length == rescoredDocs.scoreDocs.Length))
            throw new InvalidOperationException("hits.length==rescoredDocs.scoreDocs.length");
        ScoreDoc[] rescoredDocsClone = (ScoreDoc[])rescoredDocs.scoreDocs.Clone();
        Arrays.Sort(rescoredDocsClone, docIdComparator);
        for (int i = 0; i < rescoredDocsClone.Length; ++i)
        {
            rescoredDocsClone[i].score = hits[i].score;
        }

        return rescoredDocs;
    }

    public override Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID)
    {
        TopDocs oneHit = new TopDocs(new TotalHits(1, Relation.EQUAL_TO), new ScoreDoc[] { new ScoreDoc(docID, firstPassExplanation.GetValue().FloatValue()) });
        TopDocs hits = Rescore(searcher, oneHit, 1);
        if (Asserts.Enabled && !(hits.totalHits.value == 1))
            throw new InvalidOperationException("hits.totalHits.Value()==1");
        IList<Explanation> subs = new List<Explanation>();
        // Add first pass:
        Explanation first = Explanation.Match(firstPassExplanation.GetValue(), "first pass score", firstPassExplanation);
        subs.Add(first);
        FieldDoc fieldDoc = (FieldDoc)hits.scoreDocs[0];
        // Add sort values:
        SortField[] sortFields = sort.GetSort();
        for (int i = 0; i < sortFields.Length; i++)
        {
            subs.Add(Explanation.Match(0F, "sort field " + sortFields[i].ToString() + " value=" + JavaText.Format(fieldDoc.fields.GetValue(i))));
        }

        // TODO: if we could ask the Sort to explain itself then
        // we wouldn't need the separate ExpressionRescorer...
        return Explanation.Match(0.0F, "sort field values for sort=" + sort.ToString(), subs);
    }
}
