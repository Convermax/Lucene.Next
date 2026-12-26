using SubInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo.SubInfo;
using WeightedPhraseInfo = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A simple implementation of <see cref="FieldFragList"/>.
/// </summary>
public class SimpleFieldFragList : FieldFragList
{
    /// <summary>
    /// a constructor.
    /// </summary>
    /// <param name="fragCharSize">the length (number of chars) of a fragment</param>
    public SimpleFieldFragList(int fragCharSize) : base(fragCharSize)
    {
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.vectorhighlight.FieldFragList#add( int startOffset, int endOffset, List<WeightedPhraseInfo> phraseInfoList )
    */
    public override void Add(int startOffset, int endOffset, IList<WeightedPhraseInfo> phraseInfoList)
    {
        float totalBoost = 0;
        IList<SubInfo> subInfos = new List<SubInfo>();
        foreach (WeightedPhraseInfo phraseInfo in phraseInfoList)
        {
            subInfos.Add(new SubInfo(phraseInfo.Text, phraseInfo.TermsOffsets, phraseInfo.Seqnum, phraseInfo.Boost));
            totalBoost += phraseInfo.Boost;
        }

        FragInfos.Add(new WeightedFragInfo(startOffset, endOffset, subInfos, totalBoost));
    }
}
