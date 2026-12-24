using Lucene.Index;

namespace Lucene.Search;

public interface Collector
{
    /// <summary>
    /// Create a new {@link LeafCollector collector} to collect the given context.
    /// </summary>
    /// <param name = "context">next atomic reader context</param>
    LeafCollector GetLeafCollector(LeafReaderContext context);
    /// <summary>
    /// Indicates what features are required from the scorer.
    /// </summary>
    ScoreMode ScoreMode();
    /// <summary>
    /// Set the {@link Weight} that will be used to produce scorers that will feed {@link
    /// LeafCollector}s. This is typically useful to have access to {@link Weight#count} from {@link
    /// Collector#getLeafCollector}.
    /// </summary>
    void SetWeight(Weight weight)
    {
    }
}
