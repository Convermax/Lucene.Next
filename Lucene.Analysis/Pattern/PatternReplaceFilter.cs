using System.Text.RegularExpressions;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// A TokenFilter which applies a Pattern to each token in the stream, replacing match occurrences
/// with the specified replacement string.
/// </para>
/// <para>
/// <b>Note:</b> Depending on the input and the pattern used and the input TokenStream, this
/// TokenFilter may produce Tokens whose text is the empty string.
/// </para>
/// </summary>
/// <remarks>See <c>Pattern</c></remarks>
public sealed class PatternReplaceFilter : TokenFilter
{
    private readonly string replacement;
    private readonly bool all;
    private readonly bool ignoreKeywords;
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAtt;
    private readonly Matcher m;
    /// <summary>
    /// Constructs an instance to replace either the first, or all occurrences
    /// </summary>
    /// <param name="in">the TokenStream to process</param>
    /// <param name="p">the patterm to apply to each Token</param>
    /// <param name="replacement">the "replacement string" to substitute, if null a blank string will be used.
    ///     Note that this is not the literal string that will be used, '$' and '\' have special
    ///     meaning.</param>
    /// <param name="all">if true, all matches will be replaced otherwise just the first match.</param>
    /// <remarks>See <c>Matcher.QuoteReplacement</c></remarks>
    public PatternReplaceFilter(TokenStream @in, Regex p, string replacement, bool all) : this(@in, p, replacement, all, false)
    {
    }

    /// <summary>
    /// Constructs an instance to replace either the first, or all occurrences
    /// </summary>
    /// <param name="in">the TokenStream to process</param>
    /// <param name="p">the patterm to apply to each Token</param>
    /// <param name="replacement">the "replacement string" to substitute, if null a blank string will be used.
    ///     Note that this is not the literal string that will be used, '$' and '\' have special
    ///     meaning.</param>
    /// <param name="all">if true, all matches will be replaced otherwise just the first match.</param>
    /// <param name="ignoreKeywords">if true, tokens with KeywordAttribute set to true will not be processed</param>
    /// <remarks>See <c>Matcher.QuoteReplacement</c></remarks>
    public PatternReplaceFilter(TokenStream @in, Regex p, string replacement, bool all, bool ignoreKeywords) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAtt = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
        this.replacement = (null == replacement) ? "" : replacement;
        this.all = all;
        this.ignoreKeywords = ignoreKeywords;
        this.m = p.Matcher(termAtt);
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        if (ignoreKeywords && keywordAtt.IsKeyword())
        {
            return true;
        }

        m.Reset();
        if (m.Find())
        {
            // replaceAll/replaceFirst will reset() this previous find.
            string transformed = all ? m.ReplaceAll(replacement) : m.ReplaceFirst(replacement);
            termAtt.SetEmpty().Append(transformed);
        }

        return true;
    }
}
