using System.Text.RegularExpressions;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// Factory for <see cref="PatternCaptureGroupTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ptncapturegroup" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.KeywordTokenizerFactory"/&gt;
///     &lt;filter class="solr.PatternCaptureGroupFilterFactory" pattern="([^a-z])" preserve_original="true"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="PatternCaptureGroupTokenFilter"/>
public class PatternCaptureGroupFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "patternCaptureGroup";
    private readonly Regex pattern;
    private readonly bool preserveOriginal;
    public PatternCaptureGroupFilterFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, "pattern");
        preserveOriginal = args.ContainsKey("preserve_original") ? bool.Parse(args["preserve_original"]) : true;
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternCaptureGroupFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PatternCaptureGroupTokenFilter Create(TokenStream input)
    {
        return new PatternCaptureGroupTokenFilter(input, preserveOriginal, pattern);
    }
}
