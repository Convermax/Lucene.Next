using WeightedFragInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// An implementation of FragmentsBuilder that outputs score-order fragments.
/// </summary>
public class ScoreOrderFragmentsBuilder : BaseFragmentsBuilder
{
    /// <summary>
    /// a constructor.
    /// </summary>
    public ScoreOrderFragmentsBuilder()
    {
    }

    /// <summary>
    /// a constructor.
    /// </summary>
    /// <param name="preTags">array of pre-tags for markup terms.</param>
    /// <param name="postTags">array of post-tags for markup terms.</param>
    public ScoreOrderFragmentsBuilder(string[] preTags, string[] postTags) : base(preTags, postTags)
    {
    }

    public ScoreOrderFragmentsBuilder(IBoundaryScanner bs) : base(bs)
    {
    }

    public ScoreOrderFragmentsBuilder(string[] preTags, string[] postTags, IBoundaryScanner bs) : base(preTags, postTags, bs)
    {
    }

    /// <summary>
    /// Sort by score the list of WeightedFragInfo
    /// </summary>
    public override IList<WeightedFragInfo> GetWeightedFragInfoList(IList<WeightedFragInfo> src)
    {
        Collections.Sort(src, new ScoreComparator());
        return src;
    }

    /// <summary>
    /// Comparator for <see cref="WeightedFragInfo"/> by boost, breaking ties by offset.
    /// </summary>
    public class ScoreComparator : IComparer<WeightedFragInfo>
    {
        public virtual int Compare(WeightedFragInfo o1, WeightedFragInfo o2)
        {
            if (o1.TotalBoost > o2.TotalBoost)
                return -1;
            else if (o1.TotalBoost < o2.TotalBoost)
                return 1;
            // if same score then check startOffset
            else
            {
                if (o1.StartOffset < o2.StartOffset)
                    return -1;
                else if (o1.StartOffset > o2.StartOffset)
                    return 1;
            }

            return 0;
        }
    }
}
