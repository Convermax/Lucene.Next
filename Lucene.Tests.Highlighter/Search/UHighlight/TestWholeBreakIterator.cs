using Lucene.Tests.Util;

namespace Lucene.Search.UHighlight;

public class TestWholeBreakIterator : LuceneTestCase
{
    /// <summary>
    /// For single sentences, we know WholeBreakIterator should break the same as a sentence iterator
    /// </summary>
    public virtual void TestSingleSentences()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new WholeBreakIterator();
        AssertSameBreaks("a", expected, actual);
        AssertSameBreaks("ab", expected, actual);
        AssertSameBreaks("abc", expected, actual);
        AssertSameBreaks("", expected, actual);
    }

    public virtual void TestSliceEnd()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new WholeBreakIterator();
        AssertSameBreaks("a000", 0, 1, expected, actual);
        AssertSameBreaks("ab000", 0, 1, expected, actual);
        AssertSameBreaks("abc000", 0, 1, expected, actual);
        AssertSameBreaks("000", 0, 0, expected, actual);
    }

    public virtual void TestSliceStart()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new WholeBreakIterator();
        AssertSameBreaks("000a", 3, 1, expected, actual);
        AssertSameBreaks("000ab", 3, 2, expected, actual);
        AssertSameBreaks("000abc", 3, 3, expected, actual);
        AssertSameBreaks("000", 3, 0, expected, actual);
    }

    public virtual void TestSliceMiddle()
    {
        BreakIterator expected = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator actual = new WholeBreakIterator();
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
        BreakIterator actual = new WholeBreakIterator();
        AssertSameBreaks("000ab000", 3, 2, 4, expected, actual);
    }

    public static void AssertSameBreaks(string text, BreakIterator expected, BreakIterator actual)
    {
        AssertSameBreaks(new StringCharacterIterator(text), new StringCharacterIterator(text), expected, actual);
    }

    public static void AssertSameBreaks(string text, int offset, int length, BreakIterator expected, BreakIterator actual)
    {
        AssertSameBreaks(text, offset, length, offset, expected, actual);
    }

    public static void AssertSameBreaks(string text, int offset, int length, int current, BreakIterator expected, BreakIterator actual)
    {
        AssertSameBreaks(new StringCharacterIterator(text, offset, offset + length, current), new StringCharacterIterator(text, offset, offset + length, current), expected, actual);
    }

    /// <summary>
    /// Asserts that two breakiterators break the text the same way
    /// </summary>
    public static void AssertSameBreaks(CharacterIterator one, CharacterIterator two, BreakIterator expected, BreakIterator actual)
    {
        expected.SetText(one);
        actual.SetText(two);

        AssertEquals(expected.Current, actual.Current);

        // next()
        int v = expected.Current;
        while (v != BreakIterator.Done)
        {
            AssertEquals(v = expected.Next(), actual.Next());
            AssertEquals(expected.Current, actual.Current);
        }

        // first()
        AssertEquals(expected.First(), actual.First());
        AssertEquals(expected.Current, actual.Current);
        // last()
        AssertEquals(expected.Last(), actual.Last());
        AssertEquals(expected.Current, actual.Current);

        // previous()
        v = expected.Current;
        while (v != BreakIterator.Done)
        {
            AssertEquals(v = expected.Previous(), actual.Previous());
            AssertEquals(expected.Current, actual.Current);
        }

        // following()
        for (int i = one.BeginIndex; i <= one.EndIndex; i++)
        {
            expected.First();
            actual.First();
            AssertEquals(expected.Following(i), actual.Following(i));
            AssertEquals(expected.Current, actual.Current);
        }

        // preceding()
        for (int i = one.BeginIndex; i <= one.EndIndex; i++)
        {
            expected.Last();
            actual.Last();
            AssertEquals(expected.Preceding(i), actual.Preceding(i));
            AssertEquals(expected.Current, actual.Current);
        }
    }
}
