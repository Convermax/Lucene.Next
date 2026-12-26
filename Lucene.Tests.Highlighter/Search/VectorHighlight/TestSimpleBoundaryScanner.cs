using System.Text;
using Lucene.Tests.Util;

namespace Lucene.Search.VectorHighlight;

public class TestSimpleBoundaryScanner : LuceneTestCase
{
    internal static readonly string text = "Apache Lucene(TM) is a high-performance, full-featured\ntext search engine library written entirely in Java.";

    public virtual void TestFindStartOffset()
    {
        StringBuilder sb = new StringBuilder(text);
        IBoundaryScanner scanner = new SimpleBoundaryScanner();

        // test out of range
        int start = sb.Length + 1;
        AssertEquals(start, scanner.FindStartOffset(sb, start));
        start = 0;
        AssertEquals(start, scanner.FindStartOffset(sb, start));

        start = text.IndexOf("formance", StringComparison.Ordinal);
        int expected = text.IndexOf("high-performance", StringComparison.Ordinal);
        AssertEquals(expected, scanner.FindStartOffset(sb, start));

        start = text.IndexOf("che", StringComparison.Ordinal);
        expected = text.IndexOf("Apache", StringComparison.Ordinal);
        AssertEquals(expected, scanner.FindStartOffset(sb, start));
    }

    public virtual void TestFindEndOffset()
    {
        StringBuilder sb = new StringBuilder(text);
        IBoundaryScanner scanner = new SimpleBoundaryScanner();

        // test out of range
        int start = sb.Length + 1;
        AssertEquals(start, scanner.FindEndOffset(sb, start));
        start = -1;
        AssertEquals(start, scanner.FindEndOffset(sb, start));

        start = text.IndexOf("full-", StringComparison.Ordinal);
        int expected = text.IndexOf("\ntext", StringComparison.Ordinal);
        AssertEquals(expected, scanner.FindEndOffset(sb, start));
    }
}
