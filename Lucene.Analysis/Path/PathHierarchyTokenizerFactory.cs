using Lucene.Util;

namespace Lucene.Analysis.Path;

/// <summary>
/// <para>
/// Factory for <see cref="PathHierarchyTokenizer"/>.
/// </para>
/// <para>
/// This factory is typically configured for use only in the <c>index</c> Analyzer (or only
/// in the <c>query</c> Analyzer, but never both).
/// </para>
/// <para>
/// For example, in the configuration below a query for <c>Books/NonFic</c> will match
/// documents indexed with values like <c>Books/NonFic</c>, <c>Books/NonFic/Law</c>,
/// <c>Books/NonFic/Science/Physics</c>, etc. But it will not match documents indexed with
/// values like <c>Books</c>, or <c>Books/Fic</c>...
/// </para>
/// <code>
/// &lt;fieldType name="descendent_path" class="solr.TextField"&gt;
///   &lt;analyzer type="index"&gt;
///     &lt;tokenizer class="solr.PathHierarchyTokenizerFactory" delimiter="/" /&gt;
///   &lt;/analyzer&gt;
///   &lt;analyzer type="query"&gt;
///     &lt;tokenizer class="solr.KeywordTokenizerFactory" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// In this example however we see the opposite configuration, so that a query for <c>Books/NonFic/Science/Physics</c> would match documents containing <c>Books/NonFic</c>,
/// <c>Books/NonFic/Science</c>, or <c>Books/NonFic/Science/Physics</c>, but not <c>Books/NonFic/Science/Physics/Theory</c> or <c>Books/NonFic/Law</c>.
/// </para>
/// <code>
/// &lt;fieldType name="descendent_path" class="solr.TextField"&gt;
///   &lt;analyzer type="index"&gt;
///     &lt;tokenizer class="solr.KeywordTokenizerFactory" /&gt;
///   &lt;/analyzer&gt;
///   &lt;analyzer type="query"&gt;
///     &lt;tokenizer class="solr.PathHierarchyTokenizerFactory" delimiter="/" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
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
