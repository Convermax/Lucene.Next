using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Miscellaneous;

public sealed class KeywordRepeatFilter : TokenFilter
{
    private readonly KeywordAttribute keywordAttribute;
    private readonly PositionIncrementAttribute posIncAttr;
    private State state;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    public KeywordRepeatFilter(TokenStream input) : base(input)
    {
        keywordAttribute = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        posIncAttr = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

    public override bool IncrementToken()
    {
        if (state != null)
        {
            RestoreState(state);
            posIncAttr.SetPositionIncrement(0);
            keywordAttribute.SetKeyword(false);
            state = null;
            return true;
        }

        if (input.IncrementToken())
        {
            state = CaptureState();
            keywordAttribute.SetKeyword(true);
            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        state = null;
    }
}
