using System.Text.RegularExpressions;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// Factory for <see cref="PatternReplaceCharFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ptnreplace" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;charFilter class="solr.PatternReplaceCharFilterFactory"
///                    pattern="([^a-z])" replacement=""/&gt;
///     &lt;tokenizer class="solr.KeywordTokenizerFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: Solr 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class PatternReplaceCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "patternReplace";
    private readonly Regex pattern;
    private readonly string replacement;
    /// <summary>
    /// Creates a new PatternReplaceCharFilterFactory
    /// </summary>
    public PatternReplaceCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, "pattern");
        replacement = Get(args, "replacement", "");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternReplaceCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TextReader Create(TextReader input)
    {
        return new PatternReplaceCharFilter(pattern, replacement, input);
    }

    public override TextReader Normalize(TextReader input)
    {
        return Create(input);
    }
}
