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

namespace Lucene.Analysis.Email;
public sealed class UAX29URLEmailAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Default maximum allowed token length
    /// </summary>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH;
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
    public UAX29URLEmailAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the default stop words ({@link #STOP_WORDS_SET}).
    /// </summary>
    public UAX29URLEmailAnalyzer() : this(STOP_WORDS_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name = "stopwords">Reader to read stop words from</param>
    /// <remarks>@seeorg.apache.lucene.analysis.WordlistLoader#getWordSet(java.io.Reader)</remarks>
    public UAX29URLEmailAnalyzer(System.IO.TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use {@code LengthFilter} to remove long tokens. The default
    /// is {@link UAX29URLEmailAnalyzer#DEFAULT_MAX_TOKEN_LENGTH}.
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
        UAX29URLEmailTokenizer src = new UAX29URLEmailTokenizer();
        src.SetMaxTokenLength(maxTokenLength);
        TokenStream tok = new LowerCaseFilter(src);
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