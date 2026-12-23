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
public sealed class RollingCharBuffer
{
    private System.IO.TextReader reader;
    private char[] buffer = new char[512];
    // Next array index to write to in buffer:
    private int nextWrite;
    // Next absolute position to read from reader:
    private int nextPos;
    // How many valid chars (wrapped) are in the buffer:
    private int count;
    // True if we hit EOF
    private bool end;
    /// <summary>
    /// Clear array and switch to new reader.
    /// </summary>
    public void Reset(System.IO.TextReader reader)
    {
        this.reader = reader;
        nextPos = 0;
        nextWrite = 0;
        count = 0;
        end = false;
    }

    /* Absolute position read.  NOTE: pos must not jump
     * ahead by more than 1!  Ie, it's OK to read arbitrarily
     * far back (just not prior to the last {@link
     * #freeBefore}), but NOT ok to read arbitrarily far
     * ahead.  Returns -1 if you hit EOF. */
    public int Get(int pos)
    {
        // System.out.println("    get pos=" + pos + " nextPos=" + nextPos + " count=" + count);
        if (pos == nextPos)
        {
            if (end)
            {
                return -1;
            }

            if (count == buffer.Length)
            {
                // Grow
                char[] newBuffer = new char[ArrayUtil.Oversize(1 + count, sizeof(char))];
                // System.out.println(Thread.currentThread().getName() + ": cb grow " + newBuffer.length);
                Array.Copy(buffer, nextWrite, newBuffer, 0, buffer.Length - nextWrite);
                Array.Copy(buffer, 0, newBuffer, buffer.Length - nextWrite, nextWrite);
                nextWrite = buffer.Length;
                buffer = newBuffer;
            }

            if (nextWrite == buffer.Length)
            {
                nextWrite = 0;
            }

            int toRead = buffer.Length - Math.Max(count, nextWrite);
            int readCount = reader.Read(buffer, nextWrite, toRead);
            if (readCount <= 0)
            {
                end = true;
                return -1;
            }

            int ch = buffer[nextWrite];
            nextWrite += readCount;
            count += readCount;
            nextPos += readCount;
            return ch;
        }
        else
        {
            // Cannot read from future (except by 1):
            if (Asserts.Enabled && !(pos < nextPos))
                throw new InvalidOperationException("pos<nextPos");
            // Cannot read from already freed past:
            if (Asserts.Enabled && !(nextPos - pos <= count))
                throw new InvalidOperationException("nextPos=" + nextPos + " pos=" + pos + " count=" + count);
            return buffer[GetIndex(pos)];
        }
    }

    // For assert:
    private bool InBounds(int pos)
    {
        return pos >= 0 && pos < nextPos && pos >= nextPos - count;
    }

    private int GetIndex(int pos)
    {
        int index = nextWrite - (nextPos - pos);
        if (index < 0)
        {
            // Wrap:
            index += buffer.Length;
            if (Asserts.Enabled && !(index >= 0))
                throw new InvalidOperationException("index>=0");
        }

        return index;
    }

    public char[] Get(int posStart, int length)
    {
        if (Asserts.Enabled && !(length > 0))
            throw new InvalidOperationException("length>0");
        if (Asserts.Enabled && !(InBounds(posStart)))
            throw new InvalidOperationException("posStart=" + posStart + " length=" + length);
        int startIndex = GetIndex(posStart);
        int endIndex = GetIndex(posStart + length);
        char[] result = new char[length];
        if (endIndex >= startIndex && length < buffer.Length)
        {
            Array.Copy(buffer, startIndex, result, 0, endIndex - startIndex);
        }
        else
        {
            // Wrapped:
            int part1 = buffer.Length - startIndex;
            Array.Copy(buffer, startIndex, result, 0, part1);
            Array.Copy(buffer, 0, result, buffer.Length - startIndex, length - part1);
        }

        return result;
    }

    /// <summary>
    /// Call this to notify us that no chars before this absolute position are needed anymore.
    /// </summary>
    public void FreeBefore(int pos)
    {
        if (Asserts.Enabled && !(pos >= 0))
            throw new InvalidOperationException("pos>=0");
        if (Asserts.Enabled && !(pos <= nextPos))
            throw new InvalidOperationException("pos<=nextPos");
        int newCount = nextPos - pos;
        if (Asserts.Enabled && !(newCount <= count))
            throw new InvalidOperationException("newCount=" + newCount + " count=" + count);
        if (Asserts.Enabled && !(newCount <= buffer.Length))
            throw new InvalidOperationException("newCount=" + newCount + " buf.length=" + buffer.Length);
        count = newCount;
    }

    public int this[int pos]
    {
        get
        {
            return Get(pos);
        }
    }
}