using SubInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo.SubInfo;
using TermInfo = Lucene.Search.VectorHighlight.FieldTermStack.TermInfo;
using WeightedPhraseInfo = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A weighted implementation of <see cref="FieldFragList"/>.
/// </summary>
public class WeightedFieldFragList : FieldFragList
{
    /// <summary>
    /// a constructor.
    /// </summary>
    /// <param name="fragCharSize">the length (number of chars) of a fragment</param>
    public WeightedFieldFragList(int fragCharSize) : base(fragCharSize)
    {
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.vectorhighlight.FieldFragList#add( int startOffset, int endOffset, List<WeightedPhraseInfo> phraseInfoList )
    */
    public override void Add(int startOffset, int endOffset, IList<WeightedPhraseInfo> phraseInfoList)
    {
        IList<SubInfo> tempSubInfos = new List<SubInfo>();
        IList<SubInfo> realSubInfos = new List<SubInfo>();
        HashSet<string> distinctTerms = new HashSet<string>();
        int length = 0;

        foreach (WeightedPhraseInfo phraseInfo in phraseInfoList)
        {
            float phraseTotalBoost = 0;
            foreach (TermInfo ti in phraseInfo.TermsInfos)
            {
                if (distinctTerms.Add(ti.Text))
                    phraseTotalBoost += ti.Weight * phraseInfo.Boost;
                length++;
            }

            tempSubInfos.Add(new SubInfo(phraseInfo.Text, phraseInfo.TermsOffsets, phraseInfo.Seqnum, phraseTotalBoost));
        }

        // We want that terms per fragment (length) is included into the weight. Otherwise a
        // one-word-query
        // would cause an equal weight for all fragments regardless of how much words they contain.
        // To avoid that fragments containing a high number of words possibly "outrank" more relevant
        // fragments
        // we "bend" the length with a standard-normalization a little bit.
        float norm = length * (1 / (float)Math.Sqrt(length));

        float totalBoost = 0;
        foreach (SubInfo tempSubInfo in tempSubInfos)
        {
            float subInfoBoost = tempSubInfo.Boost * norm;
            realSubInfos.Add(new SubInfo(tempSubInfo.Text, tempSubInfo.TermsOffsets, tempSubInfo.Seqnum, subInfoBoost));
            totalBoost += subInfoBoost;
        }

        FragInfos.Add(new WeightedFragInfo(startOffset, endOffset, realSubInfos, totalBoost));
    }
}
