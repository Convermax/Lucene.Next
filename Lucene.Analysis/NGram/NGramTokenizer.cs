using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.NGram;

/// <summary>
/// <para>
/// Tokenizes the input into n-grams of the given size(s).
/// </para>
/// <para>
/// On the contrary to <see cref="NGramTokenFilter"/>, this class sets offsets so that characters
/// between startOffset and endOffset in the original stream are the same as the term chars.
/// </para>
/// <para>
/// For example, "abcde" would be tokenized as (minGram=2, maxGram=3):
///
/// <para><b>ngram tokens example</b></para>
/// </para>
/// <list type="table">
/// <item>
/// <term>Term</term>
/// <description>ab</description>
/// <description>abc</description>
/// <description>bc</description>
/// <description>bcd</description>
/// <description>cd</description>
/// <description>cde</description>
/// <description>de</description>
/// </item>
/// <item>
/// <term>Position increment</term>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// </item>
/// <item>
/// <term>Position length</term>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// <description>1</description>
/// </item>
/// <item>
/// <term>Offsets</term>
/// <description>[0,2[</description>
/// <description>[0,3[</description>
/// <description>[1,3[</description>
/// <description>[1,4[</description>
/// <description>[2,4[</description>
/// <description>[2,5[</description>
/// <description>[3,5[</description>
/// </item>
/// </list>
/// <para>
/// This tokenizer changed a lot in Lucene 4.4 in order to:
/// </para>
/// <list type="bullet">
/// <item><description>tokenize in a streaming fashion to support streams which are larger than 1024 chars (limit
///       of the previous version),</description></item>
/// <item><description>count grams based on unicode code points instead of java chars (and never split in the
///       middle of surrogate pairs),</description></item>
/// <item><description>give the ability to pre-tokenize the stream before computing
///       n-grams.</description></item>
/// </list>
/// <para>
/// Additionally, this class doesn't trim trailing whitespaces and emits tokens in a different
/// order, tokens are now emitted by increasing start offsets while they used to be emitted by
/// increasing lengths (which prevented from supporting large input streams).
/// </para>
/// </summary>
public class NGramTokenizer : Tokenizer
{
    public static readonly int DEFAULT_MIN_NGRAM_SIZE = 1;
    public static readonly int DEFAULT_MAX_NGRAM_SIZE = 2;
    private CharacterUtils.CharacterBuffer charBuffer;
    // like charBuffer, but converted to code points
    private int[] buffer;
    // remaining slice in buffer
    private int bufferStart, bufferEnd;
    private int offset;
    private int gramSize;
    private int minGram, maxGram;
    private bool exhausted;
    // last offset in the buffer that we checked
    private int lastCheckedChar;
    // last offset that we found to not be a token char
    private int lastNonTokenChar;
    // leading edges n-grams only
    private bool edgesOnly;
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IPositionLengthAttribute posLenAtt;
    private readonly IOffsetAttribute offsetAtt;
    internal NGramTokenizer(int minGram, int maxGram, bool edgesOnly)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        Init(minGram, maxGram, edgesOnly);
    }

    /// <summary>
    /// Creates NGramTokenizer with given min and max n-grams.
    /// </summary>
    /// <param name = "minGram">the smallest n-gram to generate</param>
    /// <param name = "maxGram">the largest n-gram to generate</param>
    public NGramTokenizer(int minGram, int maxGram) : this(minGram, maxGram, false)
    {
    }

    internal NGramTokenizer(AttributeFactory factory, int minGram, int maxGram, bool edgesOnly) : base(factory)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        Init(minGram, maxGram, edgesOnly);
    }

    /// <summary>
    /// Creates NGramTokenizer with given min and max n-grams.
    /// </summary>
    /// <param name="factory"><c>Lucene.Util.AttributeFactory</c> to use</param>
    /// <param name="minGram">the smallest n-gram to generate</param>
    /// <param name="maxGram">the largest n-gram to generate</param>
    public NGramTokenizer(AttributeFactory factory, int minGram, int maxGram) : this(factory, minGram, maxGram, false)
    {
    }

    /// <summary>
    /// Creates NGramTokenizer with default min and max n-grams.
    /// </summary>
    public NGramTokenizer() : this(DEFAULT_MIN_NGRAM_SIZE, DEFAULT_MAX_NGRAM_SIZE)
    {
    }

    private void Init(int minGram, int maxGram, bool edgesOnly)
    {
        if (minGram < 1)
        {
            throw new ArgumentException("minGram must be greater than zero");
        }

        if (minGram > maxGram)
        {
            throw new ArgumentException("minGram must not be greater than maxGram");
        }

        this.minGram = minGram;
        this.maxGram = maxGram;
        this.edgesOnly = edgesOnly;
        charBuffer = CharacterUtils.NewCharacterBuffer(2 * maxGram + 1024); // 2 * maxGram in case all code points require 2 chars and + 1024 for
        // buffering to not keep polling the Reader
        buffer = new int[charBuffer.GetBuffer().Length];
        // Make the term att large enough
        termAtt.ResizeBuffer(2 * maxGram);
    }

    public override bool IncrementToken()
    {
        ClearAttributes();
        // termination of this loop is guaranteed by the fact that every iteration
        // either advances the buffer (calls consumes()) or increases gramSize
        while (true)
        {
            // compact
            if (bufferStart >= bufferEnd - maxGram - 1 && !exhausted)
            {
                Array.Copy(buffer, bufferStart, buffer, 0, bufferEnd - bufferStart);
                bufferEnd -= bufferStart;
                lastCheckedChar -= bufferStart;
                lastNonTokenChar -= bufferStart;
                bufferStart = 0;
                // fill in remaining space
                exhausted = !CharacterUtils.Fill(charBuffer, input, buffer.Length - bufferEnd);
                // convert to code points
                bufferEnd += CharacterUtils.ToCodePoints(charBuffer.GetBuffer(), 0, charBuffer.GetLength(), buffer, bufferEnd);
            }

            // should we go to the next offset?
            if (gramSize > maxGram || (bufferStart + gramSize) > bufferEnd)
            {
                if (bufferStart + 1 + minGram > bufferEnd)
                {
                    if (Asserts.Enabled && !exhausted)
                        throw new InvalidOperationException("exhausted");
                    return false;
                }

                Consume();
                gramSize = minGram;
            }

            UpdateLastNonTokenChar();
            // retry if the token to be emitted was going to not only contain token chars
            bool termContainsNonTokenChar = lastNonTokenChar >= bufferStart && lastNonTokenChar < (bufferStart + gramSize);
            bool isEdgeAndPreviousCharIsTokenChar = edgesOnly && lastNonTokenChar != bufferStart - 1;
            if (termContainsNonTokenChar || isEdgeAndPreviousCharIsTokenChar)
            {
                Consume();
                gramSize = minGram;
                continue;
            }

            int length = CharacterUtils.ToChars(buffer, bufferStart, gramSize, termAtt.Buffer, 0);
            termAtt.SetLength(length);
            posIncAtt.SetPositionIncrement(1);
            posLenAtt.SetPositionLength(1);
            offsetAtt.SetOffset(CorrectOffset(offset), CorrectOffset(offset + length));
            ++gramSize;
            return true;
        }
    }

    private void UpdateLastNonTokenChar()
    {
        int termEnd = bufferStart + gramSize - 1;
        if (termEnd > lastCheckedChar)
        {
            for (int i = termEnd; i > lastCheckedChar; --i)
            {
                if (!IsTokenChar(buffer[i]))
                {
                    lastNonTokenChar = i;
                    break;
                }
            }

            lastCheckedChar = termEnd;
        }
    }

    /// <summary>
    /// Consume one code point.
    /// </summary>
    private void Consume()
    {
        offset += Character.CharCount(buffer[bufferStart++]);
    }

    /// <summary>
    /// Only collect characters which satisfy this condition.
    /// </summary>
    protected virtual bool IsTokenChar(int chr)
    {
        return true;
    }

    public override void End()
    {
        base.End();
        if (Asserts.Enabled && !(bufferStart <= bufferEnd))
            throw new InvalidOperationException("bufferStart<=bufferEnd");
        int endOffset = offset;
        for (int i = bufferStart; i < bufferEnd; ++i)
        {
            endOffset += Character.CharCount(buffer[i]);
        }

        endOffset = CorrectOffset(endOffset);
        // set final offset
        offsetAtt.SetOffset(endOffset, endOffset);
    }

    public override void Reset()
    {
        base.Reset();
        bufferStart = bufferEnd = buffer.Length;
        lastNonTokenChar = lastCheckedChar = bufferStart - 1;
        offset = 0;
        gramSize = minGram;
        exhausted = false;
        charBuffer.Reset();
    }
}
