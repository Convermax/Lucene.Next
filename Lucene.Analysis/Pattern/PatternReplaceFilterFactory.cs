using System.Text.RegularExpressions;

namespace Lucene.Analysis.Pattern;

public class PatternReplaceFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternReplace";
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
