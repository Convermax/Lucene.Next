using System.Text;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// The term text of a Token.
/// </summary>
public interface ICharTermAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Copies the contents of buffer, starting at offset for length characters, into the termBuffer
    /// array.
    /// </summary>
    /// <param name="buffer">the buffer to copy</param>
    /// <param name="offset">the index in the buffer of the first character to copy</param>
    /// <param name="length">the number of characters to copy</param>
    void CopyBuffer(char[] buffer, int offset, int length);
    /// <summary>
    /// <para>
    /// Returns the internal termBuffer character array which you can then directly alter. If the array
    /// is too small for your token, use <c>ResizeBuffer(int)</c> to increase it. After altering the
    /// buffer be sure to call <c>SetLength</c> to record the number of valid characters that were
    /// placed into the termBuffer.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The returned buffer may be larger than the valid <c>Length</c>.
    /// </para>
    /// </summary>
    char[] Buffer { get; }

    /// <summary>
    /// Returns a read-only span over the valid characters of the term buffer.
    /// </summary>
    ReadOnlySpan<char> Span { get; }

    /// <summary>
    /// Returns the number of valid characters in the term buffer.
    /// </summary>
    int Length { get; }

    /// <summary>
    /// Returns the character at the specified index in the term buffer.
    /// </summary>
    char this[int index] { get; }

    /// <summary>
    /// Returns the character at the specified index in the term buffer.
    /// </summary>
    char CharAt(int index);

    /// <summary>
    /// Returns a string containing the characters from <paramref name="start"/> (inclusive) to <paramref name="end"/> (exclusive).
    /// </summary>
    string SubSequence(int start, int end);

    /// <summary>
    /// Grows the termBuffer to at least size newSize, preserving the existing content.
    /// </summary>
    /// <param name="newSize">minimum size of the new termBuffer</param>
    /// <returns>newly created termBuffer with <c>length &gt;= newSize</c></returns>
    char[] ResizeBuffer(int newSize);
    /// <summary>
    /// Set number of valid characters (length of the term) in the termBuffer array. Use this to
    /// truncate the termBuffer or to synchronize with external manipulation of the termBuffer. Note:
    /// to grow the size of the array, use <c>ResizeBuffer(int)</c> first.
    /// </summary>
    /// <param name="length">the truncated length</param>
    ICharTermAttribute SetLength(int length);
    /// <summary>
    /// Sets the length of the termBuffer to zero. Use this method before appending contents.
    /// </summary>
    ICharTermAttribute SetEmpty();
    ICharTermAttribute Append(char c);
    /// <summary>
    /// Appends the specified span of characters to this term buffer.
    /// </summary>
    ICharTermAttribute Append(ReadOnlySpan<char> value);
    /// <summary>
    /// <para>
    /// Appends the specified <c>String</c> to this character sequence.
    /// </para>
    /// <para>
    /// The characters of the <c>String</c> argument are appended, in order, increasing the length
    /// of this sequence by the length of the argument. If argument is <c>null</c>, then the four
    /// characters <c>"null"</c> are appended.
    /// </para>
    /// </summary>
    ICharTermAttribute Append(string s);
    ICharTermAttribute Append(string? value, int start, int end);
    /// <summary>
    /// <para>
    /// Appends the specified <c>StringBuilder</c> to this character sequence.
    /// </para>
    /// <para>
    /// The characters of the <c>StringBuilder</c> argument are appended, in order, increasing the
    /// length of this sequence by the length of the argument. If argument is <c>null</c>, then the
    /// four characters <c>"null"</c> are appended.
    /// </para>
    /// </summary>
    ICharTermAttribute Append(StringBuilder sb);
    ICharTermAttribute Append(StringBuilder? value, int start, int end);
    ICharTermAttribute Append(char[]? value);
    ICharTermAttribute Append(char[]? value, int startIndex, int count);
    /// <summary>
    /// <para>
    /// Appends the contents of the other <c>CharTermAttribute</c> to this character sequence.
    /// </para>
    /// <para>
    /// The characters of the <c>CharTermAttribute</c> argument are appended, in order, increasing
    /// the length of this sequence by the length of the argument. If argument is <c>null</c>, then
    /// the four characters <c>"null"</c> are appended.
    /// </para>
    /// </summary>
    ICharTermAttribute Append(ICharTermAttribute termAtt);
}
