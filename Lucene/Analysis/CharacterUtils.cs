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

namespace Lucene.Analysis;
public sealed class CharacterUtils
{
    // no instantiation
    private CharacterUtils()
    {
    }

    /// <summary>
    /// Creates a new {@link CharacterBuffer} and allocates a <code>char[]</code> of the given
    /// bufferSize.
    /// </summary>
    /// <param name = "bufferSize">the internal char buffer size, must be <code>&gt;= 2</code></param>
    /// <returns>a new {@link CharacterBuffer} instance.</returns>
    public static CharacterBuffer NewCharacterBuffer(int bufferSize)
    {
        if (bufferSize < 2)
        {
            throw new ArgumentException("buffersize must be >= 2");
        }

        return new CharacterBuffer(new char[bufferSize], 0, 0);
    }

    /// <summary>
    /// Converts each unicode codepoint to lowerCase via {@link Character#toLowerCase(int)} starting at
    /// the given offset.
    /// </summary>
    /// <param name = "buffer">the char buffer to lowercase</param>
    /// <param name = "offset">the offset to start at</param>
    /// <param name = "limit">the max char in the buffer to lower case</param>
    public static void ToLowerCase(char[] buffer, int offset, int limit)
    {
        if (Asserts.Enabled && !(buffer.Length >= limit))
            throw new InvalidOperationException("buffer.length>=limit");
        if (Asserts.Enabled && !(0 <= offset && offset <= buffer.Length))
            throw new InvalidOperationException("0<=offset&&offset<=buffer.length");
        for (int i = offset; i < limit; i++)
        {
            char c = buffer[i];
            if (c > 127)
            {
                // non-ASCII: switch to full Unicode path from here onward
                while (i < limit)
                {
                    i += Character.ToChars(CharUtils.ToLower(Character.CodePointAt(buffer, i, limit)), buffer, i);
                }

                return;
            }
            else if (c >= 'A' && c <= 'Z')
            {
                buffer[i] = (char)(c | 32); // set bit 5 to lowercase ASCII
            }
        }
    }

    /// <summary>
    /// Applies Unicode simple case folding to each codepoint starting at the given offset.
    /// </summary>
    /// <param name = "buffer">the char buffer to fold</param>
    /// <param name = "offset">the offset to start at</param>
    /// <param name = "limit">the max char in the buffer to fold</param>
    public static void SimpleCaseFold(char[] buffer, int offset, int limit)
    {
        if (Asserts.Enabled && !(buffer.Length >= limit))
            throw new InvalidOperationException("buffer.Length>=limit");
        if (Asserts.Enabled && !(0 <= offset && offset <= buffer.Length))
            throw new InvalidOperationException("0<=offset&&offset<=buffer.Length");
        for (int i = offset; i < limit; i++)
        {
            char c = buffer[i];
            if (c > 127)
            { // non-ASCII: switch to full Unicode path from here onward
                while (i < limit)
                {
                    i += Character.ToChars(UnicodeUtil.FoldCase(Character.CodePointAt(buffer, i, limit)), buffer, i);
                }

                return;
            }
            else if (c >= 'A' && c <= 'Z')
            {
                buffer[i] = (char)(c | 32); // set bit 5 to lowercase ASCII
            }
        }
    }

    /// <summary>
    /// Converts each unicode codepoint to UpperCase via {@link Character#toUpperCase(int)} starting at
    /// the given offset.
    /// </summary>
    /// <param name = "buffer">the char buffer to UPPERCASE</param>
    /// <param name = "offset">the offset to start at</param>
    /// <param name = "limit">the max char in the buffer to lower case</param>
    public static void ToUpperCase(char[] buffer, int offset, int limit)
    {
        if (Asserts.Enabled && !(buffer.Length >= limit))
            throw new InvalidOperationException("buffer.length>=limit");
        if (Asserts.Enabled && !(0 <= offset && offset <= buffer.Length))
            throw new InvalidOperationException("0<=offset&&offset<=buffer.length");
        for (int i = offset; i < limit;)
        {
            i += Character.ToChars(CharUtils.ToUpper(Character.CodePointAt(buffer, i, limit)), buffer, i);
        }
    }

    /// <summary>
    /// Converts a sequence of Java characters to a sequence of unicode code points.
    /// </summary>
    /// <returns>the number of code points written to the destination buffer</returns>
    public static int ToCodePoints(char[] src, int srcOff, int srcLen, int[] dest, int destOff)
    {
        if (srcLen < 0)
        {
            throw new ArgumentException("srcLen must be >= 0");
        }

        int codePointCount = 0;
        for (int i = 0; i < srcLen;)
        {
            int cp = Character.CodePointAt(src, srcOff + i, srcOff + srcLen);
            int charCount = Character.CharCount(cp);
            dest[destOff + codePointCount++] = cp;
            i += charCount;
        }

        return codePointCount;
    }

    /// <summary>
    /// Converts a sequence of unicode code points to a sequence of Java characters.
    /// </summary>
    /// <returns>the number of chars written to the destination buffer</returns>
    public static int ToChars(int[] src, int srcOff, int srcLen, char[] dest, int destOff)
    {
        if (srcLen < 0)
        {
            throw new ArgumentException("srcLen must be >= 0");
        }

        int written = 0;
        for (int i = 0; i < srcLen; ++i)
        {
            written += Character.ToChars(src[srcOff + i], dest, destOff + written);
        }

        return written;
    }

    /// <summary>
    /// Fills the {@link CharacterBuffer} with characters read from the given reader {@link Reader}.
    /// This method tries to read <code>numChars</code> characters into the {@link CharacterBuffer},
    /// each call to fill will start filling the buffer from offset <code>0</code> up to <code>numChars
    /// </code>. In case code points can span across 2 java characters, this method may only fill
    /// <code>numChars - 1</code> characters in order not to split in the middle of a surrogate pair,
    /// even if there are remaining characters in the {@link Reader}.
    /// 
    /// <p>This method guarantees that the given {@link CharacterBuffer} will never contain a high
    /// surrogate character as the last element in the buffer unless it is the last available character
    /// in the reader. In other words, high and low surrogate pairs will always be preserved across
    /// buffer boarders.
    /// 
    /// <p>A return value of <code>false</code> means that this method call exhausted the reader, but
    /// there may be some bytes which have been read, which can be verified by checking whether <code>
    /// buffer.getLength() &gt; 0</code>.
    /// </summary>
    /// <param name = "buffer">the buffer to fill.</param>
    /// <param name = "reader">the reader to read characters from.</param>
    /// <param name = "numChars">the number of chars to read</param>
    /// <returns><code>false</code> if and only if reader.read returned -1 while trying to fill the
    ///     buffer</returns>
    /// <exception cref = "IOException">if the reader throws an {@link IOException}.</exception>
    public static bool Fill(CharacterBuffer buffer, System.IO.TextReader reader, int numChars)
    {
        if (Asserts.Enabled && !(buffer.buffer.Length >= 2))
            throw new InvalidOperationException("buffer.buffer.length>=2");
        if (numChars < 2 || numChars > buffer.buffer.Length)
        {
            throw new ArgumentException("numChars must be >= 2 and <= the buffer size");
        }

        char[] charBuffer = buffer.buffer;
        buffer.offset = 0;
        int offset;
        // Install the previously saved ending high surrogate:
        if (buffer.lastTrailingHighSurrogate != 0)
        {
            charBuffer[0] = buffer.lastTrailingHighSurrogate;
            buffer.lastTrailingHighSurrogate = (char)0;
            offset = 1;
        }
        else
        {
            offset = 0;
        }

        int read = ReadFully(reader, charBuffer, offset, numChars - offset);
        buffer.length = offset + read;
        bool result = buffer.length == numChars;
        if (buffer.length < numChars)
        {
            // We failed to fill the buffer. Even if the last char is a high
            // surrogate, there is nothing we can do
            return result;
        }

        if (Char.IsHighSurrogate(charBuffer[buffer.length - 1]))
        {
            buffer.lastTrailingHighSurrogate = charBuffer[--buffer.length];
        }

        return result;
    }

    /// <summary>
    /// Convenience method which calls <code>fill(buffer, reader, buffer.buffer.length)</code>.
    /// </summary>
    public static bool Fill(CharacterBuffer buffer, System.IO.TextReader reader)
    {
        return Fill(buffer, reader, buffer.buffer.Length);
    }

    internal static int ReadFully(System.IO.TextReader reader, char[] dest, int offset, int len)
    {
        int read = 0;
        while (read < len)
        {
            int r = reader.Read(dest, offset + read, len - read);
            if (r <= 0)
            {
                break;
            }

            read += r;
        }

        return read;
    }

    /// <summary>
    /// A simple IO buffer to use with {@link CharacterUtils#fill(CharacterBuffer, Reader)}.
    /// </summary>
    public sealed class CharacterBuffer
    {
        internal readonly char[] buffer;
        internal int offset;
        internal int length;
        // NOTE: not private so outer class can access without
        // $access methods:
        internal char lastTrailingHighSurrogate;
        internal CharacterBuffer(char[] buffer, int offset, int length)
        {
            this.buffer = buffer;
            this.offset = offset;
            this.length = length;
        }

        /// <summary>
        /// Returns the internal buffer
        /// </summary>
        /// <returns>the buffer</returns>
        public char[] GetBuffer()
        {
            return buffer;
        }

        /// <summary>
        /// Returns the data offset in the internal buffer.
        /// </summary>
        /// <returns>the offset</returns>
        public int GetOffset()
        {
            return offset;
        }

        /// <summary>
        /// Return the length of the data in the internal buffer starting at {@link #getOffset()}
        /// </summary>
        /// <returns>the length</returns>
        public int GetLength()
        {
            return length;
        }

        /// <summary>
        /// Resets the CharacterBuffer. All internals are reset to its default values.
        /// </summary>
        public void Reset()
        {
            offset = 0;
            length = 0;
            lastTrailingHighSurrogate = (char)0;
        }
    }
}