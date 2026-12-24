namespace Lucene.Support;

/// <summary>
/// Java's Character.toLowerCase and toUpperCase, which know no culture. char.ToLower follows the machine's, and the invariant
/// culture leaves the two Turkish letters as they are.
/// </summary>
public static class CharUtils
{
    public static char ToLower(char c)
    {
        return c == '\u0130' ? 'i' : char.ToLowerInvariant(c);
    }

    public static int ToLower(int codePoint)
    {
        return Character.ToLower(codePoint);
    }

    public static char ToUpper(char c)
    {
        return c == '\u0131' ? 'I' : char.ToUpperInvariant(c);
    }

    public static int ToUpper(int codePoint)
    {
        return Character.ToUpper(codePoint);
    }
}
