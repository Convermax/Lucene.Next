using WeightedFragInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A simple implementation of FragmentsBuilder.
/// </summary>
public class SimpleFragmentsBuilder : BaseFragmentsBuilder
{
    /// <summary>
    /// a constructor.
    /// </summary>
    public SimpleFragmentsBuilder()
    {
    }

    /// <summary>
    /// a constructor.
    /// </summary>
    /// <param name="preTags">array of pre-tags for markup terms.</param>
    /// <param name="postTags">array of post-tags for markup terms.</param>
    public SimpleFragmentsBuilder(string[] preTags, string[] postTags) : base(preTags, postTags)
    {
    }

    public SimpleFragmentsBuilder(IBoundaryScanner bs) : base(bs)
    {
    }

    public SimpleFragmentsBuilder(string[] preTags, string[] postTags, IBoundaryScanner bs) : base(preTags, postTags, bs)
    {
    }

    /// <summary>
    /// do nothing. return the source list.
    /// </summary>
    public override IList<WeightedFragInfo> GetWeightedFragInfoList(IList<WeightedFragInfo> src)
    {
        return src;
    }
}
