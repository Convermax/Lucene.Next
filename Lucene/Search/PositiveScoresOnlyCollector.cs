using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <c>Collector</c> implementation which wraps another <c>Collector</c> and makes sure only
/// documents with scores &gt; 0 are collected.
/// </summary>
public class PositiveScoresOnlyCollector : FilterCollector
{
    public PositiveScoresOnlyCollector(Collector @in) : base(@in)
    {
    }

    public override LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        return ScoreCachingWrappingScorer.Wrap(new AnonymousFilterLeafCollector(base.GetLeafCollector(context)));
    }

    private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
    {
        private Scorable scorer;

        public AnonymousFilterLeafCollector(LeafCollector @in) : base(@in)
        {
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            @in.SetScorer(scorer);
        }

        public override void Collect(int doc)
        {
            if (scorer.Score() > 0)
            {
                @in.Collect(doc);
            }
        }
    }
}
