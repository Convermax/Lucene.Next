using Lucene.Analysis;
using Lucene.Analysis.En;
using Lucene.Analysis.Standard;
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

namespace Lucene.Analysis.Classic;
public sealed class ClassicAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Default maximum allowed token length
    /// </summary>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = 255;
    private int maxTokenLength = DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// An unmodifiable set containing some common English words that are usually not useful for
    /// searching.
    /// </summary>
    public static readonly CharArraySet STOP_WORDS_SET = EnglishAnalyzer.ENGLISH_STOP_WORDS_SET;
    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopWords">stop words</param>
    public ClassicAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the default stop words ({@link #STOP_WORDS_SET}).
    /// </summary>
    public ClassicAnalyzer() : this(STOP_WORDS_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name = "stopwords">Reader to read stop words from</param>
    /// <remarks>@seeWordlistLoader#getWordSet(Reader)</remarks>
    public ClassicAnalyzer(System.IO.TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Set maximum allowed token length. If a token is seen that exceeds this length then it is
    /// discarded. This setting only takes effect the next time tokenStream or tokenStream is called.
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        maxTokenLength = length;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setMaxTokenLength</remarks>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        ClassicTokenizer src = new ClassicTokenizer();
        src.SetMaxTokenLength(maxTokenLength);
        TokenStream tok = new ClassicFilter(src);
        tok = new LowerCaseFilter(tok);
        tok = new StopFilter(tok, stopwords);
        return new TokenStreamComponents(((r) =>
        {
            src.SetMaxTokenLength(this.maxTokenLength);
            src.SetReader(r);
        }), tok);
    }

    protected override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}