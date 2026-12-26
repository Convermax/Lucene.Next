using System.Globalization;
using System.Text;

namespace Lucene.QueryParsers.Flexible.Core.Util;

/// <summary>
/// CharSequence with escaped chars information.
/// </summary>
public sealed class UnescapedCharSequence
{
    private readonly char[] chars;
    private readonly bool[] wasEscaped;

    public UnescapedCharSequence(char[] chars, bool[] wasEscaped, int offset, int length)
    {
        this.chars = new char[length];
        this.wasEscaped = new bool[length];
        Array.Copy(chars, offset, this.chars, 0, length);
        Array.Copy(wasEscaped, offset, this.wasEscaped, 0, length);
    }

    public UnescapedCharSequence(string text)
    {
        this.chars = new char[text.Length];
        this.wasEscaped = new bool[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            this.chars[i] = text[i];
            this.wasEscaped[i] = false;
        }
    }

    public char this[int index] => this.chars[index];

    public int Length => this.chars.Length;

    public UnescapedCharSequence Subsequence(int startIndex, int length)
    {
        return new UnescapedCharSequence(this.chars, this.wasEscaped, startIndex, length);
    }

    public override string ToString()
    {
        return new string(this.chars);
    }

    public string ToStringEscaped()
    {
        StringBuilder result = new StringBuilder(this.Length);
        for (int i = 0; i < this.Length; i++)
        {
            if (this.chars[i] == '\\' || this.wasEscaped[i])
            {
                result.Append('\\');
            }

            result.Append(this.chars[i]);
        }

        return result.ToString();
    }

    public string ToStringEscaped(char[] enabledChars)
    {
        StringBuilder result = new StringBuilder(this.Length);
        for (int i = 0; i < this.Length; i++)
        {
            if (this.chars[i] == '\\')
            {
                result.Append('\\');
            }
            else
            {
                foreach (char character in enabledChars)
                {
                    if (this.chars[i] == character && this.wasEscaped[i])
                    {
                        result.Append('\\');
                        break;
                    }
                }
            }

            result.Append(this.chars[i]);
        }

        return result.ToString();
    }

    public bool WasEscaped(int index)
    {
        return this.wasEscaped[index];
    }

    public static UnescapedCharSequence ToLowerCase(UnescapedCharSequence text, CultureInfo locale)
    {
        char[] lowered = text.ToString().ToLower(locale).ToCharArray();
        return new UnescapedCharSequence(lowered, text.wasEscaped, 0, lowered.Length);
    }

    public static UnescapedCharSequence ToLowerCase(string text, CultureInfo locale)
    {
        return new UnescapedCharSequence(text.ToLower(locale));
    }
}
