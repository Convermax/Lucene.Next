using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// Collects hits for subsequent faceting. Once you've run a search and collect hits into this,
/// instantiate one of the <see cref="Facets"/> subclasses to do the facet counting. Use the <c>search</c>
/// utility methods to perform an "ordinary" search but also collect into a <see cref="ICollector"/>.
/// </summary>
public class FacetsCollector : SimpleCollector, ILeafCollector
{
    private LeafReaderContext context;
    private Scorable scorer;
    private int totalHits;
    private float[] scores;
    private readonly bool keepScores;
    private readonly IList<MatchingDocs> matchingDocs = new List<MatchingDocs>();
    private DocIdSetBuilder docsBuilder;

    /// <summary>
    /// Holds the documents that were matched in the <see cref="LeafReaderContext"/>. If scores were
    /// required, then <c>scores</c> is not null.
    /// </summary>
    /// <param name="Context">Context for this segment.</param>
    /// <param name="Bits">Which documents were seen.</param>
    /// <param name="TotalHits">Total number of hits</param>
    /// <param name="Scores">Non-sparse scores array.</param>
    public record MatchingDocs(LeafReaderContext Context, DocIdSet Bits, int TotalHits, float[] Scores)
    {
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public FacetsCollector() : this(false)
    {
    }

    /// <summary>
    /// Create this; if <c>keepScores</c> is true then a float[] is allocated to hold score of all
    /// hits.
    /// </summary>
    public FacetsCollector(bool keepScores)
    {
        this.keepScores = keepScores;
    }

    /// <summary>
    /// True if scores were saved.
    /// </summary>
    public bool KeepScores => keepScores;

    /// <summary>
    /// Returns the documents matched by the query, one <see cref="MatchingDocs"/> per visited segment.
    /// </summary>
    public virtual IList<MatchingDocs> GetMatchingDocs() => matchingDocs;

    public override void Collect(int doc)
    {
        docsBuilder.Grow(1).Add(doc);
        if (keepScores)
        {
            if (doc >= scores.Length)
            {
                float[] newScores = new float[ArrayUtil.Oversize(doc + 1, 4)];
                Array.Copy(scores, 0, newScores, 0, scores.Length);
                scores = newScores;
            }

            scores[doc] = scorer.Score();
        }

        totalHits++;
    }

    public override ScoreMode ScoreMode => keepScores ? ScoreMode.Complete : ScoreMode.CompleteNoScores;

    public sealed override void SetScorer(Scorable scorer)
    {
        this.scorer = scorer;
    }

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        if (Asserts.Enabled && !(docsBuilder == null))
            throw new InvalidOperationException("docsBuilder==null");
        docsBuilder = new DocIdSetBuilder(context.Reader.MaxDoc);
        totalHits = 0;
        if (keepScores)
        {
            scores = new float[64]; // some initial size
        }

        this.context = context;
    }

    public virtual void Finish()
    {
        DocIdSet bits;
        if (docsBuilder != null)
        {
            bits = docsBuilder.Build();
            docsBuilder = null;
        }
        else
        {
            bits = DocIdSet.Empty;
        }

        matchingDocs.Add(new MatchingDocs(this.context, bits, totalHits, scores));
        scores = null;
        context = null;
    }
}
