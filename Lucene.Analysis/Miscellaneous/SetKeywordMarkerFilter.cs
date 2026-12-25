using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Marks terms as keywords via the <see cref="IKeywordAttribute"/>. Each token contained in the provided
/// set is marked as a keyword by setting <c>KeywordAttribute.SetKeyword(bool)</c> to <c>true</c>.
/// </summary>
public sealed class SetKeywordMarkerFilter : KeywordMarkerFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly CharArraySet keywordSet;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Miscellaneous.SetKeywordMarkerFilter"/>, that marks the current token as a keyword if the
    /// tokens term buffer is contained in the given set via the <see cref="IKeywordAttribute"/>.
    /// </summary>
    /// <param name="in">TokenStream to filter</param>
    /// <param name="keywordSet">the keywords set to lookup the current termbuffer</param>
    public SetKeywordMarkerFilter(TokenStream @in, CharArraySet keywordSet) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.keywordSet = Objects.RequireNonNull(keywordSet, "keywordSet");
    }

    protected override bool IsKeyword()
    {
        return keywordSet.Contains(termAtt.Buffer, 0, termAtt.Length);
    }
}
