using Lucene.Analysis;
using Lucene.Analysis.Ar;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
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

namespace Lucene.Analysis.Fa;
public sealed class PersianAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Persian stopwords.
    /// 
    /// <p>Default stopword list is from http://members.unine.ch/jacques.savoy/clef/index.html The
    /// stopword list is BSD-Licensed.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Fa.stopwords.txt";
    /// <summary>
    /// The comment character in the stopwords file. All lines prefixed with this will be ignored
    /// </summary>
    public static readonly string STOPWORDS_COMMENT = "#";
    /// <summary>
    /// Returns an unmodifiable instance of the default stop-words set.
    /// </summary>
    /// <returns>an unmodifiable instance of the default stop-words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_STOP_SET;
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
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(PersianAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), STOPWORDS_COMMENT);
            }
            catch (System.IO.IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new System.IO.IOException("Unable to load default stopword set", ex);
            }
        }
    }

    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// Builds an analyzer with the default stop words: {@link #DEFAULT_STOPWORD_FILE}.
    /// </summary>
    public PersianAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public PersianAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop word. If a none-empty stem exclusion set is provided
    /// this analyzer will add a {@link SetKeywordMarkerFilter} before {@link PersianStemFilter}.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionSet">a set of terms not to be stemmed</param>
    public PersianAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} used to tokenize all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>{@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from a {@link
    ///     StandardTokenizer} filtered with {@link LowerCaseFilter}, {@link DecimalDigitFilter},
    ///     {@link ArabicNormalizationFilter}, {@link PersianNormalizationFilter}, Persian Stop words,
    ///     and {@link PersianStemFilter}.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new DecimalDigitFilter(result);
        result = new ArabicNormalizationFilter(result);
        /* additional persian-specific normalization */
        result = new PersianNormalizationFilter(result);
        /*
         * the order here is important: the stopword list is normalized with the
         * above!
         */
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
        {
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        }

        return new TokenStreamComponents(source, new PersianStemFilter(result));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new DecimalDigitFilter(result);
        result = new ArabicNormalizationFilter(result);
        /* additional persian-specific normalization */
        result = new PersianNormalizationFilter(result);
        return result;
    }

    /// <summary>
    /// Wraps the Reader with {@link PersianCharFilter}
    /// </summary>
    public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
    {
        return new PersianCharFilter(reader);
    }
}