using Lucene.Analysis;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Search.Suggest.Documents.TopSuggestDocs;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// <see cref="Lucene.Search.ICollector"/> that collects completion and score, along with
/// document id
/// </para>
/// <para>
/// Non scoring collector that collect completions in order of their pre-computed scores.
/// </para>
/// <para>
/// NOTE: One document can be collected multiple times if a document is matched for multiple
/// unique completions for a given query
/// </para>
/// <para>
/// Subclasses should only override <see cref="TopSuggestDocsCollector.Collect(int, string, string, float)"/>.
/// </para>
/// <para>
/// NOTE: <see cref="SimpleCollector.SetScorer(Lucene.Search.Scorable)"/> and <see cref="Collect(int)"/> is not
/// used
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TopSuggestDocsCollector : SimpleCollector, ILeafCollector
{
    private readonly PriorityQueue<SuggestScoreDoc> priorityQueue;
    private readonly int num;

    /// <summary>
    /// Only set if we are deduplicating hits: holds all per-segment hits until the end, when we dedup
    /// them
    /// </summary>
    private readonly IList<SuggestScoreDoc> pendingResults;

    /// <summary>
    /// Only set if we are deduplicating hits: holds all surface forms seen so far in the current
    /// segment
    /// </summary>
    internal readonly CharArraySet seenSurfaceForms;

    /// <summary>
    /// Document base offset for the current Leaf
    /// </summary>
    protected int docBase;

    /// <summary>
    /// <para>
    /// Sole constructor
    /// </para>
    /// <para>
    /// Collects at most <c>num</c> completions with corresponding document and weight
    /// </para>
    /// </summary>
    public TopSuggestDocsCollector(int num, bool skipDuplicates)
    {
        if (num <= 0)
        {
            throw new ArgumentException("'num' must be > 0");
        }

        this.num = num;
        this.priorityQueue = PriorityQueue.UsingComparator(num, SuggestScoreDocComparator);
        if (skipDuplicates)
        {
            seenSurfaceForms = new CharArraySet(num, false);
            pendingResults = new List<SuggestScoreDoc>(num);
        }
        else
        {
            seenSurfaceForms = null;
            pendingResults = null;
        }
    }

    /// <summary>
    /// Returns true if duplicates are filtered out
    /// </summary>
    protected internal virtual bool DoSkipDuplicates()
    {
        return seenSurfaceForms != null;
    }

    /// <summary>
    /// Returns the number of results to be collected
    /// </summary>
    public virtual int CountToCollect => num;

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        docBase = context.DocBase;
    }

    public virtual void Finish()
    {
        if (seenSurfaceForms != null)
        {
            // doesn't need to be sorted now, it is sorted in the get() method
            foreach (SuggestScoreDoc hit in priorityQueue)
            {
                pendingResults.Add(hit);
            }
            priorityQueue.Clear();

            // Deduplicate all hits: we already dedup'd efficiently within each segment by
            // truncating the FST top paths search, but across segments there may still be dups:
            seenSurfaceForms.Clear();
        }
    }

    /// <summary>
    /// <para>
    /// Called for every matched completion, similar to <see cref="Lucene.Search.ILeafCollector.Collect(int)"/> but for completions.
    /// </para>
    /// <para>
    /// NOTE: collection at the leaf level is guaranteed to be in descending order of score
    /// </para>
    /// </summary>
    public virtual void Collect(int docID, string key, string context, float score)
    {
        SuggestScoreDoc current = new SuggestScoreDoc(docBase + docID, key, context, score);
        if (current == priorityQueue.InsertWithOverflow(current))
        {
            // if the current SuggestScoreDoc has overflown from pq,
            // we can assume all of the successive collections from
            // this leaf will be overflown as well
            // TODO: reuse the overflow instance?
            throw new CollectionTerminatedException();
        }
    }

    /// <summary>
    /// Returns at most <c>num</c> Top scoring <see cref="Lucene.Search.Suggest.Documents.TopSuggestDocs"/>s
    /// </summary>
    public virtual TopSuggestDocs Get()
    {
        SuggestScoreDoc[] suggestScoreDocs;

        if (seenSurfaceForms != null)
        {
            if (Asserts.Enabled && !seenSurfaceForms.IsEmpty())
                throw new InvalidOperationException("seenSurfaceForms.IsEmpty()");
            // TODO: we could use a priority queue here to make cost O(N * log(num)) instead of O(N *
            // log(N)), where N = O(num *
            // numSegments), but typically numSegments is smallish and num is smallish so this won't
            // matter much in practice:
            Collections.Sort(pendingResults, Comparer<SuggestScoreDoc>.Create((a, b) =>
            {
                // sort by higher score
                int cmp = FloatUtils.Compare(b.Score, a.Score);
                if (cmp == 0)
                {
                    // tie-break by completion key
                    cmp = Lookup.CharsequenceComparator.Compare(a.Key, b.Key);
                    if (cmp == 0)
                    {
                        // prefer smaller doc id, in case of a tie
                        cmp = a.Doc.CompareTo(b.Doc);
                    }
                }

                return cmp;
            }));

            IList<SuggestScoreDoc> hits = new List<SuggestScoreDoc>();

            foreach (SuggestScoreDoc hit in pendingResults)
            {
                if (seenSurfaceForms.Add(hit.Key))
                {
                    hits.Add(hit);
                    if (hits.Count == num)
                    {
                        break;
                    }
                }
            }

            suggestScoreDocs = hits.ToArray();
        }
        else
        {
            suggestScoreDocs = priorityQueue.DrainToArrayHighestFirst(size => new SuggestScoreDoc[size]);
        }

        if (suggestScoreDocs.Length > 0)
        {
            return new TopSuggestDocs(new TotalHits(suggestScoreDocs.Length, TotalHitsRelation.EqualTo), suggestScoreDocs);
        }
        else
        {
            return TopSuggestDocs.Empty;
        }
    }

    /// <summary>
    /// Ignored
    /// </summary>
    public override void Collect(int doc)
    {
        // {@link #collect(int, CharSequence, CharSequence, long)} is used
        // instead
    }

    /// <summary>
    /// Ignored
    /// </summary>
    public override ScoreMode ScoreMode => ScoreMode.Complete;
}
