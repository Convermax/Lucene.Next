using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Hunspell;
public sealed class HunspellStemFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly PositionIncrementAttribute posIncAtt;
    private readonly KeywordAttribute keywordAtt;
    private readonly Stemmer stemmer;
    private IList<CharsRef> buffer;
    private State savedState;
    private readonly bool dedup;
    private readonly bool longestOnly;
    /// <summary>
    /// Create a {@link HunspellStemFilter} outputting all possible stems.
    /// </summary>
    /// <remarks>@see#HunspellStemFilter(TokenStream, Dictionary, boolean)</remarks>
    public HunspellStemFilter(TokenStream input, Dictionary dictionary) : this(input, dictionary, true)
    {
    }

    /// <summary>
    /// Create a {@link HunspellStemFilter} outputting all possible stems.
    /// </summary>
    /// <remarks>@see#HunspellStemFilter(TokenStream, Dictionary, boolean, boolean)</remarks>
    public HunspellStemFilter(TokenStream input, Dictionary dictionary, bool dedup) : this(input, dictionary, dedup, false)
    {
    }

    /// <summary>
    /// Creates a new HunspellStemFilter that will stem tokens from the given TokenStream using affix
    /// rules in the provided Dictionary
    /// </summary>
    /// <param name = "input">TokenStream whose tokens will be stemmed</param>
    /// <param name = "dictionary">HunspellDictionary containing the affix rules and words that will be used to
    ///     stem the tokens</param>
    /// <param name = "longestOnly">true if only the longest term should be output.</param>
    public HunspellStemFilter(TokenStream input, Dictionary dictionary, bool dedup, bool longestOnly) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));

        // don't waste time deduping if longestOnly is set
        this.dedup = dedup && longestOnly == false;
        this.stemmer = new Stemmer(dictionary);
        this.longestOnly = longestOnly;
    }

    public override bool IncrementToken()
    {
        if (buffer != null && !buffer.IsEmpty())
        {
            CharsRef nextStem = buffer.Remove(0);
            RestoreState(savedState);
            posIncAtt.SetPositionIncrement(0);
            termAtt.SetEmpty().Append(nextStem);
            return true;
        }

        if (!input.IncrementToken())
        {
            return false;
        }

        if (keywordAtt.IsKeyword())
        {
            return true;
        }

        buffer = dedup ? stemmer.UniqueStems(termAtt.Buffer(), termAtt.Length) : stemmer.Stem(termAtt.Buffer(), termAtt.Length);
        if (buffer.IsEmpty())
        {
            // we do not know this word, return it unchanged
            return true;
        }

        if (longestOnly && buffer.Count > 1)
        {
            buffer.Sort(WrapperUtils.Create<CharsRef>((o1, o2) =>
            {
                int cmp = o2.length.CompareTo(o1.length);
                if (cmp == 0)
                {
                    // tie break on text
                    return o2.CompareTo(o1);
                }
                else
                {
                    return cmp;
                }
            }));
        }

        CharsRef stem = buffer.Remove(0);
        termAtt.SetEmpty().Append(stem);
        if (longestOnly)
        {
            buffer.Clear();
        }
        else
        {
            if (!buffer.IsEmpty())
            {
                savedState = CaptureState();
            }
        }

        return true;
    }

    public override void Reset()
    {
        base.Reset();
        buffer = null;
    }
}