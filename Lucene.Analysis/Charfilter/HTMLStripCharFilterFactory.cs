using System.Text.RegularExpressions;
using J2N;

namespace Lucene.Analysis.Charfilter;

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
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HTMLStripCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override HTMLStripCharFilter Create(System.IO.TextReader input)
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
