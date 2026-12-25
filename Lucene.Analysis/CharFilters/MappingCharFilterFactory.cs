using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis.CharFilters;

/// <summary>
/// Factory for <see cref="MappingCharFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_map" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;charFilter class="solr.MappingCharFilterFactory" mapping="mapping.txt"/&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: Solr 1.4</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class MappingCharFilterFactory : CharFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "mapping";
    protected NormalizeCharMap normMap;
    private readonly string mapping;
    /// <summary>
    /// Creates a new MappingCharFilterFactory
    /// </summary>
    public MappingCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        mapping = Get(args, "mapping");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public MappingCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (mapping != null)
        {
            IList<string> wlist = null;
            IList<string> files = SplitFileNames(mapping);
            wlist = new List<string>();
            foreach (string file in files)
            {
                IList<string> lines = GetLines(loader, file.Trim());
                wlist.AddAll(lines);
            }

            NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
            ParseRules(wlist, builder);
            normMap = builder.Build();
            if (normMap.map == null)
            {
                // if the inner FST is null, it means it accepts nothing (e.g. the file is empty)
                // so just set the whole map to null
                normMap = null;
            }
        }
    }

    public override TextReader Create(TextReader input)
    {
        // if the map is null, it means there's actually no mappings... just return the original stream
        // as there is nothing to do here.
        return normMap == null ? input : new MappingCharFilter(normMap, input);
    }

    public override TextReader Normalize(TextReader input)
    {
        return Create(input);
    }

    // "source" => "target"
    private static readonly Regex p = new Regex("\"(.*)\"\\s*=>\\s*\"(.*)\"\\s*$", RegexOptions.Compiled);
    protected virtual void ParseRules(IList<string> rules, NormalizeCharMap.Builder builder)
    {
        foreach (string rule in rules)
        {
            Matcher m = p.Matcher(rule);
            if (!m.Find())
                throw new ArgumentException("Invalid Mapping Rule : [" + rule + "], file = " + mapping);
            builder.Add(ParseString(m.Group(1)), ParseString(m.Group(2)));
        }
    }

    internal char[] @out = new char[256];
    protected internal virtual string ParseString(string s)
    {
        int readPos = 0;
        int len = s.Length;
        int writePos = 0;
        while (readPos < len)
        {
            char c = s.CharAt(readPos++);
            if (c == '\\')
            {
                if (readPos >= len)
                    throw new ArgumentException("Invalid escaped char in [" + s + "]");
                c = s.CharAt(readPos++);
                switch (c)
                {
                    case '\\':
                        c = '\\';
                        break;
                    case '"':
                        c = '"';
                        break;
                    case 'n':
                        c = '\n';
                        break;
                    case 't':
                        c = '\t';
                        break;
                    case 'r':
                        c = '\r';
                        break;
                    case 'b':
                        c = '\b';
                        break;
                    case 'f':
                        c = '\f';
                        break;
                    case 'u':
                        if (readPos + 3 >= len)
                            throw new ArgumentException("Invalid escaped char in [" + s + "]");
                        c = (char)Convert.ToInt32(s.Substring(readPos, 4), 16);
                        readPos += 4;
                        break;
                }
            }

            @out[writePos++] = c;
        }

        return new string(@out, 0, writePos);
    }
}
