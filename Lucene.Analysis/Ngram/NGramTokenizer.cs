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

namespace Lucene.Analysis.Ngram;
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
    private readonly CharTermAttribute termAtt;
    private readonly PositionIncrementAttribute posIncAtt ;
    private readonly PositionLengthAttribute posLenAtt;
    private readonly OffsetAttribute offsetAtt;
    internal NGramTokenizer(int minGram, int maxGram, bool edgesOnly)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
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
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        Init(minGram, maxGram, edgesOnly);
    }

    /// <summary>
    /// Creates NGramTokenizer with given min and max n-grams.
    /// </summary>
    /// <param name = "factory">{@link org.apache.lucene.util.AttributeFactory} to use</param>
    /// <param name = "minGram">the smallest n-gram to generate</param>
    /// <param name = "maxGram">the largest n-gram to generate</param>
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
                    if (Asserts.Enabled && !(exhausted))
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