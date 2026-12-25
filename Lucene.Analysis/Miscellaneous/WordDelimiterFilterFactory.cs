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
    private static readonly int CatenateAll = WordDelimiterFilter.CatenateAll;
    private static readonly int CatenateNumbers = WordDelimiterFilter.CatenateNumbers;
    private static readonly int CatenateWords = WordDelimiterFilter.CatenateWords;
    private static readonly int GenerateNumberParts = WordDelimiterFilter.GenerateNumberParts;
    private static readonly int GenerateWordParts = WordDelimiterFilter.GenerateWordParts;
    private static readonly int PreserveOriginal = WordDelimiterFilter.PreserveOriginal;
    private static readonly int SplitOnCaseChange = WordDelimiterFilter.SplitOnCaseChange;
    private static readonly int SplitOnNumerics = WordDelimiterFilter.SplitOnNumerics;
    private static readonly int StemEnglishPossessive = WordDelimiterFilter.StemEnglishPossessive;
    private const byte Alpha = WordDelimiterFilter.Alpha;
    private const byte Alphanum = WordDelimiterFilter.Alphanum;
    private const byte Digit = WordDelimiterFilter.Digit;
    private const byte Lower = WordDelimiterFilter.Lower;
    private const byte SubwordDelim = WordDelimiterFilter.SubwordDelim;
    private const byte Upper = WordDelimiterFilter.Upper;
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "wordDelimiter";
    public static readonly string ProtectedTokens = "protected";
    public static readonly string Types = "types";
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
            flags |= GenerateWordParts;
        }

        if (GetInt(args, "generateNumberParts", 1) != 0)
        {
            flags |= GenerateNumberParts;
        }

        if (GetInt(args, "catenateWords", 0) != 0)
        {
            flags |= CatenateWords;
        }

        if (GetInt(args, "catenateNumbers", 0) != 0)
        {
            flags |= CatenateNumbers;
        }

        if (GetInt(args, "catenateAll", 0) != 0)
        {
            flags |= CatenateAll;
        }

        if (GetInt(args, "splitOnCaseChange", 1) != 0)
        {
            flags |= SplitOnCaseChange;
        }

        if (GetInt(args, "splitOnNumerics", 1) != 0)
        {
            flags |= SplitOnNumerics;
        }

        if (GetInt(args, "preserveOriginal", 0) != 0)
        {
            flags |= PreserveOriginal;
        }

        if (GetInt(args, "stemEnglishPossessive", 1) != 0)
        {
            flags |= StemEnglishPossessive;
        }

        wordFiles = Get(args, ProtectedTokens);
        types = Get(args, Types);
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
        return new WordDelimiterFilter(input, typeTable == null ? WordDelimiterIterator.DefaultWordDelimTable : typeTable, flags, protectedWords);
    }

    // source => type
    private static readonly Regex TypePattern = new Regex("(.*)\\s*=>\\s*(.*)\\s*$", RegexOptions.Compiled);
    // parses a list of MappingCharFilter style rules into a custom byte[] type table
    private byte[] ParseTypes(IList<string> rules)
    {
        SortedDictionary<char, byte> typeMap = new TreeMap<char, byte>();
        foreach (string rule in rules)
        {
            Matcher m = TypePattern.Matcher(rule);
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

        // ensure the table is always at least as big as DefaultWordDelimTable for performance
        byte[] types = new byte[Math.Max(typeMap.LastKey() + 1, WordDelimiterIterator.DefaultWordDelimTable.Length)];
        for (int i = 0; i < types.Length; i++)
            types[i] = WordDelimiterIterator.GetType(i);
        foreach (KeyValuePair<char, byte> mapping in typeMap.GetEntrySet())
            types[mapping.GetKey()] = mapping.GetValue();
        return types;
    }

    private byte? ParseType(string s)
    {
        if (s.Equals("LOWER"))
            return Lower;
        else if (s.Equals("UPPER"))
            return Upper;
        else if (s.Equals("ALPHA"))
            return Alpha;
        else if (s.Equals("DIGIT"))
            return Digit;
        else if (s.Equals("ALPHANUM"))
            return Alphanum;
        else if (s.Equals("SUBWORD_DELIM"))
            return SubwordDelim;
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
