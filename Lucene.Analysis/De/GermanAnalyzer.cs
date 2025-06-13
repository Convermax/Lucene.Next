using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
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

namespace Lucene.Analysis.De;
public sealed class GermanAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default German stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "german_stop.txt";
    /// <summary>
    /// Returns a set of default German-stopwords
    /// </summary>
    /// <returns>a set of default German-stopwords</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_SET;
    }

    private class DefaultSetHolder
    {
        private static readonly CharArraySet DEFAULT_SET;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_SET = WordlistLoader.GetSnowballWordSet(IOUtils.RequireResourceNonNull(typeof(SnowballFilter).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE));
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
    /// Contains the stopwords used with the {@link StopFilter}.
    /// </summary>
    /// <summary>
    /// Contains words that should be indexed but not stemmed.
    /// </summary>
    private readonly CharArraySet exclusionSet;
    /// <summary>
    /// Builds an analyzer with the default stop words: {@link #getDefaultStopSet()}.
    /// </summary>
    public GermanAnalyzer() : this(DefaultSetHolder.DEFAULT_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public GermanAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionSet">a stemming exclusion set</param>
    public GermanAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        exclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} used to tokenize all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>{@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from a {@link
    ///     StandardTokenizer} filtered with {@link LowerCaseFilter}, {@link StopFilter}, {@link
    ///     SetKeywordMarkerFilter} if a stem exclusion set is provided, {@link
    ///     GermanNormalizationFilter} and {@link GermanLightStemFilter}</returns>
    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        result = new SetKeywordMarkerFilter(result, exclusionSet);
        result = new GermanNormalizationFilter(result);
        result = new GermanLightStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    protected override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new GermanNormalizationFilter(result);
        return result;
    }
}