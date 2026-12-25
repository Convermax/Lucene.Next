using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="WordDelimiterFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_wd" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.WordDelimiterFilterFactory" protected="protectedword.txt"
///             preserveOriginal="0" splitOnNumerics="1" splitOnCaseChange="1"
///             catenateWords="0" catenateNumbers="0" catenateAll="0"
///             generateWordParts="1" generateNumberParts="1" stemEnglishPossessive="1"
///             types="wdfftypes.txt" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Deprecated: Use <see cref="WordDelimiterGraphFilterFactory"/> instead: it produces a correct token
///     graph so that e.g. <see cref="Lucene.Search.PhraseQuery"/> works correctly when it's used in the search time
///     analyzer.</para>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
[Obsolete("Obsolete")]
public class WordDelimiterFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    private static readonly int CATENATE_ALL = WordDelimiterFilter.CATENATE_ALL;
    private static readonly int CATENATE_NUMBERS = WordDelimiterFilter.CATENATE_NUMBERS;
    private static readonly int CATENATE_WORDS = WordDelimiterFilter.CATENATE_WORDS;
    private static readonly int GENERATE_NUMBER_PARTS = WordDelimiterFilter.GENERATE_NUMBER_PARTS;
    private static readonly int GENERATE_WORD_PARTS = WordDelimiterFilter.GENERATE_WORD_PARTS;
    private static readonly int PRESERVE_ORIGINAL = WordDelimiterFilter.PRESERVE_ORIGINAL;
    private static readonly int SPLIT_ON_CASE_CHANGE = WordDelimiterFilter.SPLIT_ON_CASE_CHANGE;
    private static readonly int SPLIT_ON_NUMERICS = WordDelimiterFilter.SPLIT_ON_NUMERICS;
    private static readonly int STEM_ENGLISH_POSSESSIVE = WordDelimiterFilter.STEM_ENGLISH_POSSESSIVE;
    private const byte ALPHA = WordDelimiterFilter.ALPHA;
    private const byte ALPHANUM = WordDelimiterFilter.ALPHANUM;
    private const byte DIGIT = WordDelimiterFilter.DIGIT;
    private const byte LOWER = WordDelimiterFilter.LOWER;
    private const byte SUBWORD_DELIM = WordDelimiterFilter.SUBWORD_DELIM;
    private const byte UPPER = WordDelimiterFilter.UPPER;
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "wordDelimiter";
    public static readonly string PROTECTED_TOKENS = "protected";
    public static readonly string TYPES = "types";
    private readonly string wordFiles;
    private readonly string types;
    private readonly int flags;
    internal byte[] typeTable = null;
    private CharArraySet protectedWords = null;
    /// <summary>
    /// Creates a new WordDelimiterFilterFactory
    /// </summary>
    public WordDelimiterFilterFactory(Dictionary<string, string> args) : base(args)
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

        wordFiles = Get(args, PROTECTED_TOKENS);
        types = Get(args, TYPES);
        this.flags = flags;
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public WordDelimiterFilterFactory()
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
        return new WordDelimiterFilter(input, typeTable == null ? WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE : typeTable, flags, protectedWords);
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
