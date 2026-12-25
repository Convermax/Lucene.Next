using System.Text.RegularExpressions;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// Factory for <see cref="PatternReplaceFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ptnreplace" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.KeywordTokenizerFactory"/&gt;
///     &lt;filter class="solr.PatternReplaceFilterFactory" pattern="([^a-z])" replacement=""
///             replace="all"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="PatternReplaceFilter"/>
public class PatternReplaceFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "patternReplace";
    internal readonly Regex pattern;
    internal readonly string replacement;
    internal readonly bool replaceAll;
    internal readonly bool ignoreKeywords;
    /// <summary>
    /// Creates a new PatternReplaceFilterFactory
    /// </summary>
    public PatternReplaceFilterFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, "pattern");
        replacement = Get(args, "replacement");
        replaceAll = "all".Equals(Get(args, "replace", Arrays.AsList("all", "first"), "all"));
        ignoreKeywords = GetBoolean(args, "ignoreKeywords", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternReplaceFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PatternReplaceFilter Create(TokenStream input)
    {
        return new PatternReplaceFilter(input, pattern, replacement, replaceAll, ignoreKeywords);
    }
}
