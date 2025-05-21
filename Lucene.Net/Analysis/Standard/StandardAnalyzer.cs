using Org.Apache.Lucene.Analysis;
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

namespace Org.Apache.Lucene.Analysis.Standard;
public sealed class StandardAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Default maximum allowed token length
    /// </summary>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = 255;
    private int maxTokenLength = DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopWords">stop words</param>
    public StandardAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with no stop words.
    /// </summary>
    public StandardAnalyzer() : this(CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name = "stopwords">Reader to read stop words from</param>
    /// <remarks>@seeWordlistLoader#getWordSet(Reader)</remarks>
    public StandardAnalyzer(System.IO.TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use {@code LengthFilter} to remove long tokens. The default
    /// is {@link StandardAnalyzer#DEFAULT_MAX_TOKEN_LENGTH}.
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        maxTokenLength = length;
    }

    /// <summary>
    /// Returns the current maximum token length
    /// </summary>
    /// <remarks>@see#setMaxTokenLength</remarks>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        StandardTokenizer src = new StandardTokenizer();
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