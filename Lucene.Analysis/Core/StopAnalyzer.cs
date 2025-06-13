using Lucene.Analysis;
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

namespace Lucene.Analysis.Core;
public sealed class StopAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Builds an analyzer with the stop words from the given set.
    /// </summary>
    /// <param name = "stopWords">Set of stop words</param>
    public StopAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given path.
    /// </summary>
    /// <param name = "stopwordsFile">File to load stop words from</param>
    /// <remarks>@seeWordlistLoader#getWordSet(Reader)</remarks>
    public StopAnalyzer(System.IO.DirectoryInfo stopwordsFile) : this(LoadStopwordSet(stopwordsFile))
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name = "stopwords">Reader to load stop words from</param>
    /// <remarks>@seeWordlistLoader#getWordSet(Reader)</remarks>
    public StopAnalyzer(System.IO.TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Creates {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} used to tokenize all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>{@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from a {@link
    ///     LetterTokenizer} filtered with {@link StopFilter}</returns>
    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new LetterTokenizer();
        return new TokenStreamComponents(source, new StopFilter(new LowerCaseFilter(source), stopwords));
    }

    protected override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}