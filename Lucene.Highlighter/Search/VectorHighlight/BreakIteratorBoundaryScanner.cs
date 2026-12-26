using System.Text;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A <see cref="IBoundaryScanner"/> implementation that uses <see cref="BreakIterator"/> to find boundaries in
/// the text.
/// </summary>
/// <seealso cref="BreakIterator"/>
public class BreakIteratorBoundaryScanner : IBoundaryScanner
{
    internal readonly BreakIterator bi;

    public BreakIteratorBoundaryScanner(BreakIterator bi)
    {
        this.bi = bi;
    }

    public virtual int FindStartOffset(StringBuilder buffer, int start)
    {
        // avoid illegal start offset
        if (start > buffer.Length || start < 1)
            return start;
        bi.SetText(buffer.ToString(0, start));
        bi.Last();
        return bi.Previous();
    }

    public virtual int FindEndOffset(StringBuilder buffer, int start)
    {
        // avoid illegal start offset
        if (start > buffer.Length || start < 0)
            return start;
        bi.SetText(buffer.ToString(start, buffer.Length - start));
        return bi.Next() + start;
    }
}
