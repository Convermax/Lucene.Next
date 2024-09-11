using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis;
public class StopFilter : FilteringTokenFilter
{
    private readonly CharArraySet stopWords;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Constructs a filter which removes words from the input TokenStream that are named in the Set.
    /// </summary>
    /// <param name = "in">Input stream</param>
    /// <param name = "stopWords">A {@link CharArraySet} representing the stopwords.</param>
    /// <remarks>@see#makeStopSet(java.lang.String...)</remarks>
    public StopFilter(TokenStream @in, CharArraySet stopWords) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.stopWords = Objects.RequireNonNull(stopWords, "stopWords");
    }

    /// <summary>
    /// Builds a Set from an array of stop words, appropriate for passing into the StopFilter
    /// constructor. This permits this stopWords construction to be cached once when an Analyzer is
    /// constructed.
    /// </summary>
    /// <param name = "stopWords">An array of stopwords</param>
    /// <remarks>@see#makeStopSet(java.lang.String[], boolean) passing false to ignoreCase</remarks>
    public static CharArraySet MakeStopSet(params string[] stopWords)
    {
        return MakeStopSet(stopWords, false);
    }

    /// <summary>
    /// Builds a Set from an array of stop words, appropriate for passing into the StopFilter
    /// constructor. This permits this stopWords construction to be cached once when an Analyzer is
    /// constructed.
    /// </summary>
    /// <param name = "stopWords">A List of Strings or char[] or any other toString()-able list representing the
    ///     stopwords</param>
    /// <returns>A Set ({@link CharArraySet}) containing the words</returns>
    /// <remarks>@see#makeStopSet(java.lang.String[], boolean) passing false to ignoreCase</remarks>
    public static CharArraySet MakeStopSet(IList<string> stopWords)
    {
        return MakeStopSet(stopWords, false);
    }

    /// <summary>
    /// Creates a stopword set from the given stopword array.
    /// </summary>
    /// <param name = "stopWords">An array of stopwords</param>
    /// <param name = "ignoreCase">If true, all words are lower cased first.</param>
    /// <returns>a Set containing the words</returns>
    public static CharArraySet MakeStopSet(string[] stopWords, bool ignoreCase)
    {
        return MakeStopSet(DummyArrays.AsList(Objects.RequireNonNull(stopWords, "stopWords")), ignoreCase);
    }

    /// <summary>
    /// Creates a stopword set from the given stopword list.
    /// </summary>
    /// <param name = "stopWords">A List of Strings or char[] or any other toString()-able list representing the
    ///     stopwords</param>
    /// <param name = "ignoreCase">if true, all words are lower cased first</param>
    /// <returns>A Set ({@link CharArraySet}) containing the words</returns>
    public static CharArraySet MakeStopSet(IList<string> stopWords, bool ignoreCase)
    {
        Objects.RequireNonNull(stopWords, "stopWords");
        CharArraySet stopSet = new CharArraySet(stopWords.Count, ignoreCase);
        stopSet.AddAll(stopWords);
        return stopSet;
    }

    /// <summary>
    /// Returns the next input Token whose term() is not a stop word.
    /// </summary>
    protected override bool Accept()
    {
        return !stopWords.Contains(termAtt.Buffer(), 0, termAtt.Length);
    }
}