using System.Text.RegularExpressions;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Marks terms as keywords via the <see cref="IKeywordAttribute"/>. Each token that matches the provided
/// pattern is marked as a keyword by setting <c>KeywordAttribute.SetKeyword(bool)</c> to <c>true</c>.
/// </summary>
public sealed class PatternKeywordMarkerFilter : KeywordMarkerFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly Matcher matcher;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Miscellaneous.PatternKeywordMarkerFilter"/>, that marks the current token as a keyword if
    /// the tokens term buffer matches the provided <c>Pattern</c> via the <see cref="IKeywordAttribute"/>.
    /// </summary>
    /// <param name="in">TokenStream to filter</param>
    /// <param name="pattern">the pattern to apply to the incoming term buffer</param>
    public PatternKeywordMarkerFilter(TokenStream @in, Regex pattern) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.matcher = pattern.Matcher("");
    }

    protected override bool IsKeyword()
    {
        matcher.Reset(termAtt);
        return matcher.Matches();
    }
}
