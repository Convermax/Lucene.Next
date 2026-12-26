using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.Suggest.Analyzing;

/// <summary>
/// <para>
/// Like <see cref="StopFilter"/> except it will not remove the last token if that token was not followed
/// by some token separator. For example, a query 'find the' would preserve the 'the' since it was
/// not followed by a space or punctuation or something, and mark it KEYWORD so future stemmers won't
/// touch it either while a query like "find the popsicle' would remove 'the' as a stopword.
/// </para>
/// <para>
/// Normally you'd use the ordinary <see cref="StopFilter"/> in your indexAnalyzer and then this class
/// in your queryAnalyzer, when using one of the analyzing suggesters.
/// </para>
/// </summary>
public sealed class SuggestStopFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IKeywordAttribute keywordAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly CharArraySet stopWords;

    private State endState;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SuggestStopFilter(TokenStream input, CharArraySet stopWords) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>();
        posIncAtt = AddAttribute<IPositionIncrementAttribute>();
        keywordAtt = AddAttribute<IKeywordAttribute>();
        offsetAtt = AddAttribute<IOffsetAttribute>();
        this.stopWords = stopWords;
    }

    public override void Reset()
    {
        base.Reset();
        endState = null;
    }

    public override void End()
    {
        if (endState == null)
        {
            base.End();
        }
        else
        {
            // NOTE: we already called .end() from our .next() when
            // the stream was complete, so we do not call
            // super.end() here
            RestoreState(endState);
        }
    }

    public override bool IncrementToken()
    {
        if (endState != null)
        {
            return false;
        }

        if (!input.IncrementToken())
        {
            return false;
        }

        int skippedPositions = 0;
        while (true)
        {
            if (stopWords.Contains(termAtt.Buffer, 0, termAtt.Length))
            {
                int posInc = posIncAtt.PositionIncrement;
                int endOffset = offsetAtt.EndOffset;
                // This token may be a stopword, if it's not end:
                State sav = CaptureState();
                if (input.IncrementToken())
                {
                    // It was a stopword; skip it
                    skippedPositions += posInc;
                }
                else
                {
                    ClearAttributes();
                    input.End();
                    endState = CaptureState();
                    int finalEndOffset = offsetAtt.EndOffset;
                    if (Asserts.Enabled && !(finalEndOffset >= endOffset))
                        throw new InvalidOperationException("finalEndOffset>=endOffset");
                    if (finalEndOffset > endOffset)
                    {
                        // OK there was a token separator after the
                        // stopword, so it was a stopword
                        return false;
                    }
                    else
                    {
                        // No token separator after final token that
                        // looked like a stop-word; don't filter it:
                        RestoreState(sav);
                        posIncAtt.PositionIncrement = skippedPositions + posIncAtt.PositionIncrement;
                        keywordAtt.IsKeyword = true;
                        return true;
                    }
                }
            }
            else
            {
                // Not a stopword; return the current token:
                posIncAtt.PositionIncrement = skippedPositions + posIncAtt.PositionIncrement;
                return true;
            }
        }
    }
}
