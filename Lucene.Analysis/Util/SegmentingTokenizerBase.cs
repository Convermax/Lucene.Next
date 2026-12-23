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

namespace Lucene.Analysis.Util;
public abstract class SegmentingTokenizerBase : Tokenizer
{
    public static readonly int BUFFERMAX = 1024;
    protected readonly char[] buffer;
    /// <summary>
    /// true length of text in the buffer
    /// </summary>
    private int length = 0;
    /// <summary>
    /// length in buffer that can be evaluated safely, up to a safe end point
    /// </summary>
    private int usableLength = 0;
    /// <summary>
    /// accumulated offset of previous buffers for this reader, for offsetAtt
    /// </summary>
    protected int offset = 0;
    private readonly BreakIterator iterator;
    private readonly CharArrayIterator wrapper = CharArrayIterator.NewSentenceInstance();
    private readonly OffsetAttribute offsetAtt;
    /// <summary>
    /// Construct a new SegmenterBase, using the provided BreakIterator for sentence segmentation.
    /// 
    /// <p>Note that you should never share BreakIterators across different TokenStreams, instead a
    /// newly created or cloned one should always be provided to this constructor.
    /// </summary>
    public SegmentingTokenizerBase(BreakIterator iterator) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, iterator, BUFFERMAX)
    {
    }

    /// <summary>
    /// Construct a new SegmenterBase, using the provided BreakIterator and buffer size.
    /// </summary>
    /// <param name="iterator">BreakIterator for sentence segmentation</param>
    /// <param name="bufferSize">internal buffer size in characters</param>
    public SegmentingTokenizerBase(BreakIterator iterator, int bufferSize) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, iterator, bufferSize)
    {
    }

    /// <summary>
    /// Construct a new SegmenterBase, also supplying the AttributeFactory
    /// </summary>
    public SegmentingTokenizerBase(AttributeFactory factory, BreakIterator iterator) : this(factory, iterator, BUFFERMAX)
    {
    }

    /// <summary>
    /// Construct a new SegmenterBase, supplying the AttributeFactory, BreakIterator, and buffer size.
    /// </summary>
    /// <param name="factory">AttributeFactory to use</param>
    /// <param name="iterator">BreakIterator for sentence segmentation</param>
    /// <param name="bufferSize">internal buffer size in characters</param>
    public SegmentingTokenizerBase(AttributeFactory factory, BreakIterator iterator, int bufferSize) : base(factory)
    {
        if (bufferSize <= 0)
        {
            throw new ArgumentException("bufferSize must be > 0");
        }
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        this.buffer = new char[bufferSize];
        this.iterator = iterator;
    }

    public override bool IncrementToken()
    {
        if (length == 0 || !IncrementWord())
        {
            while (!IncrementSentence())
            {
                Refill();
                if (length <= 0)
                    return false;
            }
        }

        return true;
    }

    public override void Reset()
    {
        base.Reset();
        wrapper.SetText(buffer, 0, 0);
        iterator.SetText(wrapper);
        length = usableLength = offset = 0;
    }

    public override void End()
    {
        base.End();
        int finalOffset = CorrectOffset(length < 0 ? offset : offset + length);
        offsetAtt.SetOffset(finalOffset, finalOffset);
    }

    /// <summary>
    /// Returns the last unambiguous break position in the text.
    /// </summary>
    private int FindSafeEnd()
    {
        for (int i = length - 1; i >= 0; i--)
            if (IsSafeEnd(buffer[i]))
                return i + 1;
        return -1;
    }

    /// <summary>
    /// For sentence tokenization, these are the unambiguous break positions.
    /// </summary>
    protected virtual bool IsSafeEnd(char ch)
    {
        switch (ch)
        {
            case (char)0x000D:
            case (char)0x000A:
            case (char)0x0085:
            case (char)0x2028:
            case (char)0x2029:
                return true;
            default:
                return false;
                break;
        }
    }

    /// <summary>
    /// Refill the buffer, accumulating the offset and setting usableLength to the last unambiguous
    /// break position
    /// </summary>
    private void Refill()
    {
        offset += usableLength;
        int leftover = length - usableLength;
        Array.Copy(buffer, usableLength, buffer, 0, leftover);
        int requested = buffer.Length - leftover;
        int returned = Read(input, buffer, leftover, requested);
        length = returned < 0 ? leftover : returned + leftover;
        if (returned < requested)
            /* reader has been emptied, process the rest */
            usableLength = length;
        else
        {
            /* still more data to be read, find a safe-stopping place */
            usableLength = FindSafeEnd();
            if (usableLength < 0)
                usableLength = length; /*
                                * more than IOBUFFER of text without breaks,
                                * gonna possibly truncate tokens
                                */
        }

        wrapper.SetText(buffer, 0, Math.Max(0, usableLength));
        iterator.SetText(wrapper);
    }

    // TODO: refactor to a shared readFully somewhere
    // (NGramTokenizer does this too):
    /// <summary>
    /// commons-io's readFully, but without bugs if offset != 0
    /// </summary>
    private static int Read(System.IO.TextReader input, char[] buffer, int offset, int length)
    {
        if (Asserts.Enabled && !(length >= 0))
            throw new InvalidOperationException("length must not be negative: " + length);
        int remaining = length;
        while (remaining > 0)
        {
            int location = length - remaining;
            int count = input.Read(buffer, offset + location, remaining);
            if (count <= 0)
            {
                // EOF
                break;
            }

            remaining -= count;
        }

        return length - remaining;
    }

    /// <summary>
    /// return true if there is a token from the buffer, or null if it is exhausted.
    /// </summary>
    private bool IncrementSentence()
    {
        if (length == 0)
            return false;
        while (true)
        {
            int start = iterator.Current();
            // BreakIterator exhausted
            if (start == BreakIterator.DONE)
                return false;
            // find the next set of boundaries
            int end = iterator.Next();
            // BreakIterator exhausted
            if (end == BreakIterator.DONE)
                return false;
            SetNextSentence(start, end);
            if (IncrementWord())
            {
                return true;
            }
        }
    }

    /// <summary>
    /// Provides the next input sentence for analysis
    /// </summary>
    protected abstract void SetNextSentence(int sentenceStart, int sentenceEnd);
    /// <summary>
    /// Returns true if another word is available
    /// </summary>
    protected abstract bool IncrementWord();
}