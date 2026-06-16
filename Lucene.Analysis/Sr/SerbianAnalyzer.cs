using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Util;
using Org.Tartarus.Snowball.Ext;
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

namespace Lucene.Analysis.Sr;
public class SerbianAnalyzer : StopwordAnalyzerBase
{
    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// File containing default Serbian stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "stopwords.txt";
    /// <summary>
    /// The comment character in the stopwords file. All lines prefixed with this will be ignored.
    /// </summary>
    private static readonly string STOPWORDS_COMMENT = "#";
    /// <summary>
    /// Returns an unmodifiable instance of the default stop words set.
    /// </summary>
    /// <returns>default stop words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return SerbianAnalyzer.DefaultSetHolder.DEFAULT_STOP_SET;
    }

    /// <summary>
    /// Atomically loads the DEFAULT_STOP_SET in a lazy fashion once the outer class accesses the
    /// static final set the first time.;
    /// </summary>
    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_STOP_SET;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(SerbianAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), STOPWORDS_COMMENT);
            }
            catch (System.IO.IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new System.IO.IOException("Unable to load default stopword set", ex);
            }
        }
    }

    /// <summary>
    /// Builds an analyzer with the default stop words: {@link #DEFAULT_STOPWORD_FILE}.
    /// </summary>
    public SerbianAnalyzer() : this(SerbianAnalyzer.DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public SerbianAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a {@link SetKeywordMarkerFilter} before stemming.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionSet">a set of terms not to be stemmed</param>
    public SerbianAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} which tokenizes all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>A {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from an
    ///     {@link StandardTokenizer} filtered with {@link LowerCaseFilter}, {@link StopFilter}, {@link
    ///     SetKeywordMarkerFilter} if a stem exclusion set is provided, {@link SnowballFilter} ({@link
    ///     SerbianStemmer} https://snowballstem.org/algorithms/serbian/stemmer.html), and {@link
    ///     SerbianNormalizationFilter}.</returns>
    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        result = new SnowballFilter(result, new SerbianStemmer());
        result = new SerbianNormalizationFilter(result);
        return new TokenStreamComponents(source, result);
    }

    protected override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}