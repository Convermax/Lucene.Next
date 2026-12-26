using System.Text;
using Lucene.Tests.Util;

namespace Lucene.Search.UHighlight;

public class TestSplittingBreakIterator : LuceneTestCase
{
    private static readonly BreakIterator LineBi = BreakIterator.GetLineInstance(Locale.Root);
    private static readonly BreakIterator SplitBi = new SplittingBreakIterator(LineBi, '|');

    public virtual void TestLineBreakIterator()
    {
        TestWithoutSplits(LineBi);
    }

    private void TestWithoutSplits(BreakIterator bi)
    {
        // these tests have no '|'
        TestBreakIterator(bi, " a", "^^^");
        TestBreakIterator(bi, "aa", "^ ^");
        TestBreakIterator(bi, "aa a", "^  ^^");
    }

    public virtual void TestWithoutSplits()
    {
        TestWithoutSplits(SplitBi);
    }

    public virtual void TestOnlySingleSplitChar()
    {
        TestBreakIterator(SplitBi, "|", "^^");
    }

    public virtual void TestSplitThenValue()
    {
        TestBreakIterator(SplitBi, "|a", "^^^");
    }

    public virtual void TestValueThenSplit()
    {
        TestBreakIterator(SplitBi, "a|", "^^^");
    }

    public virtual void TestValueThenSplitThenValue()
    {
        TestBreakIterator(SplitBi, "aa|aa", "^ ^^ ^");
    }

    public virtual void TestValueThenDoubleSplitThenValue()
    {
        TestBreakIterator(SplitBi, "aa||aa", "^ ^^^ ^");
    }

    public virtual void TestValueThenSplitThenDoubleValueThenSplitThenValue()
    {
        TestBreakIterator(SplitBi, "a|bb cc|d", "^^^  ^ ^^^");
    }

    private void TestBreakIterator(BreakIterator bi, string text, string boundaries)
    {
        bi.SetText(text);

        // Test first & last
        TestFirstAndLast(bi, text, boundaries);

        // Test if expected boundaries are consistent with reading them from next() in a loop:
        AssertEquals(boundaries, ReadBoundariesToString(bi, text));

        // Test following() and preceding():
        // get each index, randomized in case their is a sequencing bug:
        IList<int> indexes = RandomIntsBetweenInclusive(text.Length + 1);
        TestFollowing(bi, text, boundaries, indexes);
        TestPreceding(bi, text, boundaries, indexes);

        // Test previous():
        TestPrevious(bi, text, boundaries);
    }

    private void TestFirstAndLast(BreakIterator bi, string text, string boundaries)
    {
        string message = "Text: " + text;
        int current = bi.Current;
        AssertEquals(message, boundaries.IndexOf('^'), current);
        AssertEquals(message, current, bi.First());
        AssertEquals(message, current, bi.Current);
        current = bi.Last();
        AssertEquals(boundaries.LastIndexOf('^'), current);
        AssertEquals(message, current, bi.Current);
    }

    private void TestFollowing(BreakIterator bi, string text, string boundaries, IList<int> indexes)
    {
        string message = "Text: " + text;
        foreach (int index in indexes)
        {
            int got = bi.Following(index);
            if (index == boundaries.Length)
            {
                AssertEquals(message, BreakIterator.Done, got);
                AssertEquals(boundaries.LastIndexOf('^'), bi.Current);
                continue;
            }

            AssertEquals(message + " index:" + index, boundaries.IndexOf('^', index + 1), got);
        }
    }

    private void TestPreceding(BreakIterator bi, string text, string boundaries, IList<int> indexes)
    {
        string message = "Text: " + text;
        foreach (int index in indexes)
        {
            int got = bi.Preceding(index);
            if (index == 0)
            {
                AssertEquals(message, BreakIterator.Done, got);
                AssertEquals(boundaries.IndexOf('^'), bi.Current);
                continue;
            }
            //            if (index == text.Length() && got == BreakIterator.DONE) {
            //                continue;//hack to accept faulty default impl of BreakIterator.preceding()
            //            }
            AssertEquals(message + " index:" + index, boundaries.LastIndexOf('^', index - 1), got);
        }
    }

    private IList<int> RandomIntsBetweenInclusive(int end)
    {
        IList<int> indexes = new List<int>(end);
        for (int i = 0; i < end; i++)
        {
            indexes.Add(i);
        }

        Collections.Shuffle(indexes, Random());
        return indexes;
    }

    private void TestPrevious(BreakIterator bi, string text, string boundaries)
    {
        string message = "Text: " + text;

        bi.SetText(text);
        int idx = bi.Last(); // position at the end
        while (true)
        {
            idx = idx > 0 ? boundaries.LastIndexOf('^', idx - 1) : -1;
            if (idx == -1)
            {
                AssertEquals(message, BreakIterator.Done, bi.Previous());
                break;
            }

            AssertEquals(message, idx, bi.Previous());
        }

        AssertEquals(message, boundaries.IndexOf('^'), bi.Current); // finishes at first
    }

    /// <summary>
    /// Returns a string comprised of spaces and '^' only at the boundaries.
    /// </summary>
    private string ReadBoundariesToString(BreakIterator bi, string text)
    {
        // init markers to spaces
        StringBuilder markers = new StringBuilder();
        markers.SetLength(text.Length + 1);
        for (int k = 0; k < markers.Length; k++)
        {
            markers.SetCharAt(k, ' ');
        }

        bi.SetText(text);
        for (int boundary = bi.Current; boundary != BreakIterator.Done; boundary = bi.Next())
        {
            markers.SetCharAt(boundary, '^');
        }

        return markers.ToString();
    }
}
