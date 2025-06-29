using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using static Lucene.Analysis.Miscellaneous.StemmerOverrideFilter;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Util;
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

namespace Lucene.Analysis.Nl;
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
            catch (System.IO.IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new System.IO.IOException("Unable to load default stopword set", ex);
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
    /// Builds an analyzer with the default stop words ({@link #getDefaultStopSet()}) and a few default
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
            catch (System.IO.IOException ex)
            {
                throw new Exception("can not build stem dict", ex);
            }
        }
    }

    /// <summary>
    /// Returns a (possibly reused) {@link TokenStream} which tokenizes all the text in the provided
    /// {@link Reader}.
    /// </summary>
    /// <returns>A {@link TokenStream} built from a {@link StandardTokenizer} filtered with {@link
    ///     LowerCaseFilter}, {@link StopFilter}, {@link SetKeywordMarkerFilter} if a stem exclusion
    ///     set is provided, {@link StemmerOverrideFilter}, and {@link SnowballFilter}</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stoptable);
        if (!excltable.IsEmpty())
            result = new SetKeywordMarkerFilter(result, excltable);
        if (stemdict != null)
            result = new StemmerOverrideFilter(result, stemdict);
        result = new SnowballFilter(result, new global::Snowball.DutchStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}