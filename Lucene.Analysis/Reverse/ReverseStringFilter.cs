using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Reverse;

/// <summary>
/// <para>
/// Reverse token string, for example "country" =&gt; "yrtnuoc".
/// </para>
/// <para>
/// If <c>marker</c> is supplied, then tokens will be also prepended by that character. For
/// example, with a marker of &#x5C;u0001, "country" =&gt; "&#x5C;u0001yrtnuoc". This is useful when
/// implementing efficient leading wildcards search.
/// </para>
/// </summary>
public sealed class ReverseStringFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    private readonly char marker;
    private static readonly char NOMARKER = '\uffff';
    /// <summary>
    /// Example marker character: U+0001 (START OF HEADING)
    /// </summary>
    public static readonly char START_OF_HEADING_MARKER = '\u0001';
    /// <summary>
    /// Example marker character: U+001F (INFORMATION SEPARATOR ONE)
    /// </summary>
    public static readonly char INFORMATION_SEPARATOR_MARKER = '\u001f';
    /// <summary>
    /// Example marker character: U+EC00 (PRIVATE USE AREA: EC00)
    /// </summary>
    public static readonly char PUA_EC00_MARKER = '';
    /// <summary>
    /// Example marker character: U+200F (RIGHT-TO-LEFT MARK)
    /// </summary>
    public static readonly char RTL_DIRECTION_MARKER = '‏';
    /// <summary>
    /// <para>
    /// Create a new ReverseStringFilter that reverses all tokens in the supplied <see cref="Lucene.Analysis.TokenStream"/>.
    /// </para>
    /// <para>
    /// The reversed tokens will not be marked.
    /// </para>
    /// </summary>
    /// <param name="in"><see cref="Lucene.Analysis.TokenStream"/> to filter</param>
    public ReverseStringFilter(TokenStream @in) : this(@in, NOMARKER)
    {
    }

    /// <summary>
    /// <para>
    /// Create a new ReverseStringFilter that reverses and marks all tokens in the supplied <see cref="Lucene.Analysis.TokenStream"/>.
    /// </para>
    /// <para>
    /// The reversed tokens will be prepended (marked) by the <c>marker</c> character.
    /// </para>
    /// </summary>
    /// <param name="in"><see cref="Lucene.Analysis.TokenStream"/> to filter</param>
    /// <param name="marker">A character used to mark reversed tokens</param>
    public ReverseStringFilter(TokenStream @in, char marker) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.marker = marker;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            int len = termAtt.Length;
            if (marker != NOMARKER)
            {
                len++;
                termAtt.ResizeBuffer(len);
                termAtt.Buffer[len - 1] = marker;
            }

            Reverse(termAtt.Buffer, 0, len);
            termAtt.SetLength(len);
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Reverses the given input string
    /// </summary>
    /// <param name = "input">the string to reverse</param>
    /// <returns>the given input string in reversed order</returns>
    public static string Reverse(string input)
    {
        char[] charInput = input.ToCharArray();
        Reverse(charInput, 0, charInput.Length);
        return new string(charInput);
    }

    /// <summary>
    /// Reverses the given input buffer in-place
    /// </summary>
    /// <param name = "buffer">the input char array to reverse</param>
    public static void Reverse(char[] buffer)
    {
        Reverse(buffer, 0, buffer.Length);
    }

    /// <summary>
    /// Partially reverses the given input buffer in-place from offset 0 up to the given length.
    /// </summary>
    /// <param name = "buffer">the input char array to reverse</param>
    /// <param name = "len">the length in the buffer up to where the buffer should be reversed</param>
    public static void Reverse(char[] buffer, int len)
    {
        Reverse(buffer, 0, len);
    }

    /// <summary>
    /// Partially reverses the given input buffer in-place from the given offset up to the given
    /// length.
    /// </summary>
    /// <param name = "buffer">the input char array to reverse</param>
    /// <param name = "start">the offset from where to reverse the buffer</param>
    /// <param name = "len">the length in the buffer up to where the buffer should be reversed</param>
    public static void Reverse(char[] buffer, int start, int len)
    {
        /* modified version of Apache Harmony AbstractStringBuilder reverse0() */
        if (len < 2)
            return;
        int end = (start + len) - 1;
        char frontHigh = buffer[start];
        char endLow = buffer[end];
        bool allowFrontSur = true, allowEndSur = true;
        int mid = start + (len >> 1);
        for (int i = start; i < mid; ++i, --end)
        {
            char frontLow = buffer[i + 1];
            char endHigh = buffer[end - 1];
            bool surAtFront = allowFrontSur && char.IsSurrogatePair(frontHigh, frontLow);
            if (surAtFront && (len < 3))
            {
                // nothing to do since surAtFront is allowed and 1 char left
                return;
            }

            bool surAtEnd = allowEndSur && char.IsSurrogatePair(endHigh, endLow);
            allowFrontSur = allowEndSur = true;
            if (surAtFront == surAtEnd)
            {
                if (surAtFront)
                {
                    // both surrogates
                    buffer[end] = frontLow;
                    buffer[--end] = frontHigh;
                    buffer[i] = endHigh;
                    buffer[++i] = endLow;
                    frontHigh = buffer[i + 1];
                    endLow = buffer[end - 1];
                }
                else
                {
                    // neither surrogates
                    buffer[end] = frontHigh;
                    buffer[i] = endLow;
                    frontHigh = frontLow;
                    endLow = endHigh;
                }
            }
            else
            {
                if (surAtFront)
                {
                    // surrogate only at the front
                    buffer[end] = frontLow;
                    buffer[i] = endLow;
                    endLow = endHigh;
                    allowFrontSur = false;
                }
                else
                {
                    // surrogate only at the end
                    buffer[end] = frontHigh;
                    buffer[i] = endHigh;
                    frontHigh = frontLow;
                    allowEndSur = false;
                }
            }
        }

        if ((len & 0x01) == 1 && !(allowFrontSur && allowEndSur))
        {
            // only if odd length
            buffer[end] = allowFrontSur ? endLow : frontHigh;
        }
    }
}
