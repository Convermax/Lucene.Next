using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis.Pattern;

public class PatternTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "pattern";
    public static readonly string PATTERN = "pattern";
    public static readonly string GROUP = "group";
    protected readonly Regex pattern;
    protected readonly int group;
    /// <summary>
    /// Creates a new PatternTokenizerFactory
    /// </summary>
    public PatternTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, PATTERN);
        group = GetInt(args, GROUP, -1);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Split the input using configured pattern
    /// </summary>
    public override PatternTokenizer Create(AttributeFactory factory)
    {
        return new PatternTokenizer(factory, pattern, group);
    }
}
