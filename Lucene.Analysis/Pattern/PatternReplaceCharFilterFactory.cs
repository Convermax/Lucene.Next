using System.Text.RegularExpressions;

namespace Lucene.Analysis.Pattern;

public class PatternReplaceCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternReplace";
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
