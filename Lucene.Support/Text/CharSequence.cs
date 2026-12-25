using System.Buffers;
using System.Text;

namespace Lucene.Support
{
    /// <summary>Java's CharSequence. A string is none in .NET: CharBuffer.Wrap makes one of it without copying</summary>
    public interface ICharSequence
    {
        char this[int index] { get; }
        int Length { get; }
        ICharSequence Subsequence(int startIndex, int length);
        string ToString();
    }

    /// <summary>Java's Appendable</summary>
    public interface IAppendable
    {
        IAppendable Append(char value);
        IAppendable Append(string value);
        IAppendable Append(string value, int startIndex, int count);
        IAppendable Append(StringBuilder value);
        IAppendable Append(StringBuilder value, int startIndex, int count);
        IAppendable Append(char[] value);
        IAppendable Append(char[] value, int startIndex, int count);
        IAppendable Append(ICharSequence value);
        IAppendable Append(ICharSequence value, int startIndex, int count);
    }

    /// <summary>Java's ParseException: a mistake in a text that is read, with its place</summary>
    public class ParseException(string? message, int errorOffset, Exception? cause = null) : Exception(message, cause)
    {
        public int ErrorOffset => errorOffset;
    }

    public static class TextUtils
    {
        public static ICharSequence AsCharSequence(this string text) => CharBuffer.Wrap(text);
        public static byte[] GetBytes(this string text, Encoding encoding) => encoding.GetBytes(text);
        /// <summary>The text of UTF-8 bytes if all of them are plain ASCII, as nearly always, otherwise null. In one pass, where
        /// Encoding.GetString takes one to count and one to convert: a quarter of the time of loading a stored document</summary>
        public static string? PlainText(ReadOnlySpan<byte> utf8)
        {
            if (utf8.IsEmpty) return "";
            bool plain = false;
            string text = string.Create(utf8.Length, new Plain { Bytes = utf8, All = ref plain }, static (chars, from) => from.All = Ascii.ToUtf16(from.Bytes, chars, out _) == OperationStatus.Done);
            return plain ? text : null;
        }

        private ref struct Plain
        {
            public ReadOnlySpan<byte> Bytes;
            public ref bool All;
        }

        public static bool ContentEquals(this string text, StringBuilder other) => other.Equals(text.AsSpan());

        public static int IndexOf(this string text, int codePoint) =>
            codePoint < Character.MinSupplementaryCodePoint ? text.IndexOf((char)codePoint) : text.IndexOf(char.ConvertFromUtf32(codePoint), StringComparison.Ordinal);

        public static bool RegionMatches(this string text, int start, string other, int otherStart, int length, StringComparison comparison) =>
            start >= 0 && otherStart >= 0 && start <= text.Length - length && otherStart <= other.Length - length && (length <= 0 || text.AsSpan(start, length).Equals(other.AsSpan(otherStart, length), comparison));

        public static bool RegionMatches(this string text, int start, ICharSequence other, int otherStart, int length, StringComparison comparison) =>
            RegionMatches(text, start, other.ToString(), otherStart, length, comparison);

        public static StringBuilder AppendCodePoint(this StringBuilder text, int codePoint)
        {
            Span<char> chars = stackalloc char[2];
            if (codePoint < Character.MinSupplementaryCodePoint)
                return text.Append((char)codePoint);
            chars[0] = (char)(0xD800 + ((codePoint - Character.MinSupplementaryCodePoint) >> 10));
            chars[1] = (char)(0xDC00 | (codePoint & 0x3FF));
            return text.Append(chars);
        }

        /// <summary>Removes up to count characters; Remove throws when there are fewer</summary>
        public static StringBuilder Delete(this StringBuilder text, int startIndex, int count) => text.Remove(startIndex, Math.Min(count, text.Length - startIndex));

        /// <summary>Turns the text round, but no surrogate pair</summary>
        public static StringBuilder Reverse(this StringBuilder text)
        {
            char[] chars = text.ToString().ToCharArray();
            Array.Reverse(chars);
            for (int i = 1; i < chars.Length; i++)
            {
                if (char.IsSurrogatePair(chars[i], chars[i - 1]))
                {
                    (chars[i - 1], chars[i]) = (chars[i], chars[i - 1]);
                    i++;
                }
            }

            return text.Clear().Append(chars);
        }
    }
}

namespace Lucene.Support
{
    /// <summary>The characters of an array or of a string as a sequence, without a copy. Of Java's CharBuffer only that</summary>
    public sealed class CharBuffer : ICharSequence
    {
        private readonly ReadOnlyMemory<char> chars;
        private CharBuffer(ReadOnlyMemory<char> chars) => this.chars = chars;

        public static CharBuffer Wrap(char[] array) => new(array);
        public static CharBuffer Wrap(char[] array, int start, int length) => new(array.AsMemory(start, length));
        public static CharBuffer Wrap(string text) => new(text.AsMemory());
        public static CharBuffer Wrap(StringBuilder text) => Wrap(text.ToString());
        public static CharBuffer Wrap(ICharSequence text) => text as CharBuffer ?? Wrap(text.ToString());

        public ReadOnlySpan<char> Span => chars.Span;
        public char this[int index] => chars.Span[index];
        public int Length => chars.Length;
        public ICharSequence Subsequence(int startIndex, int length) => new CharBuffer(chars.Slice(startIndex, length));
        public override bool Equals(object? obj) => obj is CharBuffer other && chars.Span.SequenceEqual(other.chars.Span);
        public override int GetHashCode() => string.GetHashCode(chars.Span, StringComparison.Ordinal);
        public override string ToString() => chars.ToString();
    }
}
