namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="KeywordRepeatFilter"/>.
/// </para>
/// <para>
/// Since <see cref="KeywordRepeatFilter"/> emits two tokens for every input token, and any tokens that
/// aren't transformed later in the analysis chain will be in the document twice. Therefore, consider
/// adding <see cref="RemoveDuplicatesTokenFilterFactory"/> later in the analysis chain.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 4.3.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public sealed class KeywordRepeatFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keywordRepeat";
    /// <summary>
    /// Creates a new KeywordRepeatFilterFactory
    /// </summary>
    public KeywordRepeatFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeywordRepeatFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new KeywordRepeatFilter(input);
    }
}
