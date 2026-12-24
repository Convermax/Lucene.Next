using Lucene.Util;

namespace Lucene.Analysis.Path;

public class PathHierarchyTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "pathHierarchy";
    private readonly char delimiter;
    private readonly char replacement;
    private readonly bool reverse;
    private readonly int skip;
    /// <summary>
    /// Creates a new PathHierarchyTokenizerFactory
    /// </summary>
    public PathHierarchyTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        delimiter = GetChar(args, "delimiter", PathHierarchyTokenizer.DEFAULT_DELIMITER);
        replacement = GetChar(args, "replace", delimiter);
        reverse = GetBoolean(args, "reverse", false);
        skip = GetInt(args, "skip", PathHierarchyTokenizer.DEFAULT_SKIP);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PathHierarchyTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        if (reverse)
        {
            return new ReversePathHierarchyTokenizer(factory, delimiter, replacement, skip);
        }

        return new PathHierarchyTokenizer(factory, delimiter, replacement, skip);
    }
}
