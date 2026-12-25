using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// This TokenFilter emits each incoming token twice once as keyword and once non-keyword, in other
/// words once with <c>KeywordAttribute.SetKeyword(bool)</c> set to <c>true</c> and once
/// set to <c>false</c>. This is useful if used with a stem filter that respects the <see cref="IKeywordAttribute"/> to index the stemmed and the un-stemmed version of a term into the same field.
/// </summary>
public sealed class KeywordRepeatFilter : TokenFilter
{
    private readonly IKeywordAttribute keywordAttribute;
    private readonly IPositionIncrementAttribute posIncAttr;
    private State state;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    public KeywordRepeatFilter(TokenStream input) : base(input)
    {
        keywordAttribute = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
        posIncAttr = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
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
