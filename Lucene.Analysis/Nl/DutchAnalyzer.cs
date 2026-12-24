using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Util;
using Snowball;
using static Lucene.Analysis.Miscellaneous.StemmerOverrideFilter;

namespace Lucene.Analysis.Nl;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for Dutch language.
/// </para>
/// <para>
/// Supports an external list of stopwords (words that will not be indexed at all), an external
/// list of exclusions (word that will not be stemmed, but indexed) and an external list of word-stem
/// pairs that overrule the algorithm (dictionary stemming). A default set of stopwords is used
/// unless an alternative list is specified, but the exclusion list is empty by default.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class DutchAnalyzer : Analyzer
{
    /// <summary>
    /// File containing default Dutch stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "dutch_stop.txt";
    /// <summary>
    /// Returns an unmodifiable instance of the default stop-words set.
    /// </summary>
    /// <returns>an unmodifiable instance of the default stop-words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_STOP_SET;
    }

    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_STOP_SET;
        internal static readonly CharArrayMap<string> DEFAULT_STEM_DICT;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_STOP_SET = WordlistLoader.GetSnowballWordSet(IOUtils.RequireResourceNonNull(typeof(SnowballFilter).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE));
            }
            catch (IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new IOException("Unable to load default stopword set", ex);
            }

            DEFAULT_STEM_DICT = new CharArrayMap<string>(4, false);
            // otherwise fiet
            DEFAULT_STEM_DICT.Put("fiets", "fiets");
            // otherwise bromfiet
            DEFAULT_STEM_DICT.Put("bromfiets", "bromfiets");
            DEFAULT_STEM_DICT.Put("ei", "eier");
            DEFAULT_STEM_DICT.Put("kind", "kinder");
        }
    }

    /// <summary>
    /// Contains the stopwords used with the StopFilter.
    /// </summary>
    private readonly CharArraySet stoptable;
    /// <summary>
    /// Contains words that should be indexed but not stemmed.
    /// </summary>
    private readonly CharArraySet excltable;
    private readonly StemmerOverrideMap stemdict;
    /// <summary>
    /// Builds an analyzer with the default stop words (<see cref="GetDefaultStopSet()"/>) and a few default
    /// entries for the stem exclusion table.
    /// </summary>
    public DutchAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET, CharArraySet.EMPTY_SET, DefaultSetHolder.DEFAULT_STEM_DICT)
    {
    }

    public DutchAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET, DefaultSetHolder.DEFAULT_STEM_DICT)
    {
    }

    public DutchAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionTable) : this(stopwords, stemExclusionTable, DefaultSetHolder.DEFAULT_STEM_DICT)
    {
    }

    public DutchAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionTable, CharArrayMap<string> stemOverrideDict)
    {
        this.stoptable = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stopwords));
        this.excltable = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionTable));
        if (stemOverrideDict.IsEmpty())
        {
            this.stemdict = null;
        }
        else
        {
            // we don't need to ignore case here since we lowercase in this analyzer anyway
            StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(false);
            CharArrayMap<String>.EntryIterator iter = stemOverrideDict.EntrySet().GetEnumerator();
            CharsRefBuilder spare = new CharsRefBuilder();
            while (iter.HasNext())
            {
                char[] nextKey = iter.NextKey();
                spare.CopyChars(nextKey, 0, nextKey.Length);
                builder.Add(spare.Get(), CharBuffer.Wrap(iter.CurrentValue()));
            }

            try
            {
                this.stemdict = builder.Build();
            }
            catch (IOException ex)
            {
                throw new Exception("can not build stem dict", ex);
            }
        }
    }

    /// <summary>
    /// Returns a (possibly reused) <see cref="Lucene.Analysis.TokenStream"/> which tokenizes all the text in the provided
    /// <see cref="TextReader"/>.
    /// </summary>
    /// <returns>A <see cref="Lucene.Analysis.TokenStream"/> built from a <see cref="StandardTokenizer"/> filtered with <c>LowerCaseFilter</c>, <c>StopFilter</c>, <see cref="SetKeywordMarkerFilter"/> if a stem exclusion
    ///     set is provided, <see cref="StemmerOverrideFilter"/>, and <see cref="SnowballFilter"/></returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stoptable);
        if (!excltable.IsEmpty())
            result = new SetKeywordMarkerFilter(result, excltable);
        if (stemdict != null)
            result = new StemmerOverrideFilter(result, stemdict);
        result = new SnowballFilter(result, new DutchStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
