using Lucene.Tests.Util;
using static Lucene.Search.UHighlight.TestWholeBreakIterator;

namespace Lucene.Search.UHighlight;

public class TestCustomSeparatorBreakIterator : LuceneTestCase
{
    private static readonly char[] Separators = new char[] { ' ', '\u0000', (char)8233 };

    public virtual void TestBreakOnCustomSeparator()
    {
        char separator = RandomSeparator();
        BreakIterator bi = new CustomSeparatorBreakIterator(separator);
        string source = "this" + separator + "is" + separator + "the" + separator + "first" + separator + "sentence";
        bi.SetText(source);
        AssertEquals(0, bi.Current);
        AssertEquals(0, bi.First());
        AssertEquals("this" + separator, source.SubstringFromTo(bi.Current, bi.Next()));
        AssertEquals("is" + separator, source.SubstringFromTo(bi.Current, bi.Next()));
        AssertEquals("the" + separator, source.SubstringFromTo(bi.Current, bi.Next()));
        AssertEquals("first" + separator, source.SubstringFromTo(bi.Current, bi.Next()));
        AssertEquals("sentence", source.SubstringFromTo(bi.Current, bi.Next()));
        AssertEquals(BreakIterator.Done, bi.Next());

        AssertEquals(source.Length, bi.Last());
        int current = bi.Current;
        AssertEquals("sentence", source.SubstringFromTo(bi.Previous(), current));
        current = bi.Current;
        AssertEquals("first" + separator, source.SubstringFromTo(bi.Previous(), current));
        current = bi.Current;
        AssertEquals("the" + separator, source.SubstringFromTo(bi.Previous(), current));
        current = bi.Current;
        AssertEquals("is" + separator, source.SubstringFromTo(bi.Previous(), current));
        current = bi.Current;
        AssertEquals("this" + separator, source.SubstringFromTo(bi.Previous(), current));
        AssertEquals(BreakIterator.Done, bi.Previous());
        AssertEquals(0, bi.Current);

        AssertEquals("this" + separator + "is" + separator + "the" + separator, source.SubstringFromTo(0, bi.Following(9)));

        AssertEquals("this" + separator + "is" + separator, source.SubstringFromTo(0, bi.Preceding(9)));

        AssertEquals(0, bi.First());
        AssertEquals("this" + separator + "is" + separator + "the" + separator, source.SubstringFromTo(0, bi.Next(3)));
    }

    public virtual void TestSingleSentences()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new CustomSeparatorBreakIterator(RandomSeparator());
        AssertSameBreaks("a", expected, actual);
        AssertSameBreaks("ab", expected, actual);
        AssertSameBreaks("abc", expected, actual);
        AssertSameBreaks("", expected, actual);
    }

    public virtual void TestSliceEnd()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new CustomSeparatorBreakIterator(RandomSeparator());
        AssertSameBreaks("a000", 0, 1, expected, actual);
        AssertSameBreaks("ab000", 0, 1, expected, actual);
        AssertSameBreaks("abc000", 0, 1, expected, actual);
        AssertSameBreaks("000", 0, 0, expected, actual);
    }

    public virtual void TestSliceStart()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new CustomSeparatorBreakIterator(RandomSeparator());
        AssertSameBreaks("000a", 3, 1, expected, actual);
        AssertSameBreaks("000ab", 3, 2, expected, actual);
        AssertSameBreaks("000abc", 3, 3, expected, actual);
        AssertSameBreaks("000", 3, 0, expected, actual);
    }

    public virtual void TestSliceMiddle()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new CustomSeparatorBreakIterator(RandomSeparator());
        AssertSameBreaks("000a000", 3, 1, expected, actual);
        AssertSameBreaks("000ab000", 3, 2, expected, actual);
        AssertSameBreaks("000abc000", 3, 3, expected, actual);
        AssertSameBreaks("000000", 3, 0, expected, actual);
    }

    /// <summary>
    /// the current position must be ignored, initial position is always first()
    /// </summary>
    public virtual void TestFirstPosition()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new CustomSeparatorBreakIterator(RandomSeparator());
        AssertSameBreaks("000ab000", 3, 2, 4, expected, actual);
    }

    private static char RandomSeparator()
    {
        return RandomPicks.RandomFrom(Random(), Separators);
    }
}
