using System.Text.RegularExpressions;

namespace Lucene.Analysis.Pattern;

public class PatternCaptureGroupFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternCaptureGroup";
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
