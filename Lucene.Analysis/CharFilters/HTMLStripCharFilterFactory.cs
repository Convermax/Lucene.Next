using System.Text.RegularExpressions;

namespace Lucene.Analysis.CharFilters;

/// <summary>
/// Factory for <see cref="HTMLStripCharFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_html" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;charFilter class="solr.HTMLStripCharFilterFactory" escapedTags="a, title" /&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class HTMLStripCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "htmlStrip";
    internal readonly HashSet<string> escapedTags;
    internal static readonly Regex TAG_NAME_PATTERN = new Regex("[^\\s,]+", RegexOptions.Compiled);
    /// <summary>
    /// Creates a new HTMLStripCharFilterFactory
    /// </summary>
    public HTMLStripCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        escapedTags = GetSet(args, "escapedTags");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HTMLStripCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override HTMLStripCharFilter Create(TextReader input)
    {
        HTMLStripCharFilter charFilter;
        if (null == escapedTags)
        {
            charFilter = new HTMLStripCharFilter(input);
        }
        else
        {
            charFilter = new HTMLStripCharFilter(input, escapedTags);
        }

        return charFilter;
    }
}
