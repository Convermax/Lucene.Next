using System.Text;
using Lucene.Tests.Util;

namespace Lucene.Search.VectorHighlight;

public class TestBreakIteratorBoundaryScanner : LuceneTestCase
{
    internal static readonly string text = "Apache Lucene(TM) is a high-performance, full-featured text search engine library written entirely in Java." + "\nIt is a technology suitable for nearly any application that requires\n" + "full-text search, especially cross-platform. \nApache Lucene is an open source project available for free download.";

    public virtual void TestOutOfRange()
    {
        StringBuilder sb = new StringBuilder(text);
        BreakIterator bi = BreakIterator.GetWordInstance(Locale.Root);
        IBoundaryScanner scanner = new BreakIteratorBoundaryScanner(bi);

        int start = sb.Length + 1;
        AssertEquals(start, scanner.FindStartOffset(sb, start));
        AssertEquals(start, scanner.FindEndOffset(sb, start));
        start = 0;
        AssertEquals(start, scanner.FindStartOffset(sb, start));
        start = -1;
        AssertEquals(start, scanner.FindEndOffset(sb, start));
    }

    public virtual void TestWordBoundary()
    {
        StringBuilder sb = new StringBuilder(text);
        BreakIterator bi = BreakIterator.GetWordInstance(Locale.Root);
        IBoundaryScanner scanner = new BreakIteratorBoundaryScanner(bi);

        int start = text.IndexOf("formance", StringComparison.Ordinal);
        int expected = text.IndexOf("high-performance", StringComparison.Ordinal);
        TestFindStartOffset(sb, start, expected, scanner);

        expected = text.IndexOf(", full", StringComparison.Ordinal);
        TestFindEndOffset(sb, start, expected, scanner);
    }

    public virtual void TestSentenceBoundary()
    {
        StringBuilder sb = new StringBuilder(text);
        // we test this with default locale, it's randomized by LuceneTestCase
        BreakIterator bi = BreakIterator.GetSentenceInstance(Locale.Default);
        IBoundaryScanner scanner = new BreakIteratorBoundaryScanner(bi);

        int start = text.IndexOf("any application", StringComparison.Ordinal);
        int expected = text.IndexOf("It is a", StringComparison.Ordinal);
        TestFindStartOffset(sb, start, expected, scanner);

        expected = text.IndexOf("Apache Lucene is an open source", StringComparison.Ordinal);
        TestFindEndOffset(sb, start, expected, scanner);
    }

    public virtual void TestLineBoundary()
    {
        StringBuilder sb = new StringBuilder(text);
        // we test this with default locale, it's randomized by LuceneTestCase
        BreakIterator bi = BreakIterator.GetLineInstance(Locale.Default);
        IBoundaryScanner scanner = new BreakIteratorBoundaryScanner(bi);

        int start = text.IndexOf("any application", StringComparison.Ordinal);
        int expected = text.IndexOf("nearly", StringComparison.Ordinal);
        TestFindStartOffset(sb, start, expected, scanner);

        expected = text.IndexOf("application that requires", StringComparison.Ordinal);
        TestFindEndOffset(sb, start, expected, scanner);
    }

    private void TestFindStartOffset(StringBuilder text, int start, int expected, IBoundaryScanner scanner)
    {
        AssertEquals(expected, scanner.FindStartOffset(text, start));
    }

    private void TestFindEndOffset(StringBuilder text, int start, int expected, IBoundaryScanner scanner)
    {
        AssertEquals(expected, scanner.FindEndOffset(text, start));
    }
}
