using J2N;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Miscellaneous;

public sealed class SetKeywordMarkerFilter : KeywordMarkerFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly CharArraySet keywordSet;
    /// <summary>
    /// Create a new {@link SetKeywordMarkerFilter}, that marks the current token as a keyword if the
    /// tokens term buffer is contained in the given set via the {@link KeywordAttribute}.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    /// <param name = "keywordSet">the keywords set to lookup the current termbuffer</param>
    public SetKeywordMarkerFilter(TokenStream @in, CharArraySet keywordSet) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.keywordSet = Objects.RequireNonNull(keywordSet, "keywordSet");
    }

    protected override bool IsKeyword()
    {
        return keywordSet.Contains(termAtt.Buffer, 0, termAtt.Length);
    }
}
