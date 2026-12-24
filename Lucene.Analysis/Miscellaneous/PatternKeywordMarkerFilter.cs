using System.Text.RegularExpressions;
using J2N;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Miscellaneous;

public sealed class PatternKeywordMarkerFilter : KeywordMarkerFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly Matcher matcher;
    /// <summary>
    /// Create a new {@link PatternKeywordMarkerFilter}, that marks the current token as a keyword if
    /// the tokens term buffer matches the provided {@link Pattern} via the {@link KeywordAttribute}.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    /// <param name = "pattern">the pattern to apply to the incoming term buffer</param>
    public PatternKeywordMarkerFilter(TokenStream @in, Regex pattern) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.matcher = pattern.Matcher("");
    }

    protected override bool IsKeyword()
    {
        matcher.Reset(termAtt);
        return matcher.Matches();
    }
}
