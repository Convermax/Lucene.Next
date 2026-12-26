using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.Highlight;

/// <summary>
/// One, or several overlapping tokens, along with the score(s) and the scope of the original text.
/// </summary>
public class TokenGroup
{
    private static readonly int MaxNumTokensPerGroup = 50;

    private float[] scores = new float[MaxNumTokensPerGroup];
    private int numTokens = 0;
    private int startOffset = 0;
    private int endOffset = 0;
    private float tot;
    private int matchStartOffset;
    private int matchEndOffset;

    private IOffsetAttribute offsetAtt;

    public TokenGroup(TokenStream tokenStream)
    {
        offsetAtt = tokenStream.AddAttribute<IOffsetAttribute>();
        tokenStream.AddAttribute<ICharTermAttribute>();
    }

    internal virtual void AddToken(float score)
    {
        if (numTokens < MaxNumTokensPerGroup)
        {
            int termStartOffset = offsetAtt.StartOffset;
            int termEndOffset = offsetAtt.EndOffset;
            if (numTokens == 0)
            {
                startOffset = matchStartOffset = termStartOffset;
                endOffset = matchEndOffset = termEndOffset;
                tot += score;
            }
            else
            {
                startOffset = Math.Min(startOffset, termStartOffset);
                endOffset = Math.Max(endOffset, termEndOffset);
                if (score > 0)
                {
                    if (tot == 0)
                    {
                        matchStartOffset = termStartOffset;
                        matchEndOffset = termEndOffset;
                    }
                    else
                    {
                        matchStartOffset = Math.Min(matchStartOffset, termStartOffset);
                        matchEndOffset = Math.Max(matchEndOffset, termEndOffset);
                    }

                    tot += score;
                }
            }

            scores[numTokens] = score;
            numTokens++;
        }
    }

    internal virtual bool IsDistinct => offsetAtt.StartOffset >= endOffset;

    internal virtual void Clear()
    {
        numTokens = 0;
        tot = 0;
    }

    /// <param name="index">a value between 0 and numTokens -1</param>
    /// <returns>the "n"th score</returns>
    public virtual float GetScore(int index)
    {
        return scores[index];
    }

    /// <returns>the earliest start offset in the original text of a matching token in this group (score
    ///     &gt; 0), or if there are none then the earliest offset of any token in the group.</returns>
    public virtual int StartOffset => matchStartOffset;

    /// <returns>the latest end offset in the original text of a matching token in this group (score
    ///     &gt; 0), or if there are none then <see cref="EndOffset"/>.</returns>
    public virtual int EndOffset => matchEndOffset;

    /// <returns>the number of tokens in this group</returns>
    public virtual int NumTokens => numTokens;

    /// <returns>all tokens' scores summed up</returns>
    public virtual float TotalScore => tot;
}
