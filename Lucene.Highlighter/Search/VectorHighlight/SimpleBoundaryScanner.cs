using System.Text;
using Lucene.Internal.Hppc;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// Simple boundary scanner implementation that divides fragments based on a set of separator
/// characters.
/// </summary>
public class SimpleBoundaryScanner : IBoundaryScanner
{
    public static readonly int DefaultMaxScan = 20;
    public static readonly char[] DefaultBoundaryChars = new char[] { '.', ',', '!', '?', ' ', '\t', '\n' };

    protected int maxScan;
    protected CharHashSet boundaryChars;

    public SimpleBoundaryScanner() : this(DefaultMaxScan, DefaultBoundaryChars)
    {
    }

    public SimpleBoundaryScanner(int maxScan) : this(maxScan, DefaultBoundaryChars)
    {
    }

    public SimpleBoundaryScanner(char[] boundaryChars) : this(DefaultMaxScan, boundaryChars)
    {
    }

    public SimpleBoundaryScanner(int maxScan, char[] boundaryChars)
    {
        this.maxScan = maxScan;
        this.boundaryChars = CharHashSet.From(boundaryChars);
    }

    public SimpleBoundaryScanner(int maxScan, HashSet<char> boundaryChars) : this(maxScan, ToCharArray(boundaryChars))
    {
    }

    private static char[] ToCharArray(HashSet<char> characters)
    {
        IEnumerator<char> iterator = characters.GetEnumerator();
        char[] chars = new char[characters.Count];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = iterator.Next();
        }

        return chars;
    }

    public virtual int FindStartOffset(StringBuilder buffer, int start)
    {
        // avoid illegal start offset
        if (start > buffer.Length || start < 1)
            return start;
        int offset, count = maxScan;
        for (offset = start; offset > 0 && count > 0; count--)
        {
            // found?
            if (boundaryChars.Contains(buffer.CharAt(offset - 1)))
                return offset;
            offset--;
        }
        // if we scanned up to the start of the text, return it, it's a "boundary"
        if (offset == 0)
        {
            return 0;
        }
        // not found
        return start;
    }

    public virtual int FindEndOffset(StringBuilder buffer, int start)
    {
        // avoid illegal start offset
        if (start > buffer.Length || start < 0)
            return start;
        int offset, count = maxScan;
        // for( offset = start; offset <= buffer.length() && count > 0; count-- ){
        for (offset = start; offset < buffer.Length && count > 0; count--)
        {
            // found?
            if (boundaryChars.Contains(buffer.CharAt(offset)))
                return offset;
            offset++;
        }
        // not found
        return start;
    }
}
