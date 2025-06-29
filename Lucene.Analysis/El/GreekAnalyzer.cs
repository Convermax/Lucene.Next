using Lucene.Analysis;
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

namespace Lucene.Analysis.El;
public sealed class GreekAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Greek stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.El.stopwords.txt";
    /// <summary>
    /// Returns a set of default Greek-stopwords
    /// </summary>
    /// <returns>a set of default Greek-stopwords</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_SET;
    }

    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_SET;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(GreekAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), "#");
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
    /// Builds an analyzer with the default stop words.
    /// </summary>
    public GreekAnalyzer() : this(DefaultSetHolder.DEFAULT_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// 
    /// <p><b>NOTE:</b> The stopwords set should be pre-processed with the logic of {@link
    /// GreekLowerCaseFilter} for best results.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public GreekAnalyzer(CharArraySet stopwords) : base(stopwords)
    {
    }

    /// <summary>
    /// Creates {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} used to tokenize all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>{@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from a {@link
    ///     StandardTokenizer} filtered with {@link GreekLowerCaseFilter}, {@link StopFilter}, and
    ///     {@link GreekStemFilter}</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new GreekLowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        result = new GreekStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new GreekLowerCaseFilter(@in);
    }
}