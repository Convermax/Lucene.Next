using System.Globalization;

namespace J2N;

/// <summary>
/// Java's Character.toLowerCase and toUpperCase, which know no culture. char.ToLower and J2N's Character.ToLower follow the
/// machine's, and the invariant culture leaves the two Turkish letters as they are.
/// </summary>
public static class CharUtils
{
    public static char ToLower(char c)
    {
        return c == '\u0130' ? 'i' : char.ToLowerInvariant(c);
    }

    public static int ToLower(int codePoint)
    {
        return codePoint == '\u0130' ? 'i' : Character.ToLower(codePoint, CultureInfo.InvariantCulture);
    }

    public static char ToUpper(char c)
    {
        return c == '\u0131' ? 'I' : char.ToUpperInvariant(c);
    }

    public static int ToUpper(int codePoint)
    {
        return codePoint == '\u0131' ? 'I' : Character.ToUpper(codePoint, CultureInfo.InvariantCulture);
    }
}
