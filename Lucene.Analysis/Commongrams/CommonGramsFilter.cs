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

namespace Lucene.Analysis.Commongrams;
[IgnoreRandomChains(reason: "LUCENE-4983")]
public sealed class CommonGramsFilter : TokenFilter
{
    public static readonly string GRAM_TYPE = "gram";
    private static readonly char SEPARATOR = '_';
    private readonly CharArraySet commonWords;
    private readonly StringBuilder buffer = new StringBuilder();
    private readonly CharTermAttribute termAttribute;
    private readonly OffsetAttribute offsetAttribute;
    private readonly TypeAttribute typeAttribute;
    private readonly PositionIncrementAttribute posIncAttribute;
    private readonly PositionLengthAttribute posLenAttribute;
    private int lastStartOffset;
    private bool lastWasCommon;
    private State savedState;
    /// <summary>
    /// Construct a token stream filtering the given input using a Set of common words to create
    /// bigrams. Outputs both unigrams with position increment and bigrams with position increment 0
    /// type=gram where one or both of the words in a potential bigram are in the set of common words .
    /// </summary>
    /// <param name = "input">TokenStream input in filter chain</param>
    /// <param name = "commonWords">The set of common words.</param>
    public CommonGramsFilter(TokenStream input, CharArraySet commonWords) : base(input)
    {
        this.commonWords = commonWords;
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAttribute = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        typeAttribute = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        posIncAttribute = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAttribute = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
    }

    /// <summary>
    /// Inserts bigrams for common words into a token stream. For each input token, output the token.
    /// If the token and/or the following token are in the list of common words also output a bigram
    /// with position increment 0 and type="gram"
    /// 
    /// <p>TODO:Consider adding an option to not emit unigram stopwords as in CDL XTF BigramStopFilter,
    /// CommonGramsQueryFilter would need to be changed to work with this.
    /// 
    /// <p>TODO: Consider optimizing for the case of three commongrams i.e "man of the year" normally
    /// produces 3 bigrams: "man-of", "of-the", "the-year" but with proper management of positions we
    /// could eliminate the middle bigram "of-the"and save a disk seek and a whole set of position
    /// lookups.
    /// </summary>
    public override bool IncrementToken()
    {
        // get the next piece of input
        if (savedState != null)
        {
            RestoreState(savedState);
            savedState = null;
            SaveTermBuffer();
            return true;
        }
        else if (!input.IncrementToken())
        {
            return false;
        }

        /* We build n-grams before and after stopwords.
         * When valid, the buffer always contains at least the separator.
         * If it's empty, there is nothing before this stopword.
         */
        if (lastWasCommon || (IsCommon() && buffer.Length > 0))
        {
            savedState = CaptureState();
            GramToken();
            return true;
        }

        SaveTermBuffer();
        return true;
    }

    public override void Reset()
    {
        base.Reset();
        lastWasCommon = false;
        savedState = null;
        buffer.SetLength(0);
    }

    /// <summary>
    /// Determines if the current token is a common term
    /// </summary>
    /// <returns>{@code true} if the current token is a common term, {@code false} otherwise</returns>
    private bool IsCommon()
    {
        return commonWords != null && commonWords.Contains(termAttribute.Buffer(), 0, termAttribute.Length);
    }

    /// <summary>
    /// Saves this information to form the left part of a gram
    /// </summary>
    private void SaveTermBuffer()
    {
        buffer.SetLength(0);
        buffer.Append(termAttribute.Buffer(), 0, termAttribute.Length);
        buffer.Append(SEPARATOR);
        lastStartOffset = offsetAttribute.StartOffset();
        lastWasCommon = IsCommon();
    }

    /// <summary>
    /// Constructs a compound token.
    /// </summary>
    private void GramToken()
    {
        buffer.Append(termAttribute.Buffer(), 0, termAttribute.Length);
        int endOffset = offsetAttribute.EndOffset();
        ClearAttributes();
        int length = buffer.Length;
        char[] termText = termAttribute.Buffer();
        if (length > termText.Length)
        {
            termText = termAttribute.ResizeBuffer(length);
        }

        buffer.GetChars(0, length, termText, 0);
        termAttribute.SetLength(length);
        posIncAttribute.SetPositionIncrement(0);
        // bigram
        posLenAttribute.SetPositionLength(2);
        offsetAttribute.SetOffset(lastStartOffset, endOffset);
        typeAttribute.SetType(GRAM_TYPE);
        buffer.SetLength(0);
    }
}