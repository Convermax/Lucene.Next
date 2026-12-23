using static Lucene.Analysis.Hunspell.AffixKind;
using static Lucene.Analysis.Hunspell.SortingStrategy;
using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using System.Globalization;

namespace Lucene.Analysis.Hunspell;
public class Dictionary
{
    // Derived from woorm/LibreOffice dictionaries.
    // See TestAllDictionaries.testMaxPrologueNeeded.
    internal static readonly int MAX_PROLOGUE_SCAN_WINDOW = 30 * 1024;
    internal static readonly char[] NOFLAGS = new char[0];
    internal static readonly char FLAG_UNSET = (char)(0);
    private static readonly int DEFAULT_FLAGS = 65510;
    // called 'ONLYUPCASEFLAG' in Hunspell
    internal static readonly char HIDDEN_FLAG = (char)(65511);
    internal static readonly Encoding DEFAULT_CHARSET = Encoding.GetEncoding("iso-8859-1");
    internal Encoding decoder = ReplacingDecoder(DEFAULT_CHARSET);
    internal FST<IntsRef> prefixes;
    internal FST<IntsRef> suffixes;
    internal Breaks breaks = Breaks.DEFAULT;
    /// <summary>
    /// All condition checks used by prefixes and suffixes. these are typically re-used across many
    /// affix stripping rules. so these are deduplicated, to save RAM.
    /// </summary>
    internal List<AffixCondition> patterns = new List<AffixCondition>();
    /// <summary>
    /// The entries in the .dic file, mapping to their set of flags
    /// </summary>
    internal WordStorage words;
    /// <summary>
    /// The list of unique flagsets (wordforms). theoretically huge, but practically small (for Polish
    /// this is 756), otherwise humans wouldn't be able to deal with it either.
    /// </summary>
    internal readonly FlagEnumerator.Lookup flagLookup;
    // the list of unique strip affixes.
    internal char[] stripData;
    internal int[] stripOffsets;
    internal string wordChars = "";
    // 4 chars per affix, each char representing an unsigned 2-byte integer
    internal char[] affixData = new char[32];
    private int currentAffix = 0;
    // offsets in affixData
    internal static readonly int AFFIX_FLAG = 0;
    internal static readonly int AFFIX_STRIP_ORD = 1;
    private static readonly int AFFIX_CONDITION = 2;
    internal static readonly int AFFIX_APPEND = 3;
    // Default flag parsing strategy
    internal FlagParsingStrategy flagParsingStrategy = new SimpleFlagParsingStrategy();
    // AF entries
    private string[] aliases;
    private int aliasCount = 0;
    // AM entries
    private string[] morphAliases;
    private int morphAliasCount = 0;
    // empty data at 0
    internal readonly IList<string> morphData = new List<string>(Collections.SingletonList(""));
    /// <summary>
    /// we set this during sorting, so we know to add an extra int (index in {@link #morphData}) to FST
    /// output
    /// </summary>
    internal bool hasCustomMorphData;
    internal bool ignoreCase;
    internal bool checkSharpS;
    internal bool complexPrefixes;
    /// <summary>
    /// All flags used in affix continuation classes. If an outer affix's flag isn't here, there's no
    /// need to do 2-level affix stripping with it.
    /// </summary>
    private char[] secondStagePrefixFlags, secondStageSuffixFlags;
    internal char circumfix;
    internal char keepcase, forceUCase;
    internal char needaffix;
    internal char forbiddenword;
    internal char onlyincompound, compoundBegin, compoundMiddle, compoundEnd, compoundFlag;
    internal char compoundPermit, compoundForbid;
    internal bool checkCompoundCase, checkCompoundDup, checkCompoundRep;
    internal bool checkCompoundTriple, simplifiedTriple;
    internal int compoundMin = 3, compoundMax = int.MaxValue;
    // nullable
    internal CompoundRule[] compoundRules;
    internal IList<CheckCompoundPattern> checkCompoundPatterns = new List<CheckCompoundPattern>();
    // ignored characters (dictionary, affix, inputs)
    private char[] ignore;
    internal string tryChars = "";
    internal string[] neighborKeyGroups = new[]
    {
        "qwertyuiop",
        "asdfghjkl",
        "zxcvbnm"
    };
    internal bool enableSplitSuggestions = true;
    internal IList<RepEntry> repTable = new List<RepEntry>();
    internal IList<IList<string>> mapTable = new List<IList<string>>();
    internal int maxDiff = 5;
    internal int maxNGramSuggestions = 4;
    internal bool onlyMaxDiff;
    internal char noSuggest, subStandard;
    internal ConvTable iconv, oconv;
    // true if we can strip suffixes "down to nothing"
    internal bool fullStrip;
    // language declaration of the dictionary
    internal string language;
    // true if case algorithms should use alternate (Turkish/Azeri) mapping
    private bool alternateCasing;
    /// <summary>
    /// Creates a new Dictionary containing the information read from the provided InputStreams to
    /// hunspell affix and dictionary files. You have to close the provided InputStreams yourself.
    /// </summary>
    /// <param name = "tempDir">Directory to use for offline sorting</param>
    /// <param name = "tempFileNamePrefix">prefix to use to generate temp file names</param>
    /// <param name = "affix">InputStream for reading the hunspell affix file (won't be closed).</param>
    /// <param name = "dictionary">InputStream for reading the hunspell dictionary file (won't be closed).</param>
    /// <exception cref = "IOException">Can be thrown while reading from the InputStreams</exception>
    /// <exception cref = "ParseException">Can be thrown if the content of the files does not meet expected formats</exception>
    public Dictionary(Lucene.Store.Directory tempDir, string tempFileNamePrefix, System.IO.Stream affix, System.IO.Stream dictionary) : this(tempDir, tempFileNamePrefix, affix, Collections.SingletonList(dictionary), false)
    {
    }

    /// <summary>
    /// Creates a new Dictionary containing the information read from the provided InputStreams to
    /// hunspell affix and dictionary files. You have to close the provided InputStreams yourself.
    /// </summary>
    /// <param name = "tempDir">Directory to use for offline sorting</param>
    /// <param name = "tempFileNamePrefix">prefix to use to generate temp file names</param>
    /// <param name = "affix">InputStream for reading the hunspell affix file (won't be closed).</param>
    /// <param name = "dictionaries">InputStream for reading the hunspell dictionary files (won't be closed).</param>
    /// <exception cref = "IOException">Can be thrown while reading from the InputStreams</exception>
    /// <exception cref = "ParseException">Can be thrown if the content of the files does not meet expected formats</exception>
    public Dictionary(Lucene.Store.Directory tempDir, string tempFileNamePrefix, System.IO.Stream affix, IList<System.IO.Stream> dictionaries, bool ignoreCase) : this(affix, dictionaries, ignoreCase, SortingStrategy.Offline(tempDir, tempFileNamePrefix))
    {
    }

    /// <summary>
    /// Creates a new Dictionary containing the information read from the provided InputStreams to
    /// hunspell affix and dictionary files. You have to close the provided InputStreams yourself.
    /// </summary>
    /// <param name = "affix">InputStream for reading the hunspell affix file (won't be closed).</param>
    /// <param name = "dictionaries">InputStream for reading the hunspell dictionary files (won't be closed).</param>
    /// <param name = "sortingStrategy">the entry strategy for the dictionary loading</param>
    /// <exception cref = "IOException">Can be thrown while reading from the InputStreams</exception>
    /// <exception cref = "ParseException">Can be thrown if the content of the files does not meet expected formats</exception>
    public Dictionary(System.IO.Stream affix, IList<System.IO.Stream> dictionaries, bool ignoreCase, SortingStrategy sortingStrategy)
    {
        this.ignoreCase = ignoreCase;
        using (BufferedStream affixStream = new BufferedStream(new NonClosingStream(affix), MAX_PROLOGUE_SCAN_WINDOW))
        {
            // I assume we don't support other BOMs (utf16, etc.)? We trivially could,
            // by adding maybeConsume() with a proper bom... but I don't see hunspell repo to have
            // any such exotic examples.
            Encoding streamCharset;
            if (MaybeConsume(affixStream, BOM_UTF8))
            {
                streamCharset = Encoding.UTF8;
            }
            else
            {
                streamCharset = DEFAULT_CHARSET;
            }

            /*
             * pass 1: look for encoding & flag. This is simple but works. We just prefetch
             * a large enough chunk of the input and scan through it. The buffered data will
             * be subsequently reused anyway so nothing is wasted.
             */
            var currPos = affixStream.Position;
            byte[] prologue = affixStream.ReadNBytes(MAX_PROLOGUE_SCAN_WINDOW - 1);
            affixStream.Position = currPos;
            ReadConfig(new System.IO.MemoryStream(prologue), streamCharset);
            // pass 2: parse affixes
            FlagEnumerator flagEnumerator = new FlagEnumerator();
            ReadAffixFile(affixStream, decoder, flagEnumerator);
            // read dictionary entries
            EntryAccumulator acc = sortingStrategy.Start();
            MergeDictionaries(dictionaries, decoder, acc);
            using (EntrySupplier sorted = acc.FinishAndSort())
            {
                words = ReadSortedDictionaries(flagEnumerator, sorted);
            }

            flagLookup = flagEnumerator.Finish();
            // no longer needed
            aliases = null;
            // no longer needed
            morphAliases = null;
        }
    }

    private sealed class NonClosingStream : Stream
    {
        private readonly Stream inner;
        public NonClosingStream(Stream inner)
        {
            this.inner = inner;
        }

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int ReadByte() => inner.ReadByte();
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        protected override void Dispose(bool disposing)
        {
        }
    }

    internal virtual int FormStep()
    {
        return hasCustomMorphData ? 2 : 1;
    }

    /// <summary>
    /// Looks up Hunspell word forms from the dictionary
    /// </summary>
    internal virtual IntsRef LookupWord(char[] word, int offset, int length)
    {
        return words.LookupWord(word, offset, length);
    }

    // only for testing
    internal virtual IntsRef LookupPrefix(char[] word)
    {
        return Lookup(prefixes, word);
    }

    // only for testing
    internal virtual IntsRef LookupSuffix(char[] word)
    {
        return Lookup(suffixes, word);
    }

    private IntsRef Lookup(FST<IntsRef> fst, char[] word)
    {
        FST.BytesReader bytesReader = fst.GetBytesReader();
        FST.Arc<IntsRef> arc = fst.GetFirstArc(new FST.Arc<IntsRef>());
        // Accumulate output as we go
        IntsRef output = fst.outputs.GetNoOutput();
        for (int i = 0, cp; i < word.Length; i += Character.CharCount(cp))
        {
            cp = Character.CodePointAt(word, i, word.Length);
            output = NextArc(fst, arc, bytesReader, output, cp);
            if (output == null)
            {
                return null;
            }
        }

        return NextArc(fst, arc, bytesReader, output, FST.END_LABEL);
    }

    internal static IntsRef NextArc(FST<IntsRef> fst, FST.Arc<IntsRef> arc, FST.BytesReader reader, IntsRef output, int ch)
    {
        try
        {
            if (fst.FindTargetArc(ch, arc, arc, reader) == null)
            {
                return null;
            }
        }
        catch (System.IO.IOException bogus)
        {
            throw new Exception(nameof(IOException), bogus);
        }

        return fst.outputs.Add(output, arc.Output());
    }

    /// <summary>
    /// Reads the affix file through the provided InputStream, building up the prefix and suffix maps
    /// </summary>
    /// <param name = "affixStream">InputStream to read the content of the affix file from</param>
    /// <param name = "decoder">CharsetDecoder to decode the content of the file</param>
    /// <exception cref = "IOException">Can be thrown while reading from the InputStream</exception>
    private void ReadAffixFile(System.IO.Stream affixStream, Encoding decoder, FlagEnumerator flags)
    {
        TreeMap<string, IntArrayList> prefixes = new TreeMap<string, IntArrayList>();
        TreeMap<string, IntArrayList> suffixes = new TreeMap<string, IntArrayList>();
        CharHashSet prefixContFlags = new CharHashSet();
        CharHashSet suffixContFlags = new CharHashSet();
        Dictionary<string, int> seenPatterns = new Dictionary<string, int>();
        // zero condition -> 0 ord
        seenPatterns.Put(AffixCondition.ALWAYS_TRUE_KEY, 0);
        patterns.Add(null);
        // zero strip -> 0 ord
        Dictionary<string, int> seenStrips = new LinkedHashMap<string, int>();
        seenStrips.Put("", 0);
        LineNumberReader reader = new LineNumberReader(new System.IO.StreamReader(affixStream, decoder));
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            // ignore any BOM marker on first line
            if (reader.GetLineNumber() == 1 && line.StartsWith("﻿", StringComparison.Ordinal))
            {
                line = line.Substring(1);
            }

            line = line.Trim();
            if (line.IsEmpty())
                continue;
            string firstWord = line.SplitRegex("\\s")[0];
            // TODO: convert to a switch?
            if ("AF".Equals(firstWord))
            {
                ParseAlias(line);
            }
            else if ("AM".Equals(firstWord))
            {
                ParseMorphAlias(line);
            }
            else if ("PFX".Equals(firstWord))
            {
                ParseAffix(prefixes, prefixContFlags, line, reader, PREFIX, seenPatterns, seenStrips, flags);
            }
            else if ("SFX".Equals(firstWord))
            {
                ParseAffix(suffixes, suffixContFlags, line, reader, SUFFIX, seenPatterns, seenStrips, flags);
            }
            else if (line.Equals("COMPLEXPREFIXES"))
            {
                complexPrefixes = true; // 2-stage prefix+1-stage suffix instead of 2-stage suffix+1-stage prefix
            }
            else if ("CIRCUMFIX".Equals(firstWord))
            {
                circumfix = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("KEEPCASE".Equals(firstWord))
            {
                keepcase = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("FORCEUCASE".Equals(firstWord))
            {
                forceUCase = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("NEEDAFFIX".Equals(firstWord) || "PSEUDOROOT".Equals(firstWord))
            {
                needaffix = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("ONLYINCOMPOUND".Equals(firstWord))
            {
                onlyincompound = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("CHECKSHARPS".Equals(firstWord))
            {
                checkSharpS = true;
            }
            else if ("IGNORE".Equals(firstWord))
            {
                ignore = SingleArgument(reader, line).ToCharArray();
                DummyArrays.Sort(ignore);
            }
            else if ("ICONV".Equals(firstWord) || "OCONV".Equals(firstWord))
            {
                int num = ParseNum(reader, line);
                ConvTable res = ParseConversions(reader, num);
                if (line.StartsWith("I", StringComparison.Ordinal))
                {
                    iconv = res;
                }
                else
                {
                    oconv = res;
                }
            }
            else if ("FULLSTRIP".Equals(firstWord))
            {
                fullStrip = true;
            }
            else if ("LANG".Equals(firstWord))
            {
                language = SingleArgument(reader, line);
                this.alternateCasing = HasLanguage("tr", "az");
            }
            else if ("BREAK".Equals(firstWord))
            {
                breaks = ParseBreaks(reader, line);
            }
            else if ("WORDCHARS".Equals(firstWord))
            {
                wordChars = FirstArgument(reader, line);
            }
            else if ("TRY".Equals(firstWord))
            {
                tryChars = FirstArgument(reader, line);
            }
            else if ("REP".Equals(firstWord))
            {
                if (TolerateRepRuleCountMismatches())
                {
                    string[] parts = SplitBySpace(reader, line, 2, int.MaxValue);
                    // ignore REP N, as actual N may be incorrect
                    if (parts.Length >= 3)
                    {
                        repTable.Add(new RepEntry(parts[1], parts[2]));
                    }
                }
                else
                {
                    int count = ParseNum(reader, line);
                    for (int i = 0; i < count; i++)
                    {
                        string[] parts = SplitBySpace(reader, reader.ReadLine(), 3, int.MaxValue);
                        repTable.Add(new RepEntry(parts[1], parts[2]));
                    }
                }
            }
            else if ("MAP".Equals(firstWord))
            {
                int count = ParseNum(reader, line);
                for (int i = 0; i < count; i++)
                {
                    mapTable.Add(ParseMapEntry(reader, reader.ReadLine()));
                }
            }
            else if ("KEY".Equals(firstWord))
            {
                neighborKeyGroups = SingleArgument(reader, line).SplitRegex("\\|");
            }
            else if ("NOSPLITSUGS".Equals(firstWord))
            {
                enableSplitSuggestions = false;
            }
            else if ("MAXNGRAMSUGS".Equals(firstWord))
            {
                maxNGramSuggestions = int.Parse(SingleArgument(reader, line), CultureInfo.InvariantCulture);
            }
            else if ("MAXDIFF".Equals(firstWord))
            {
                int i = int.Parse(SingleArgument(reader, line), CultureInfo.InvariantCulture);
                if (i < 0 || i > 10)
                {
                    throw new ParseException("MAXDIFF should be between 0 and 10", reader.GetLineNumber());
                }

                maxDiff = i;
            }
            else if ("ONLYMAXDIFF".Equals(firstWord))
            {
                onlyMaxDiff = true;
            }
            else if ("FORBIDDENWORD".Equals(firstWord))
            {
                forbiddenword = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("NOSUGGEST".Equals(firstWord))
            {
                noSuggest = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("SUBSTANDARD".Equals(firstWord))
            {
                subStandard = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("COMPOUNDMIN".Equals(firstWord))
            {
                compoundMin = Math.Max(1, ParseNum(reader, line));
            }
            else if ("COMPOUNDWORDMAX".Equals(firstWord))
            {
                compoundMax = Math.Max(1, ParseNum(reader, line));
            }
            else if ("COMPOUNDRULE".Equals(firstWord))
            {
                compoundRules = ParseCompoundRules(reader, ParseNum(reader, line));
            }
            else if ("COMPOUNDFLAG".Equals(firstWord))
            {
                compoundFlag = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("COMPOUNDBEGIN".Equals(firstWord))
            {
                compoundBegin = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("COMPOUNDMIDDLE".Equals(firstWord))
            {
                compoundMiddle = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("COMPOUNDEND".Equals(firstWord))
            {
                compoundEnd = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("COMPOUNDPERMITFLAG".Equals(firstWord))
            {
                compoundPermit = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("COMPOUNDFORBIDFLAG".Equals(firstWord))
            {
                compoundForbid = flagParsingStrategy.ParseFlag(SingleArgument(reader, line));
            }
            else if ("CHECKCOMPOUNDCASE".Equals(firstWord))
            {
                checkCompoundCase = true;
            }
            else if ("CHECKCOMPOUNDDUP".Equals(firstWord))
            {
                checkCompoundDup = true;
            }
            else if ("CHECKCOMPOUNDREP".Equals(firstWord))
            {
                checkCompoundRep = true;
            }
            else if ("CHECKCOMPOUNDTRIPLE".Equals(firstWord))
            {
                checkCompoundTriple = true;
            }
            else if ("SIMPLIFIEDTRIPLE".Equals(firstWord))
            {
                simplifiedTriple = true;
            }
            else if ("CHECKCOMPOUNDPATTERN".Equals(firstWord))
            {
                int count = ParseNum(reader, line);
                for (int i = 0; i < count; i++)
                {
                    checkCompoundPatterns.Add(new CheckCompoundPattern(reader.ReadLine(), flagParsingStrategy, this));
                }
            }
            else if ("SET".Equals(firstWord))
            {
                CheckCriticalDirectiveSame("SET", reader, decoder.Charset(), GetDecoder(SingleArgument(reader, line)).Charset());
            }
            else if ("FLAG".Equals(firstWord))
            {
                FlagParsingStrategy strategy = GetFlagParsingStrategy(line, decoder.Charset());
                CheckCriticalDirectiveSame("FLAG", reader, flagParsingStrategy.GetType(), strategy.GetType());
            }
        }

        this.prefixes = AffixFST(prefixes);
        this.suffixes = AffixFST(suffixes);
        secondStagePrefixFlags = ToSortedCharArray(prefixContFlags);
        secondStageSuffixFlags = ToSortedCharArray(suffixContFlags);
        int totalChars = 0;
        foreach (string strip in seenStrips.KeySet())
        {
            totalChars += strip.Length;
        }

        stripData = new char[totalChars];
        stripOffsets = new int[seenStrips.Count + 1];
        int currentOffset = 0;
        int currentIndex = 0;
        foreach (string strip in seenStrips.KeySet())
        {
            stripOffsets[currentIndex++] = currentOffset;
            strip.GetChars(0, strip.Length, stripData, currentOffset);
            currentOffset += strip.Length;
        }

        if (!(currentIndex == seenStrips.Count))
            throw new InvalidOperationException("currentIndex==seenStrips.Count");
        stripOffsets[currentIndex] = currentOffset;
    }

    private void CheckCriticalDirectiveSame(string directive, LineNumberReader reader, object expected, object actual)
    {
        if (!expected.Equals(actual))
        {
            throw new ParseException(directive + " directive should occur at most once, and in the first " + MAX_PROLOGUE_SCAN_WINDOW + " bytes of the *.aff file", reader.GetLineNumber());
        }
    }

    private IList<string> ParseMapEntry(LineNumberReader reader, string line)
    {
        string unparsed = FirstArgument(reader, line);
        IList<string> mapEntry = new List<string>();
        for (int j = 0; j < unparsed.Length; j++)
        {
            if (unparsed.CharAt(j) == '(')
            {
                int closing = unparsed.IndexOf(')', j);
                if (closing < 0)
                {
                    throw new ParseException("Unclosed parenthesis: " + line, reader.GetLineNumber());
                }

                mapEntry.Add(unparsed.Substring(j + 1, closing - (j + 1)));
                j = closing;
            }
            else
            {
                mapEntry.Add(Convert.ToString(unparsed.CharAt(j)));
            }
        }

        return mapEntry;
    }

    internal virtual bool HasLanguage(params string[] langCodes)
    {
        if (language == null)
            return false;
        string langCode = ExtractLanguageCode(language);
        foreach (string code in langCodes)
        {
            if (langCode.Equals(code))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// </summary>
    /// <param name = "root">a string to look up in the dictionary. No case conversion or affix removal is
    ///     performed. To get the possible roots of any word, you may call {@link
    ///     Hunspell#getRoots(String)}</param>
    /// <returns>the dictionary entries for the given root, or {@code null} if there's none</returns>
    public virtual DictEntries LookupEntries(string root)
    {
        IntsRef forms = LookupWord(root.ToCharArray(), 0, root.Length);
        if (forms == null)
            return null;
        return new DictEntriesImpl(this, root, forms);
    }

    internal class DictEntriesImpl : AbstractList<DictEntry>, DictEntries
    {
        public override int Size()
        {
            return forms.length / this.pclass.FormStep();
        }

        public override DictEntry Get(int entryIndex)
        {
            return this.pclass.DictEntry(root, forms.ints[forms.offset + (entryIndex * this.pclass.FormStep())], this.pclass.hasCustomMorphData ? forms.ints[forms.offset + entryIndex * 2 + 1] : 0);
        }

        private readonly Dictionary pclass;
        private string root;
        private IntsRef forms;

        public DictEntriesImpl(Dictionary pclass, string root, IntsRef forms)
        {
            this.pclass = pclass;
            this.root = root;
            this.forms = forms;
        }
    }

    internal virtual DictEntry DictEntry(string root, int flagId, int morphDataId)
    {
        return new AnonymousDictEntry(root, this, flagId, morphDataId);
    }

    private sealed class AnonymousDictEntry : DictEntry
    {
        public override string GetFlags()
        {
            return this.pclass.flagParsingStrategy.PrintFlags(this.pclass.flagLookup.GetFlags(flagId));
        }

        public override string GetMorphologicalData()
        {
            return morphDataId == 0 ? "" : this.pclass.morphData[morphDataId];
        }

        private readonly string root;
        private readonly Dictionary pclass;
        private readonly int flagId;
        private readonly int morphDataId;
        public AnonymousDictEntry(string root, Dictionary pclass, int flagId, int morphDataId) : base(root)
        {
            this.root = root;
            this.pclass = pclass;
            this.flagId = flagId;
            this.morphDataId = morphDataId;
        }
    }

    internal static string ExtractLanguageCode(string isoCode)
    {
        int underscore = isoCode.IndexOf('_');
        return underscore < 0 ? isoCode : isoCode.Substring(0, underscore);
    }

    private int ParseNum(LineNumberReader reader, string line)
    {
        return int.Parse(SplitBySpace(reader, line, 2, int.MaxValue)[1], CultureInfo.InvariantCulture);
    }

    private string SingleArgument(LineNumberReader reader, string line)
    {
        return SplitBySpace(reader, line, 2)[1];
    }

    private string FirstArgument(LineNumberReader reader, string line)
    {
        return SplitBySpace(reader, line, 2, int.MaxValue)[1];
    }

    private string[] SplitBySpace(LineNumberReader reader, string line, int expectedParts)
    {
        return SplitBySpace(reader, line, expectedParts, expectedParts);
    }

    private string[] SplitBySpace(LineNumberReader reader, string line, int minParts, int maxParts)
    {
        string[] parts = line.SplitRegex("\\s+");
        if (parts.Length < minParts || parts.Length > maxParts && !parts[maxParts].StartsWith("#", StringComparison.Ordinal))
        {
            throw new ParseException("Invalid syntax: " + line, reader.GetLineNumber());
        }

        return parts;
    }

    private CompoundRule[] ParseCompoundRules(LineNumberReader reader, int num)
    {
        CompoundRule[] compoundRules = new CompoundRule[num];
        for (int i = 0; i < num; i++)
        {
            compoundRules[i] = new CompoundRule(SingleArgument(reader, reader.ReadLine()), this);
        }

        return compoundRules;
    }

    private Breaks ParseBreaks(LineNumberReader reader, string line)
    {
        HashSet<string> starting = new LinkedHashSet<string>();
        HashSet<string> ending = new LinkedHashSet<string>();
        HashSet<string> middle = new LinkedHashSet<string>();
        int num = ParseNum(reader, line);
        for (int i = 0; i < num; i++)
        {
            string breakStr = SingleArgument(reader, reader.ReadLine());
            if (breakStr.StartsWith("^", StringComparison.Ordinal))
            {
                starting.Add(breakStr.Substring(1));
            }
            else if (breakStr.EndsWith("$", StringComparison.Ordinal))
            {
                ending.Add(breakStr.Substring(0, breakStr.Length - 1));
            }
            else
            {
                middle.Add(breakStr);
            }
        }

        return new Breaks(starting, ending, middle);
    }

    private FST<IntsRef> AffixFST(TreeMap<string, IntArrayList> affixes)
    {
        IntSequenceOutputs outputs = IntSequenceOutputs.GetSingleton();
        FSTCompiler<IntsRef> fstCompiler = new FSTCompiler.Builder<IntsRef>(FST.INPUT_TYPE.BYTE4, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        foreach (KeyValuePair<string, IntArrayList> entry in affixes.EntrySet())
        {
            Lucene.Util.Fst.Util.ToUTF32(CharBuffer.Wrap(entry.GetKey()), scratch);
            IntArrayList entries = entry.GetValue();
            IntsRef output = new IntsRef(entries.Size());
            foreach (IntCursor c in entries)
            {
                output.ints[output.length++] = c.value;
            }

            fstCompiler.Add(scratch.Get(), output);
        }

        return FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
    }

    /// <summary>
    /// Parses a specific affix rule putting the result into the provided affix map
    /// </summary>
    /// <param name = "affixes">Map where the result of the parsing will be put</param>
    /// <param name = "header">Header line of the affix rule</param>
    /// <param name = "reader">BufferedReader to read the content of the rule from</param>
    /// <param name = "seenPatterns">map from condition -&gt; index of patterns, for deduplication.</param>
    /// <exception cref = "IOException">Can be thrown while reading the rule</exception>
    private void ParseAffix(TreeMap<string, IntArrayList> affixes, CharHashSet secondStageFlags, string header, LineNumberReader reader, AffixKind kind, Dictionary<string, int> seenPatterns, Dictionary<string, int> seenStrips, FlagEnumerator flags)
    {
        StringBuilder sb = new StringBuilder();
        string[] args = header.SplitRegex("\\s+");
        bool crossProduct = args[2].Equals("Y");
        int numLines;
        try
        {
            numLines = int.Parse(args[3], CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            if (TolerateAffixRuleCountMismatches())
            {
                return;
            }

            throw new ParseException("Affix rule header expected; got " + header, reader.GetLineNumber());
        }

        affixData = ArrayUtil.Grow(affixData, currentAffix * 4 + numLines * 4);
        for (int i = 0; i < numLines; i++)
        {
            if (TolerateAffixRuleCountMismatches())
            {
                // push back line if counts are wrong, with a limit: forgiveness is finite.
                reader.Mark(256);
            }

            string line = reader.ReadLine();
            if (line == null)
            {
                if (TolerateAffixRuleCountMismatches())
                {
                    // can happen due to rule count mismatches, EOF
                    return;
                }

                throw new ParseException("Premature end of rules for " + header, reader.GetLineNumber());
            }

            // from the manpage: PFX flag stripping prefix [condition [morphological_fields...]]
            string[] ruleArgs = SplitBySpace(reader, line, 4, int.MaxValue);
            if (!ruleArgs[1].Equals(args[1]))
            {
                if (TolerateAffixRuleCountMismatches())
                {
                    // can happen due to count mismatch: push back what we found
                    reader.Reset();
                    return;
                }

                throw new ParseException("Affix rule mismatch. Header: " + header + "; rule: " + line, reader.GetLineNumber());
            }

            char flag = flagParsingStrategy.ParseFlag(ruleArgs[1]);
            string strip = ruleArgs[2].Equals("0") ? "" : ruleArgs[2];
            string affixArg = ruleArgs[3];
            char[] appendFlags = null;
            // first: parse continuation classes out of affix
            int flagSep = affixArg.LastIndexOf('/');
            if (flagSep != -1)
            {
                string flagPart = affixArg.Substring(flagSep + 1);
                affixArg = affixArg.Substring(0, flagSep);
                if (aliasCount > 0)
                {
                    flagPart = GetAliasValue(int.Parse(flagPart, CultureInfo.InvariantCulture));
                }

                appendFlags = flagParsingStrategy.ParseFlags(flagPart);
                foreach (char appendFlag in appendFlags)
                {
                    secondStageFlags.Add(appendFlag);
                }
            }

            // zero affix -> empty string
            if ("0".Equals(affixArg))
            {
                affixArg = "";
            }

            string condition = ruleArgs.Length > 4 ? ruleArgs[4] : ".";
            string key = AffixCondition.UniqueKey(kind, strip, condition);
            // deduplicate patterns
            int? patternIndex = seenPatterns.GetValueOrDefaultNullable(key);
            if (patternIndex == null)
            {
                patternIndex = patterns.Count;
                if (patternIndex > short.MaxValue)
                {
                    throw new NotSupportedException("Too many patterns, please report this to dev@lucene.apache.org");
                }

                seenPatterns.Put(key, patternIndex.Value);
                patterns.Add(AffixCondition.Compile(kind, strip, condition, line));
            }

            int? stripOrd = seenStrips.GetValueOrDefaultNullable(strip);
            if (stripOrd == null)
            {
                stripOrd = seenStrips.Count;
                seenStrips.Put(strip, stripOrd.Value);
                if (stripOrd > char.MaxValue)
                {
                    throw new NotSupportedException("Too many unique strips, please report this to dev@lucene.apache.org");
                }
            }

            if (appendFlags == null)
            {
                appendFlags = NOFLAGS;
            }

            int appendFlagsOrd = flags.Add(appendFlags);
            if (appendFlagsOrd < 0)
            {
                // already exists in our hash
                appendFlagsOrd = (-appendFlagsOrd) - 1;
            }
            else if (appendFlagsOrd > short.MaxValue)
            {
                // this limit is probably flexible, but it's a good sanity check too
                throw new NotSupportedException("Too many unique append flags, please report this to dev@lucene.apache.org");
            }

            int dataStart = currentAffix * 4;
            affixData[dataStart + AFFIX_FLAG] = flag;
            affixData[dataStart + AFFIX_STRIP_ORD] = (char)(stripOrd.IntValue());
            // encode crossProduct into patternIndex
            int patternOrd = patternIndex.Value << 1 | (crossProduct ? 1 : 0);
            affixData[dataStart + AFFIX_CONDITION] = (char)(patternOrd);
            affixData[dataStart + AFFIX_APPEND] = (char)(appendFlagsOrd);
            if (NeedsInputCleaning(CharBuffer.Wrap(affixArg)))
            {
                affixArg = CleanInput(CharBuffer.Wrap(affixArg), sb).ToString();
            }

            if (kind == SUFFIX)
            {
                affixArg = new StringBuilder(affixArg).Reverse().ToString();
            }

            affixes.ComputeIfAbsent(affixArg, ((_) => new IntArrayList())).Add(currentAffix);
            currentAffix++;
        }
    }

    internal virtual char AffixData(int affixIndex, int offset)
    {
        return affixData[affixIndex * 4 + offset];
    }

    internal virtual bool IsCrossProduct(int affix)
    {
        return (AffixData(affix, AFFIX_CONDITION) & 1) == 1;
    }

    internal virtual int GetAffixCondition(int affix)
    {
        return AffixData(affix, AFFIX_CONDITION) >>> 1;
    }

    private ConvTable ParseConversions(LineNumberReader reader, int num)
    {
        TreeMap<string, string> mappings = new TreeMap<string, string>();
        for (int i = 0; i < num; i++)
        {
            string[] parts = SplitBySpace(reader, reader.ReadLine(), 3);
            if (mappings.Put(parts[1], parts[2]) != null && !TolerateDuplicateConversionMappings())
            {
                throw new InvalidOperationException("duplicate mapping specified for: " + parts[1]);
            }
        }

        return new ConvTable(mappings);
    }

    private static readonly byte[] BOM_UTF8 = new[]
    {
        (byte)(0xef),
        (byte)(0xbb),
        (byte)(0xbf)
    };
    /// <summary>
    /// Parses the encoding and flag format specified in the provided InputStream
    /// </summary>
    private void ReadConfig(System.IO.Stream stream, Encoding streamCharset)
    {
        LineNumberReader reader = new LineNumberReader(new System.IO.StreamReader(stream, streamCharset));
        string line;
        string flagLine = null;
        bool charsetFound = false;
        bool flagFound = false;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.IsBlank())
                continue;
            string firstWord = line.SplitRegex("\\s")[0];
            if ("SET".Equals(firstWord))
            {
                decoder = GetDecoder(SingleArgument(reader, line));
                charsetFound = true;
            }
            else if ("FLAG".Equals(firstWord))
            {
                // Preserve the flag line for parsing later since we need the decoder's charset
                // and just in case they come out of order.
                flagLine = line;
                flagFound = true;
            }
            else
            {
                continue;
            }

            if (charsetFound && flagFound)
            {
                break;
            }
        }

        if (flagFound)
        {
            flagParsingStrategy = GetFlagParsingStrategy(flagLine, decoder.Charset());
        }
    }

    /// <summary>
    /// Consume the provided byte sequence in full, if present. Otherwise leave the input stream
    /// intact.
    /// </summary>
    /// <returns>{@code true} if the sequence matched and has been consumed.</returns>
    private static bool MaybeConsume(Stream stream, byte[] bytes)
    {
        var currPos = stream.Position;
        foreach (byte b in bytes)
        {
            int nextByte = stream.Read();
            if (nextByte != (b & 0xff))
            {
                // covers EOF (-1) as well.
                stream.Position = currPos;
                return false;
            }
        }

        return true;
    }

    internal static readonly Dictionary<string, string> CHARSET_ALIASES = Map.Of("microsoft-cp1251", "windows-1251", "TIS620-2533", "TIS-620");
    /// <summary>
    /// Retrieves the CharsetDecoder for the given encoding. Note, This isn't perfect as I think
    /// ISCII-DEVANAGARI and MICROSOFT-CP1251 etc are allowed...
    /// </summary>
    /// <param name = "encoding">Encoding to retrieve the CharsetDecoder for</param>
    /// <returns>CharSetDecoder for the given encoding</returns>
    private Encoding GetDecoder(string encoding)
    {
        if ("ISO8859-14".Equals(encoding))
        {
            return Encoding.GetEncoding("ISO-8859-14");
        }

        string? canon = CHARSET_ALIASES.GetValueOrDefaultNullable(encoding);
        if (canon != null)
        {
            encoding = canon;
        }

        return ReplacingDecoder(Encoding.GetEncoding(encoding));
    }

    private static Encoding ReplacingDecoder(Encoding charset)
    {
        return Encoding.GetEncoding(charset.CodePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        //return charset.NewDecoder().OnMalformedInput(CodingErrorAction.REPLACE);
    }

    /// <summary>
    /// Determines the appropriate {@link FlagParsingStrategy} based on the FLAG definition line taken
    /// from the affix file
    /// </summary>
    /// <param name = "flagLine">Line containing the flag information</param>
    /// <returns>FlagParsingStrategy that handles parsing flags in the way specified in the FLAG
    ///     definition</returns>
    internal static FlagParsingStrategy GetFlagParsingStrategy(string flagLine, Encoding charset)
    {
        string[] parts = flagLine.SplitRegex("\\s+");
        if (parts.Length != 2)
        {
            throw new ArgumentException("Illegal FLAG specification: " + flagLine);
        }

        string flagType = parts[1];
        if ("num".Equals(flagType))
        {
            return new NumFlagParsingStrategy();
        }
        else if ("UTF-8".Equals(flagType))
        {
            if (DEFAULT_CHARSET.CodePage == charset.CodePage)
            {
                return new DefaultAsUtf8FlagParsingStrategy();
            }

            return new SimpleFlagParsingStrategy();
        }
        else if ("long".Equals(flagType))
        {
            return new DoubleASCIIFlagParsingStrategy();
        }

        throw new ArgumentException("Unknown flag type: " + flagType);
    }

    // flag separator after escaping
    private static readonly char FLAG_SEPARATOR = (char)0x1f;
    private static readonly char MORPH_SEPARATOR = (char)0x1e; // separator for boundary of entry (may be followed by morph data)
    private string UnescapeEntry(string entry)
    {
        StringBuilder sb = new StringBuilder();
        int end = MorphBoundary(entry);
        for (int i = 0; i < end; i++)
        {
            char ch = entry.CharAt(i);
            if (ch == '\\' && i + 1 < entry.Length)
            {
                sb.Append(entry.CharAt(i + 1));
                i++;
            }
            else if (ch == '/' && i > 0)
            {
                sb.Append(FLAG_SEPARATOR);
            }
            else if (!ShouldSkipEscapedChar(ch))
            {
                sb.Append(ch);
            }
        }

        sb.Append(MORPH_SEPARATOR);
        if (end < entry.Length)
        {
            for (int i = end; i < entry.Length; i++)
            {
                char c = entry.CharAt(i);
                if (!ShouldSkipEscapedChar(c))
                {
                    sb.Append(c);
                }
            }
        }

        return sb.ToString();
    }

    private static bool ShouldSkipEscapedChar(char ch)
    {
        return ch == FLAG_SEPARATOR || ch == MORPH_SEPARATOR; // BINARY EXECUTABLES EMBEDDED IN ZULU DICTIONARIES!!!!!!!
    }

    private static int MorphBoundary(string line)
    {
        int end = IndexOfSpaceOrTab(line, 0);
        if (end == -1)
        {
            return line.Length;
        }

        while (end >= 0 && end < line.Length)
        {
            if (line.CharAt(end) == '\t' || end > 0 && end + 3 < line.Length && Character.IsLetter(line.CharAt(end + 1)) && Character.IsLetter(line.CharAt(end + 2)) && line.CharAt(end + 3) == ':')
            {
                break;
            }

            end = IndexOfSpaceOrTab(line, end + 1);
        }

        if (end == -1)
        {
            return line.Length;
        }

        return end;
    }

    internal static int IndexOfSpaceOrTab(string text, int start)
    {
        int pos1 = text.IndexOf('\t', start);
        int pos2 = text.IndexOf(' ', start);
        if (pos1 >= 0 && pos2 >= 0)
        {
            return Math.Min(pos1, pos2);
        }
        else
        {
            return Math.Max(pos1, pos2);
        }
    }

    private void MergeDictionaries(IList<System.IO.Stream> dictionaries, Encoding decoder, EntryAccumulator acc)
    {
        StringBuilder sb = new StringBuilder();
        foreach (System.IO.Stream dictionary in dictionaries)
        {
            System.IO.StreamReader lines = new System.IO.StreamReader(dictionary, decoder);
            // first line is number of entries (approximately, sometimes)
            lines.ReadLine();
            string line;
            while ((line = lines.ReadLine()) != null)
            {
                // wild and unpredictable code comment rules
                if (line.IsEmpty() || line.CharAt(0) == '#' || line.CharAt(0) == '\t')
                {
                    continue;
                }

                line = UnescapeEntry(line);
                // if we haven't seen any custom morphological data, try to parse one
                if (!hasCustomMorphData)
                {
                    int morphStart = line.IndexOf(MORPH_SEPARATOR);
                    if (morphStart >= 0)
                    {
                        string data = line.Substring(morphStart + 1);
                        hasCustomMorphData = SplitMorphData(data).Stream().AnyMatch(((s) => !s.StartsWith("ph:", StringComparison.Ordinal)));
                    }
                }

                WriteNormalizedWordEntry(sb, line, acc);
            }
        }
    }

    private void WriteNormalizedWordEntry(StringBuilder reuse, string line, EntryAccumulator acc)
    {
        int flagSep = line.IndexOf(FLAG_SEPARATOR);
        int morphSep = line.IndexOf(MORPH_SEPARATOR);
        if (!(morphSep > 0))
            throw new InvalidOperationException("morphSep>0");
        if (!(morphSep > flagSep))
            throw new InvalidOperationException("morphSep>flagSep");
        int sep = flagSep < 0 ? morphSep : flagSep;
        if (sep == 0)
            return;
        object toWrite;
        string beforeSep = line.Substring(0, sep);
        if (NeedsInputCleaning(CharBuffer.Wrap(beforeSep)))
        {
            CleanInput(CharBuffer.Wrap(beforeSep), reuse);
            reuse.Append(line, sep, line.Length - sep);
            toWrite = reuse;
        }
        else
        {
            toWrite = line;
        }

        string written = toWrite.ToString();
        sep = written.Length - (line.Length - sep);
        acc.AddEntry(written);
        WordCase wordCase = WordCaseUtils.CaseOf(CharBuffer.Wrap(written), sep);
        if (wordCase == WordCase.MIXED || wordCase == WordCase.UPPER && flagSep > 0)
        {
            AddHiddenCapitalizedWord(reuse, acc, written.Substring(0, sep), written.Substring(sep));
        }
    }

    private void AddHiddenCapitalizedWord(StringBuilder reuse, EntryAccumulator acc, string word, string afterSep)
    {
        reuse.SetLength(0);
        reuse.Append(CharUtils.ToUpper(word.CharAt(0)));
        for (int i = 1; i < word.Length; i++)
        {
            reuse.Append(CaseFold(word.CharAt(i)));
        }

        reuse.Append(FLAG_SEPARATOR);
        reuse.Append(HIDDEN_FLAG);
        reuse.AppendFromTo(afterSep, afterSep.CharAt(0) == FLAG_SEPARATOR ? 1 : 0, afterSep.Length);
        acc.AddEntry(reuse.ToString());
    }

    internal virtual string ToLowerCase(string word)
    {
        char[] chars = new char[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            chars[i] = CaseFold(word.CharAt(i));
        }

        return new string (chars);
    }

    internal virtual string ToTitleCase(string word)
    {
        char[] chars = new char[word.Length];
        chars[0] = CharUtils.ToUpper(word.CharAt(0));
        for (int i = 1; i < word.Length; i++)
        {
            chars[i] = CaseFold(word.CharAt(i));
        }

        return new string (chars);
    }

    private WordStorage ReadSortedDictionaries(FlagEnumerator flags, EntrySupplier sorted)
    {
        Dictionary<string, int> morphIndices = new Dictionary<string, int>();
        WordStorage.Builder builder = new WordStorage.Builder(sorted.WordCount(), HashFactor(), hasCustomMorphData, flags, AllNonSuggestibleFlags());
        while (true)
        {
            string line = sorted.Next();
            if (line == null)
                break;
            string entry;
            char[] wordForm;
            int end;
            int flagSep = line.IndexOf(FLAG_SEPARATOR);
            if (flagSep == -1)
            {
                wordForm = NOFLAGS;
                end = line.IndexOf(MORPH_SEPARATOR);
                entry = line.Substring(0, end);
            }
            else
            {
                end = line.IndexOf(MORPH_SEPARATOR);
                bool hidden = line.CharAt(flagSep + 1) == HIDDEN_FLAG;
                string flagPart = line.SubstringFromTo(flagSep + (hidden ? 2 : 1), end).Strip();
                if (aliasCount > 0 && !flagPart.IsEmpty())
                {
                    flagPart = GetAliasValue(int.Parse(flagPart, CultureInfo.InvariantCulture));
                }

                wordForm = flagParsingStrategy.ParseFlags(flagPart);
                if (hidden)
                {
                    wordForm = ArrayUtil.GrowExact(wordForm, wordForm.Length + 1);
                    wordForm[wordForm.Length - 1] = HIDDEN_FLAG;
                }

                entry = line.SubstringFromTo(0, flagSep);
            }

            if (entry.IsEmpty())
                continue;
            int morphDataID = 0;
            if (end + 1 < line.Length)
            {
                IList<string> morphFields = ReadMorphFields(entry, line.Substring(end + 1));
                if (!morphFields.IsEmpty())
                {
                    morphFields.Sort(Comparator.NaturalOrder<string>());
                    morphDataID = AddMorphFields(morphIndices, String.Join(" ", morphFields));
                }
            }

            builder.Add(entry, wordForm, morphDataID);
        }

        return new AnonymousWordStorage(this, builder);
    }

    private sealed class AnonymousWordStorage : WordStorage
    {
        private readonly Dictionary pclass;
        public AnonymousWordStorage(Dictionary pclass, Builder builder) : base(builder)
        {
            this.pclass = pclass;
        }

        internal override char CaseFold(char c)
        {
            return this.pclass.CaseFold(c);
        }
    }

    /// <summary>
    /// The factor determining the size of the internal hash table used for storing the entries. The
    /// table size is {@code entry_count * hashFactor}. The default factor is 1.0. If there are too
    /// many hash collisions, the factor can be increased, resulting in faster access, but more memory
    /// usage.
    /// </summary>
    protected virtual double HashFactor()
    {
        return 1.0;
    }

    /// <summary>
    /// Whether incorrect PFX/SFX rule counts should be silently ignored. False by default: a {@link
    /// ParseException} will happen.
    /// </summary>
    protected virtual bool TolerateAffixRuleCountMismatches()
    {
        return false;
    }

    /// <summary>
    /// Whether incorrect REP rule counts will be silently ignored. False by default: a {@link
    /// ParseException} will happen.
    /// </summary>
    protected virtual bool TolerateRepRuleCountMismatches()
    {
        return false;
    }

    /// <summary>
    /// Whether duplicate ICONV/OCONV lines should be silently ignored. False by default: an {@link
    /// IllegalStateException} will happen.
    /// </summary>
    protected virtual bool TolerateDuplicateConversionMappings()
    {
        return false;
    }

    internal virtual char[] AllNonSuggestibleFlags()
    {
        CharHashSet set = new CharHashSet(5);
        set.Add(HIDDEN_FLAG);
        foreach (char c in new char[]
        {
            noSuggest,
            forbiddenword,
            onlyincompound,
            subStandard
        }

        )
        {
            if (c != FLAG_UNSET)
            {
                set.Add(c);
            }
        }

        return Dictionary.ToSortedCharArray(set);
    }

    private IList<string> ReadMorphFields(string word, string unparsed)
    {
        IList<string> morphFields = null;
        foreach (string datum in SplitMorphData(unparsed))
        {
            if (datum.StartsWith("ph:", StringComparison.Ordinal))
            {
                AddPhoneticRepEntries(word, datum.Substring(3));
            }
            else
            {
                if (morphFields == null)
                    morphFields = new List<string>(1);
                morphFields.Add(datum);
            }
        }

        return morphFields == null ? Collections.EmptyList<string>() : morphFields;
    }

    private int AddMorphFields(Dictionary<string, int> indices, string morphFields)
    {
        if (indices.TryGetValue(morphFields, out int alreadyCached))
        {
            return alreadyCached;
        }

        int index = morphData.Count;
        indices.Put(morphFields, index);
        morphData.Add(morphFields);
        return index;
    }

    private void AddPhoneticRepEntries(string word, string ph)
    {
        // e.g. "pretty ph:prity ph:priti->pretti" to suggest both prity->pretty and pritier->prettiest
        int arrow = ph.IndexOf("->", StringComparison.Ordinal);
        string pattern;
        string replacement;
        if (arrow > 0)
        {
            pattern = ph.Substring(0, arrow);
            replacement = ph.Substring(arrow + 2);
        }
        else
        {
            pattern = ph;
            replacement = word;
        }

        // when the ph: field ends with *, strip last character of pattern and replacement
        // e.g., "pretty ph:prity*" results in "prit->prett" replacement instead of "prity->pretty",
        // to get both prity->pretty and pritiest->prettiest suggestions.
        if (pattern.EndsWith("*", StringComparison.Ordinal) && pattern.Length > 2 && replacement.Length > 1)
        {
            pattern = pattern.Substring(0, pattern.Length - 2);
            replacement = replacement.Substring(0, replacement.Length - 1);
        }

        // capitalize lowercase pattern for capitalized words to support
        // good suggestions also for capitalized misspellings,
        // e.g. Wednesday ph:wendsay results in wendsay -> Wednesday and Wendsay -> Wednesday.
        if (WordCaseUtils.CaseOf(word) == WordCase.TITLE && WordCaseUtils.CaseOf(pattern) == WordCase.LOWER)
        {
            // add also lowercase word in the case of German or
            // Hungarian to support lowercase suggestions lowercased by
            // compound word generation or derivational suffixes
            // for example by adjectival suffix "-i" of geographical names in Hungarian:
            // Massachusetts ph:messzecsuzec
            // messzecsuzeci -> massachusettsi (adjective)
            // For lowercasing by conditional PFX rules, see e.g. germancompounding test
            if (HasLanguage("de", "hu"))
            {
                repTable.Add(new RepEntry(pattern, ToLowerCase(replacement)));
            }

            repTable.Add(new RepEntry(ToTitleCase(pattern), replacement));
        }

        repTable.Add(new RepEntry(pattern, replacement));
    }

    internal virtual bool IsDotICaseChangeDisallowed(char[] word)
    {
        return word[0] == 'İ' && !alternateCasing;
    }

    private void ParseAlias(string line)
    {
        string[] ruleArgs = line.SplitRegex("\\s+");
        if (aliases == null)
        {
            // first line should be the aliases count
            int count = int.Parse(ruleArgs[1], CultureInfo.InvariantCulture);
            aliases = new string[count];
        }
        else
        {
            // an alias can map to no flags
            string aliasValue = ruleArgs.Length == 1 ? "" : ruleArgs[1];
            aliases[aliasCount++] = aliasValue;
        }
    }

    private string GetAliasValue(int id)
    {
        try
        {
            return aliases[id - 1];
        }
        catch (IndexOutOfRangeException ex)
        {
            throw new ArgumentException("Bad flag alias number:" + id, ex);
        }
    }

    private void ParseMorphAlias(string line)
    {
        if (morphAliases == null)
        {
            // first line should be the aliases count
            int count = int.Parse(line.Substring(3), CultureInfo.InvariantCulture);
            morphAliases = new string[count];
        }
        else
        {
            // leave the space
            string arg = line.Substring(2);
            morphAliases[morphAliasCount++] = arg;
        }
    }

    private IList<string> SplitMorphData(string morphData)
    {
        // first see if it's an alias
        if (morphAliasCount > 0)
        {
            try
            {
                int alias = int.Parse(morphData.Trim(), CultureInfo.InvariantCulture);
                morphData = morphAliases[alias - 1];
            }
            catch (Exception e) when (e is FormatException or OverflowException)
            {
            }
        }

        if (morphData.IsBlank())
        {
            return Collections.EmptyList<string>();
        }

        IList<string> result = null;
        int start = 0;
        for (int i = 0; i <= morphData.Length; i++)
        {
            if (i == morphData.Length || Char.IsWhiteSpace(morphData.CharAt(i)))
            {
                if (i - start > 3 && Character.IsLetter(morphData.CharAt(start)) && Character.IsLetter(morphData.CharAt(start + 1)) && morphData.CharAt(start + 2) == ':')
                {
                    if (result == null)
                        result = new List<string>();
                    result.Add(morphData.Substring(start, i - start));
                }

                start = i + 1;
            }
        }

        return result == null ? new List<string>() : result;
    }

    internal virtual bool HasFlag(IntsRef forms, char flag)
    {
        int formStep = FormStep();
        for (int i = 0; i < forms.length; i += formStep)
        {
            if (HasFlag(forms.ints[forms.offset + i], flag))
            {
                return true;
            }
        }

        return false;
    }

    internal virtual bool IsFlagAppendedByAffix(int affixId, char flag)
    {
        if (affixId < 0 || flag == FLAG_UNSET)
            return false;
        int appendId = AffixData(affixId, AFFIX_APPEND);
        return HasFlag(appendId, flag);
    }

    /// <summary>
    /// Abstraction of the process of parsing flags taken from the affix and dic files
    /// </summary>
    internal abstract class FlagParsingStrategy
    {
        // we don't check the flag count, as Hunspell accepts longer sequences
        // https://github.com/hunspell/hunspell/issues/707
        internal static readonly bool checkFlags = false;
        /// <summary>
        /// Parses the given String into a single flag
        /// </summary>
        /// <param name = "rawFlag">String to parse into a flag</param>
        /// <returns>Parsed flag</returns>
        internal virtual char ParseFlag(string rawFlag)
        {
            char[] flags = ParseFlags(rawFlag);
            if (checkFlags && flags.Length != 1)
            {
                throw new ArgumentException("expected only one flag, got: " + rawFlag);
            }

            return flags[0];
        }

        /// <summary>
        /// Parses the given String into multiple flags
        /// </summary>
        /// <param name = "rawFlags">String to parse into flags</param>
        /// <returns>Parsed flags</returns>
        internal abstract char[] ParseFlags(string rawFlags);
        /// <summary>
        /// </summary>
        /// <returns>the original string representation of the given flag encoded by {@link #parseFlags}.</returns>
        internal abstract string PrintFlag(char flag);
        /// <summary>
        /// </summary>
        /// <returns>a presentable sorted concatenation of {@link #printFlag} results</returns>
        internal virtual string PrintFlags(char[] encodedFlags)
        {
            IList<string> printed = new List<string>();
            foreach (char c in encodedFlags)
            {
                if (c >= DEFAULT_FLAGS)
                    continue;
                printed.Add(PrintFlag(c));
            }

            string delimiter = this is NumFlagParsingStrategy ? "," : "";
            return printed.Stream().Sorted().Collect(Collectors.Joining(delimiter));
        }

        /// <summary>
        /// Parse flags from a string resulting from {@link #printFlags}
        /// </summary>
        internal virtual char[] ParseUtfFlags(string flagsInUtf)
        {
            return ParseFlags(flagsInUtf);
        }
    }

    /// <summary>
    /// Simple implementation of {@link FlagParsingStrategy} that treats the chars in each String as a
    /// individual flags. Can be used with both the ASCII and UTF-8 flag types.
    /// </summary>
    private class SimpleFlagParsingStrategy : FlagParsingStrategy
    {
        internal override char[] ParseFlags(string rawFlags)
        {
            return rawFlags.ToCharArray();
        }

        internal override string PrintFlag(char flag)
        {
            return Convert.ToString(flag);
        }
    }

    /// <summary>
    /// Used to read flags as UTF-8 even if the rest of the file is in the default (8-bit) encoding
    /// </summary>
    private class DefaultAsUtf8FlagParsingStrategy : FlagParsingStrategy
    {
        internal override char[] ParseFlags(string rawFlags)
        {
            return Encoding.UTF8.GetString(DEFAULT_CHARSET.GetBytes(rawFlags)).ToArray();
        }

        internal override string PrintFlag(char flag)
        {
            return Convert.ToString(flag);
        }

        internal override char[] ParseUtfFlags(string flagsInUtf)
        {
            return flagsInUtf.ToCharArray();
        }
    }

    /// <summary>
    /// Implementation of {@link FlagParsingStrategy} that assumes each flag is encoded in its
    /// numerical form. In the case of multiple flags, each number is separated by a comma.
    /// </summary>
    private class NumFlagParsingStrategy : FlagParsingStrategy
    {
        internal override char[] ParseFlags(string rawFlags)
        {
            StringBuilder result = new StringBuilder();
            StringBuilder group = new StringBuilder();
            for (int i = 0; i <= rawFlags.Length; i++)
            {
                if (i == rawFlags.Length || rawFlags.CharAt(i) == ',')
                {
                    if (group.Length > 0)
                    {
                        // ignoring empty flags (this happens in danish, for example)
                        int flag =  Convert.ToInt32(group.ToString(), 10);
                        if (flag >= DEFAULT_FLAGS)
                        {
                            // accept 0 due to https://github.com/hunspell/hunspell/issues/708
                            throw new ArgumentException("Num flags should be between 0 and " + DEFAULT_FLAGS + ", found " + flag);
                        }

                        result.Append((char)(flag));
                        group.SetLength(0);
                    }
                }
                else if (rawFlags.CharAt(i) >= '0' && rawFlags.CharAt(i) <= '9')
                {
                    group.Append(rawFlags.CharAt(i));
                }
            }

            return result.ToString().ToCharArray();
        }

        internal override string PrintFlag(char flag)
        {
            return Convert.ToString((int)(flag), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Implementation of {@link FlagParsingStrategy} that assumes each flag is encoded as two ASCII
    /// characters whose codes must be combined into a single character.
    /// </summary>
    private class DoubleASCIIFlagParsingStrategy : FlagParsingStrategy
    {
        internal override char[] ParseFlags(string rawFlags)
        {
            if (checkFlags && rawFlags.Length % 2 == 1)
            {
                throw new ArgumentException("Invalid flags (should be even number of characters): " + rawFlags);
            }

            char[] flags = new char[rawFlags.Length / 2];
            for (int i = 0; i < flags.Length; i++)
            {
                char f1 = rawFlags.CharAt(i * 2);
                char f2 = rawFlags.CharAt(i * 2 + 1);
                if (f1 >= 256 || f2 >= 256)
                {
                    throw new ArgumentException("Invalid flags (LONG flags must be double ASCII): " + rawFlags);
                }

                flags[i] = (char)((f1 << 8 | f2));
            }

            return flags;
        }

        internal override string PrintFlag(char flag)
        {
            return new string (new char[] { (char)(((flag & 0xff00) >>> 8)), (char)((flag & 0xff)) });
        }
    }

    internal virtual bool HasFlag(int entryId, char flag)
    {
        return flagLookup.HasFlag(entryId, flag);
    }

    internal virtual bool MayNeedInputCleaning()
    {
        return ignoreCase || ignore != null || iconv != null;
    }

    internal virtual bool NeedsInputCleaning(ICharSequence input)
    {
        if (MayNeedInputCleaning())
        {
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input.CharAt(i);
                if (ignore != null && DummyArrays.BinarySearch(ignore, ch) >= 0 || ignoreCase && CaseFold(ch) != ch || iconv != null && iconv.MightReplaceChar(ch))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal virtual StringBuilder CleanInput(ICharSequence input, StringBuilder reuse)
    {
        reuse.SetLength(0);
        for (int i = 0; i < input.Length; i++)
        {
            char ch = input.CharAt(i);
            if (ignore != null && DummyArrays.BinarySearch(ignore, ch) >= 0)
            {
                continue;
            }

            if (ignoreCase && iconv == null)
            {
                // if we have no input conversion mappings, do this on-the-fly
                ch = CaseFold(ch);
            }

            reuse.Append(ch);
        }

        if (iconv != null)
        {
            iconv.ApplyMappings(reuse);
            if (ignoreCase)
            {
                for (int i = 0; i < reuse.Length; i++)
                {
                    reuse.SetCharAt(i, CaseFold(reuse.CharAt(i)));
                }
            }
        }

        return reuse;
    }

    internal static char[] ToSortedCharArray(CharHashSet set)
    {
        char[] chars = set.ToArray();
        DummyArrays.Sort(chars);
        return chars;
    }

    internal virtual bool IsSecondStagePrefix(char flag)
    {
        return DummyArrays.BinarySearch(secondStagePrefixFlags, flag) >= 0;
    }

    internal virtual bool IsSecondStageSuffix(char flag)
    {
        return DummyArrays.BinarySearch(secondStageSuffixFlags, flag) >= 0;
    }

    /// <summary>
    /// folds single character (according to LANG if present)
    /// </summary>
    internal virtual char CaseFold(char c)
    {
        if (alternateCasing)
        {
            if (c == 'I')
            {
                return 'ı';
            }
            else if (c == 'İ')
            {
                return 'i';
            }
            else
            {
                return CharUtils.ToLower(c);
            }
        }
        else
        {
            return CharUtils.ToLower(c);
        }
    }

    /// <summary>
    /// Returns true if this dictionary was constructed with the {@code ignoreCase} option
    /// </summary>
    public virtual bool GetIgnoreCase()
    {
        return ignoreCase;
    }

    /// <summary>
    /// Returns the default temporary directory pointed to by {@code java.io.tmpdir}. If not accessible
    /// or not available, an IOException is thrown.
    /// </summary>
    internal static System.IO.DirectoryInfo GetDefaultTempDir()
    {
        string tmpDir = DummySystem.GetProperty("java.io.tmpdir");
        if (tmpDir == null)
        {
            throw new System.IO.IOException("No temporary path (java.io.tmpdir)?");
        }

        System.IO.DirectoryInfo tmpPath = new DirectoryInfo(tmpDir);
        if (!Files.IsWritable(tmpPath))
        {
            throw new System.IO.IOException("Temporary path not present or writable?: " + tmpPath.ToAbsolutePath());
        }

        return tmpPath;
    }

    /// <summary>
    /// Possible word breaks according to BREAK directives
    /// </summary>
    internal class Breaks
    {
        private static readonly ISet<string> MINUS = Collections.Singleton("-");
        internal static readonly Breaks DEFAULT = new Breaks(MINUS, MINUS, MINUS);
        internal readonly string[] starting, ending, middle;
        internal Breaks(ICollection<string> starting, ICollection<string> ending, ICollection<string> middle)
        {
            this.starting = starting.ToArray();
            this.ending = ending.ToArray();
            this.middle = middle.ToArray();
        }

        internal virtual bool IsNotEmpty()
        {
            return middle.Length > 0 || starting.Length > 0 || ending.Length > 0;
        }
    }
}