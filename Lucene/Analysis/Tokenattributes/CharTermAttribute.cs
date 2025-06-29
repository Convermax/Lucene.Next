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

namespace Lucene.Analysis.Tokenattributes;
public interface CharTermAttribute : Lucene.Util.Attribute, ICharSequence, IAppendable
{
    /// <summary>
    /// Copies the contents of buffer, starting at offset for length characters, into the termBuffer
    /// array.
    /// </summary>
    /// <param name = "buffer">the buffer to copy</param>
    /// <param name = "offset">the index in the buffer of the first character to copy</param>
    /// <param name = "length">the number of characters to copy</param>
    void CopyBuffer(char[] buffer, int offset, int length);
    /// <summary>
    /// Returns the internal termBuffer character array which you can then directly alter. If the array
    /// is too small for your token, use {@link #resizeBuffer(int)} to increase it. After altering the
    /// buffer be sure to call {@link #setLength} to record the number of valid characters that were
    /// placed into the termBuffer.
    /// 
    /// <p><b>NOTE</b>: The returned buffer may be larger than the valid {@link #length()}.
    /// </summary>
    char[] Buffer { get; }

    /// <summary>
    /// Grows the termBuffer to at least size newSize, preserving the existing content.
    /// </summary>
    /// <param name = "newSize">minimum size of the new termBuffer</param>
    /// <returns>newly created termBuffer with {@code length >= newSize}</returns>
    char[] ResizeBuffer(int newSize);
    /// <summary>
    /// Set number of valid characters (length of the term) in the termBuffer array. Use this to
    /// truncate the termBuffer or to synchronize with external manipulation of the termBuffer. Note:
    /// to grow the size of the array, use {@link #resizeBuffer(int)} first.
    /// </summary>
    /// <param name = "length">the truncated length</param>
    CharTermAttribute SetLength(int length);
    /// <summary>
    /// Sets the length of the termBuffer to zero. Use this method before appending contents using the
    /// {@link Appendable} interface.
    /// </summary>
    CharTermAttribute SetEmpty();
    // the following methods are redefined to get rid of IOException declaration:
    //CharTermAttribute Append(ICharSequence csq);
    //CharTermAttribute Append(ICharSequence csq, int start, int end);
    new CharTermAttribute Append(char c);
    /// <summary>
    /// Appends the specified {@code String} to this character sequence.
    /// 
    /// <p>The characters of the {@code String} argument are appended, in order, increasing the length
    /// of this sequence by the length of the argument. If argument is {@code null}, then the four
    /// characters {@code "null"} are appended.
    /// </summary>
    new CharTermAttribute Append(string s);
    /// <summary>
    /// Appends the specified {@code StringBuilder} to this character sequence.
    /// 
    /// <p>The characters of the {@code StringBuilder} argument are appended, in order, increasing the
    /// length of this sequence by the length of the argument. If argument is {@code null}, then the
    /// four characters {@code "null"} are appended.
    /// </summary>
    new CharTermAttribute Append(StringBuilder sb);
    /// <summary>
    /// Appends the contents of the other {@code CharTermAttribute} to this character sequence.
    /// 
    /// <p>The characters of the {@code CharTermAttribute} argument are appended, in order, increasing
    /// the length of this sequence by the length of the argument. If argument is {@code null}, then
    /// the four characters {@code "null"} are appended.
    /// </summary>
    CharTermAttribute Append(CharTermAttribute termAtt);
}