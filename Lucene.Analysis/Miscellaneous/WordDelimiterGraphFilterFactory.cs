using System.Text.RegularExpressions;
using Lucene.Util;
using static Lucene.Analysis.Miscellaneous.WordDelimiterGraphFilter;
using static Lucene.Analysis.Miscellaneous.WordDelimiterIterator;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="WordDelimiterGraphFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_wd" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.WordDelimiterGraphFilterFactory" protected="protectedword.txt"
///             preserveOriginal="0" splitOnNumerics="1" splitOnCaseChange="1"
///             catenateWords="0" catenateNumbers="0" catenateAll="0"
///             generateWordParts="1" generateNumberParts="1" stemEnglishPossessive="1"
///             types="wdfftypes.txt" ignoreKeywords="0" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 6.5.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class WordDelimiterGraphFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "wordDelimiterGraph";
    public static readonly string PROTECTED_TOKENS = "protected";
    public static readonly string TYPES = "types";
    public static readonly string OFFSETS = "adjustOffsets";
    private readonly string wordFiles;
    private readonly string types;
    private readonly int flags;
    internal byte[] typeTable = null;
    private CharArraySet protectedWords = null;
    private readonly bool adjustOffsets;
    /// <summary>
    /// Creates a new WordDelimiterGraphFilterFactory
    /// </summary>
    public WordDelimiterGraphFilterFactory(Dictionary<string, string> args) : base(args)
    {
        int flags = 0;
        if (GetInt(args, "generateWordParts", 1) != 0)
        {
            flags |= GENERATE_WORD_PARTS;
        }

        if (GetInt(args, "generateNumberParts", 1) != 0)
        {
            flags |= GENERATE_NUMBER_PARTS;
        }

        if (GetInt(args, "catenateWords", 0) != 0)
        {
            flags |= CATENATE_WORDS;
        }

        if (GetInt(args, "catenateNumbers", 0) != 0)
        {
            flags |= CATENATE_NUMBERS;
        }

        if (GetInt(args, "catenateAll", 0) != 0)
        {
            flags |= CATENATE_ALL;
        }

        if (GetInt(args, "splitOnCaseChange", 1) != 0)
        {
            flags |= SPLIT_ON_CASE_CHANGE;
        }

        if (GetInt(args, "splitOnNumerics", 1) != 0)
        {
            flags |= SPLIT_ON_NUMERICS;
        }

        if (GetInt(args, "preserveOriginal", 0) != 0)
        {
            flags |= PRESERVE_ORIGINAL;
        }

        if (GetInt(args, "stemEnglishPossessive", 1) != 0)
        {
            flags |= STEM_ENGLISH_POSSESSIVE;
        }

        if (GetInt(args, "ignoreKeywords", 0) != 0)
        {
            flags |= IGNORE_KEYWORDS;
        }

        wordFiles = Get(args, PROTECTED_TOKENS);
        types = Get(args, TYPES);
        this.flags = flags;
        this.adjustOffsets = GetBoolean(args, OFFSETS, true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public WordDelimiterGraphFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (wordFiles != null)
        {
            protectedWords = GetWordSet(loader, wordFiles, false);
        }

        if (types != null)
        {
            IList<string> files = SplitFileNames(types);
            IList<string> wlist = new List<string>();
            foreach (string file in files)
            {
                IList<string> lines = GetLines(loader, file.Trim());
                wlist.AddAll(lines);
            }

            typeTable = ParseTypes(wlist);
        }
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new WordDelimiterGraphFilter(input, adjustOffsets, typeTable == null ? WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE : typeTable, flags, protectedWords);
    }

    // source => type
    private static readonly Regex TYPE_PATTERN = new Regex("(.*)\\s*=>\\s*(.*)\\s*$", RegexOptions.Compiled);
    // parses a list of MappingCharFilter style rules into a custom byte[] type table
    private byte[] ParseTypes(IList<string> rules)
    {
        SortedDictionary<char, byte> typeMap = new TreeMap<char, byte>();
        foreach (string rule in rules)
        {
            Matcher m = TYPE_PATTERN.Matcher(rule);
            if (!m.Find())
                throw new ArgumentException("Invalid Mapping Rule : [" + rule + "]");
            string lhs = ParseString(m.Group(1).Trim());
            byte? rhs = ParseType(m.Group(2).Trim());
            if (lhs.Length != 1)
                throw new ArgumentException("Invalid Mapping Rule : [" + rule + "]. Only a single character is allowed.");
            if (rhs == null)
                throw new ArgumentException("Invalid Mapping Rule : [" + rule + "]. Illegal type.");
            typeMap.Put(lhs.CharAt(0), rhs.Value);
        }

        // ensure the table is always at least as big as DEFAULT_WORD_DELIM_TABLE for performance
        byte[] types = new byte[Math.Max(typeMap.LastKey() + 1, WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE.Length)];
        for (int i = 0; i < types.Length; i++)
            types[i] = WordDelimiterIterator.GetType(i);
        foreach (KeyValuePair<char, byte> mapping in typeMap.EntrySet())
            types[mapping.GetKey()] = mapping.GetValue();
        return types;
    }

    private byte? ParseType(string s)
    {
        if (s.Equals("LOWER"))
            return LOWER;
        else if (s.Equals("UPPER"))
            return UPPER;
        else if (s.Equals("ALPHA"))
            return ALPHA;
        else if (s.Equals("DIGIT"))
            return DIGIT;
        else if (s.Equals("ALPHANUM"))
            return ALPHANUM;
        else if (s.Equals("SUBWORD_DELIM"))
            return SUBWORD_DELIM;
        else
            return null;
    }

    internal char[] @out = new char[256];
    private string ParseString(string s)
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
                        c = (char)Convert.ToInt16(s.Substring(readPos, 4), 16);
                        readPos += 4;
                        break;
                }
            }

            @out[writePos++] = c;
        }

        return new string(@out, 0, writePos);
    }
}
