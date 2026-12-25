using Lucene.Analysis.Standard;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Cjk;

/// <summary>
/// <para>
/// Forms bigrams of CJK terms that are generated from StandardTokenizer or ICUTokenizer.
/// </para>
/// <para>
/// CJK types are set by these tokenizers, but you can also use <c>CJKBigramFilter(TokenStream, int)</c> to explicitly control which of the CJK scripts are turned
/// into bigrams.
/// </para>
/// <para>
/// By default, when a CJK character has no adjacent characters to form a bigram, it is output in
/// unigram form. If you want to always output both unigrams and bigrams, set the <c>outputUnigrams</c> flag in <see cref="CJKBigramFilter.CJKBigramFilter(TokenStream, int, bool)"/>.
/// This can be used for a combined unigram+bigram approach.
/// </para>
/// <para>
/// Unlike ICUTokenizer, StandardTokenizer does not split at script boundaries. Korean Hangul
/// characters are treated the same as many other scripts' letters, and as a result,
/// StandardTokenizer can produce tokens that mix Hangul and non-Hangul characters, e.g. "한국abc".
/// Such mixed-script tokens are typed as <c>&lt;ALPHANUM&gt;</c> rather than <c>&lt;HANGUL&gt;</c>, and as a result, will not be converted to bigrams by CJKBigramFilter.
/// </para>
/// <para>
/// In all cases, all non-CJK input is passed thru unmodified.
/// </para>
/// </summary>
[IgnoreRandomChains(reason: "LUCENE-8092: doesn't handle graph inputs")]
public sealed class CJKBigramFilter : TokenFilter
{
    // configuration
    /// <summary>
    /// bigram flag for Han Ideographs
    /// </summary>
    public static readonly int Han = 1;
    /// <summary>
    /// bigram flag for Hiragana
    /// </summary>
    public static readonly int Hiragana = 2;
    /// <summary>
    /// bigram flag for Katakana
    /// </summary>
    public static readonly int Katakana = 4;
    /// <summary>
    /// bigram flag for Hangul
    /// </summary>
    public static readonly int Hangul = 8;
    /// <summary>
    /// when we emit a bigram, it's then marked as this type
    /// </summary>
    public static readonly string DoubleType = "<DOUBLE>";
    /// <summary>
    /// when we emit a unigram, it's then marked as this type
    /// </summary>
    public static readonly string SingleType = "<SINGLE>";
    // the types from standardtokenizer
    private static readonly string HanType = StandardTokenizer.TokenTypes[StandardTokenizer.Ideographic];
    private static readonly string HiraganaType = StandardTokenizer.TokenTypes[StandardTokenizer.Hiragana];
    private static readonly string KatakanaType = StandardTokenizer.TokenTypes[StandardTokenizer.Katakana];
    private static readonly string HangulType = StandardTokenizer.TokenTypes[StandardTokenizer.Hangul];
    // sentinel value for ignoring a script
    private static readonly object No = new object();
    // these are set to either their type or NO if we want to pass them thru
    private readonly object doHan;
    private readonly object doHiragana;
    private readonly object doKatakana;
    private readonly object doHangul;
    // true if we should output unigram tokens always
    private readonly bool outputUnigrams;
    // false = output unigram, true = output bigram
    private bool ngramState;
    private readonly ICharTermAttribute termAtt;
    private readonly ITypeAttribute typeAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IPositionLengthAttribute posLengthAtt;
    // buffers containing codepoint and offsets in parallel
    internal int[] buffer = new int[8];
    internal int[] startOffset = new int[8];
    internal int[] endOffset = new int[8];
    // length of valid buffer
    internal int bufferLen;
    // current buffer index
    internal int index;
    // the last end offset, to determine if we should bigram across tokens
    internal int lastEndOffset;
    private bool exhausted;
    /// <summary>
    /// Calls <see cref="Lucene.Analysis.Cjk.CJKBigramFilter.CJKBigramFilter(TokenStream, int)">CJKBigramFilter(in, HAN | HIRAGANA | KATAKANA | HANGUL)</see>
    /// </summary>
    public CJKBigramFilter(TokenStream @in) : this(@in, Han | Hiragana | Katakana | Hangul)
    {
    }

    /// <summary>
    /// Calls <see cref="Lucene.Analysis.Cjk.CJKBigramFilter.CJKBigramFilter(TokenStream, int, bool)">CJKBigramFilter(in, flags, false)</see>
    /// </summary>
    public CJKBigramFilter(TokenStream @in, int flags) : this(@in, flags, false)
    {
    }

    /// <summary>
    /// Create a new CJKBigramFilter, specifying which writing systems should be bigrammed, and whether
    /// or not unigrams should also be output.
    /// </summary>
    /// <param name="flags">OR'ed set from <see cref="Lucene.Analysis.Cjk.CJKBigramFilter.Han"/>, <see cref="Lucene.Analysis.Cjk.CJKBigramFilter.Hiragana"/>,
    ///     <see cref="Lucene.Analysis.Cjk.CJKBigramFilter.Katakana"/>, <see cref="Lucene.Analysis.Cjk.CJKBigramFilter.Hangul"/></param>
    /// <param name="outputUnigrams">true if unigrams for the selected writing systems should also be output.
    ///     when this is false, this is only done when there are no adjacent characters to form a
    ///     bigram.</param>
    public CJKBigramFilter(TokenStream @in, int flags, bool outputUnigrams) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute)); doHan = (flags & Han) == 0 ? No : HanType;
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute)); doHiragana = (flags & Hiragana) == 0 ? No : HiraganaType;
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute)); doKatakana = (flags & Katakana) == 0 ? No : KatakanaType;
        posLengthAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute)); doHangul = (flags & Hangul) == 0 ? No : HangulType;
        this.outputUnigrams = outputUnigrams;
    }

    /*
     * much of this complexity revolves around handling the special case of a
     * "lone cjk character" where cjktokenizer would output a unigram. this
     * is also the only time we ever have to captureState.
     */
    public override bool IncrementToken()
    {
        while (true)
        {
            if (HasBufferedBigram)
            {
                if (outputUnigrams)
                {
                    if (ngramState)
                    {
                        FlushBigram();
                    }
                    else
                    {
                        FlushUnigram();
                        index--;
                    }

                    ngramState = !ngramState;
                }
                else
                {
                    FlushBigram();
                }

                return true;
            }
            else if (DoNext())
            {
                string type = typeAtt.Type;
                if ((object)type == doHan || (object)type == doHiragana || (object)type == doKatakana || (object)type == doHangul)
                {
                    if (offsetAtt.StartOffset != lastEndOffset)
                    {
                        // unaligned, clear queue
                        if (HasBufferedUnigram)
                        {
                            loneState = CaptureState();
                            FlushUnigram();
                            return true;
                        }

                        index = 0;
                        bufferLen = 0;
                    }

                    Refill();
                }
                else
                {
                    if (HasBufferedUnigram)
                    {
                        loneState = CaptureState();
                        FlushUnigram();
                        return true;
                    }

                    return true;
                }
            }
            else
            {
                if (HasBufferedUnigram)
                {
                    // flush our remaining unigram
                    FlushUnigram();
                    return true;
                }

                return false;
            }
        }
    }

    // rarely used: only for "lone cjk characters", where we emit unigrams
    private State loneState;
    /// <summary>
    /// looks at next input token, returning false is none is available
    /// </summary>
    private bool DoNext()
    {
        if (loneState != null)
        {
            RestoreState(loneState);
            loneState = null;
            return true;
        }
        else
        {
            if (exhausted)
            {
                return false;
            }
            else if (input.IncrementToken())
            {
                return true;
            }
            else
            {
                exhausted = true;
                return false;
            }
        }
    }

    /// <summary>
    /// refills buffers with new data from the current token.
    /// </summary>
    private void Refill()
    {
        // compact buffers to keep them smallish if they become large
        // just a safety check, but technically we only need the last codepoint
        if (bufferLen > 64)
        {
            int last = bufferLen - 1;
            buffer[0] = buffer[last];
            startOffset[0] = startOffset[last];
            endOffset[0] = endOffset[last];
            bufferLen = 1;
            index -= last;
        }

        char[] termBuffer = termAtt.Buffer;
        int len = termAtt.Length;
        int start = offsetAtt.StartOffset;
        int end = offsetAtt.EndOffset;
        int newSize = bufferLen + len;
        buffer = ArrayUtil.Grow(buffer, newSize);
        startOffset = ArrayUtil.Grow(startOffset, newSize);
        endOffset = ArrayUtil.Grow(endOffset, newSize);
        lastEndOffset = end;
        if (end - start != len)
        {
            // crazy offsets (modified by synonym or charfilter): just preserve
            for (int i = 0, cp = 0; i < len; i += Character.CharCount(cp))
            {
                cp = buffer[bufferLen] = Character.CodePointAt(termBuffer, i, len);
                startOffset[bufferLen] = start;
                endOffset[bufferLen] = end;
                bufferLen++;
            }
        }
        else
        {
            // normal offsets
            for (int i = 0, cp = 0, cpLen = 0; i < len; i += cpLen)
            {
                cp = buffer[bufferLen] = Character.CodePointAt(termBuffer, i, len);
                cpLen = Character.CharCount(cp);
                startOffset[bufferLen] = start;
                start = endOffset[bufferLen] = start + cpLen;
                bufferLen++;
            }
        }
    }

    /// <summary>
    /// Flushes a bigram token to output from our buffer This is the normal case, e.g. ABC -&gt; AB BC
    /// </summary>
    private void FlushBigram()
    {
        ClearAttributes();
        char[] termBuffer = termAtt.ResizeBuffer(4); // maximum bigram length in code units (2 supplementaries)
        int len1 = Character.ToChars(buffer[index], termBuffer, 0);
        int len2 = len1 + Character.ToChars(buffer[index + 1], termBuffer, len1);
        termAtt.SetLength(len2);
        offsetAtt.SetOffset(startOffset[index], endOffset[index + 1]);
        typeAtt.Type = DoubleType;
        // when outputting unigrams, all bigrams are synonyms that span two unigrams
        if (outputUnigrams)
        {
            posIncAtt.PositionIncrement = 0;
            posLengthAtt.PositionLength = 2;
        }

        index++;
    }

    /// <summary>
    /// Flushes a unigram token to output from our buffer. This happens when we encounter isolated CJK
    /// characters, either the whole CJK string is a single character, or we encounter a CJK character
    /// surrounded by space, punctuation, english, etc, but not beside any other CJK.
    /// </summary>
    private void FlushUnigram()
    {
        ClearAttributes();
        // maximum unigram length (2 surrogates)
        char[] termBuffer = termAtt.ResizeBuffer(2);
        int len = Character.ToChars(buffer[index], termBuffer, 0);
        termAtt.SetLength(len);
        offsetAtt.SetOffset(startOffset[index], endOffset[index]);
        typeAtt.Type = SingleType;
        index++;
    }

    /// <summary>
    /// True if we have multiple codepoints sitting in our buffer
    /// </summary>
    private bool HasBufferedBigram => bufferLen - index > 1;

    /// <summary>
    /// True if we have a single codepoint sitting in our buffer, where its future (whether it is
    /// emitted as unigram or forms a bigram) depends upon not-yet-seen inputs.
    /// </summary>
    private bool HasBufferedUnigram
    {
        get
        {
            if (outputUnigrams)
            {
                // when outputting unigrams always
                return bufferLen - index == 1;
            }
            else
            {
                // otherwise it's only when we have a lone CJK character
                return bufferLen == 1 && index == 0;
            }
        }
    }

    public override void Reset()
    {
        base.Reset();
        bufferLen = 0;
        index = 0;
        lastEndOffset = 0;
        loneState = null;
        exhausted = false;
        ngramState = false;
    }
}
