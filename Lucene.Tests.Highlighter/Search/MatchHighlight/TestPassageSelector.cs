using Lucene.Tests.Util;
using Matchers = Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search.MatchHighlight;

public class TestPassageSelector : LuceneTestCase
{
    [Fact]
    public virtual void CheckEmptyExtra()
    {
        CheckPassages("foo >>bar<< baz abc", "foo bar baz abc", 300, 100, new OffsetRange(4, 7), new OffsetRange(4, 7));

        CheckPassages(">foo >bar< >baz<< abc", "foo bar baz abc", 300, 100, new OffsetRange(0, 11), new OffsetRange(4, 7), new OffsetRange(8, 11));

        CheckPassages(">>foo< bar >baz<< abc", "foo bar baz abc", 300, 100, new OffsetRange(0, 11), new OffsetRange(0, 3), new OffsetRange(8, 11));
    }

    [Fact]
    public virtual void CheckOddOverlaps()
    {
        CheckPassages("foo >bar >baz<<> abc< xyz", "foo bar baz abc xyz", 300, 100, new OffsetRange(4, 11), new OffsetRange(8, 15));
    }

    [Fact]
    public virtual void OneMarker()
    {
        CheckPassages(">0<123456789a", "0123456789a", 300, 1, new OffsetRange(0, 1));
        CheckPassages("0123456789>a<", "0123456789a", 300, 1, new OffsetRange(10, 11));
        CheckPassages(">0123456789a<", "0123456789a", 300, 1, new OffsetRange(0, 11));
    }

    [Fact]
    public virtual void NoHighlights()
    {
        CheckPassages("0123456789a", "0123456789a", 300, 1);
        CheckPassages("01234...", "0123456789a", 5, 1);
        CheckPassages("0123|45678", "0123456789a", 15, 2, new OffsetRange[0], new OffsetRange[] { new OffsetRange(0, 4), new OffsetRange(4, 9) });
    }

    [Fact]
    public virtual void OneMarkerTruncated()
    {
        CheckPassages(">0<12...", "0123456789a", 4, 1, new OffsetRange(0, 1));
        CheckPassages("...789>a<", "0123456789a", 4, 1, new OffsetRange(10, 11));
        CheckPassages("...>3456<...", "0123456789a", 4, 1, new OffsetRange(3, 7));
        CheckPassages("...3>45<6...", "0123456789a", 4, 1, new OffsetRange(4, 6));
    }

    [Fact]
    public virtual void HighlightLargerThanWindow()
    {
        string value = "0123456789a";
        CheckPassages(">0123<...", value, 4, 1, new OffsetRange(0, value.Length));
        CheckPassages("...>123456<...", value, 6, 1, new OffsetRange(1, value.Length));
    }

    [Fact]
    public virtual void OverlappingResultsDontPushOutLowerScoringResults()
    {
        string value = "a fair amount of space and then two matches here and then two big long spaces for matches";
        CheckPassages("...and then >two< >matches<...|...and then >two< big lon...", value, 20, 2, Ranges(new OffsetRange(32, 35), new OffsetRange(36, 43), new OffsetRange(58, 61)));
    }

    [Fact]
    public virtual void HighlightLargerThanWindowWithSubranges()
    {
        string value = "0123456789a";
        CheckPassages("0>12<|>456789<...", value, 6, 2, new OffsetRange[] { new OffsetRange(1, value.Length) }, new OffsetRange[] { new OffsetRange(0, 3), new OffsetRange(4, value.Length) });
        CheckPassages(">01<...|>45<...", value, 2, 2, new OffsetRange[] { new OffsetRange(0, value.Length) }, new OffsetRange[] { new OffsetRange(0, 3), new OffsetRange(4, value.Length) });
    }

    [Fact]
    public virtual void TwoMarkers()
    {
        CheckPassages("0>12<3>45<6789a", "0123456789a", 300, 1, new OffsetRange(1, 3), new OffsetRange(4, 6));
        CheckPassages("0>123<>45<6789a", "0123456789a", 300, 1, new OffsetRange(1, 4), new OffsetRange(4, 6));
    }

    [Fact]
    public virtual void NoMarkers()
    {
        CheckPassages("0123456789a", "0123456789a", 300, 1);
        CheckPassages("0123...", "0123456789a", 4, 1);
    }

    [Fact]
    public virtual void MarkersOutsideValue()
    {
        CheckPassages("0123456789a", "0123456789a", 300, 1, new OffsetRange(100, 200));
    }

    [Fact]
    public virtual void LargeWindow()
    {
        CheckPassages("01234>567<89a", "0123456789a", int.MaxValue, 1, new OffsetRange(5, 8));
    }

    [Fact]
    public virtual void TwoPassages()
    {
        CheckPassages("0>12<3...|...6>78<9...", "0123456789a", 4, 2, new OffsetRange(1, 3), new OffsetRange(7, 9));
    }

    [Fact]
    public virtual void EmptyRanges()
    {
        // Empty ranges cover the highlight, so it is omitted.
        // Instead, the first non-empty range is taken as the default.
        CheckPassages("6789...", "0123456789a", 4, 2, Ranges(new OffsetRange(0, 1)), Ranges(new OffsetRange(0, 0), new OffsetRange(2, 2), new OffsetRange(6, 11)));
    }

    [Fact]
    public virtual void DefaultPassages()
    {
        // No highlights, multiple value ranges.
        CheckPassages("01|23|4567", "0123456789", 100, 100, Ranges(), Ranges(new OffsetRange(0, 2), new OffsetRange(2, 4), new OffsetRange(4, 8)));

        // No highlights, multiple value ranges, maxPassages = 1
        CheckPassages("01", "0123456789", 100, 1, Ranges(), Ranges(new OffsetRange(0, 2), new OffsetRange(2, 4), new OffsetRange(4, 8)));

        // No highlights, multiple value ranges, maxWindows size too short.
        CheckPassages("0123...|5678...", "0123456789", 4, 2, Ranges(), Ranges(new OffsetRange(0, 5), new OffsetRange(5, 10)));
    }

    [Fact]
    public virtual void WhitespaceBoundaries()
    {
        PassageSelector selector = new PassageSelector(PassageSelector.DefaultScorer, new BreakIteratorShrinkingAdjuster());
        CheckPassages("...>  value  <...", "x          value          y", 9, 1, selector, new OffsetRange(9, 18));
    }

    [Fact]
    public virtual void PassageScoring()
    {
        // More highlights per passage -> better passage
        CheckPassages(">01<>23<...", "0123456789a", 4, 1, new OffsetRange(0, 2), new OffsetRange(2, 4), new OffsetRange(8, 10));

        CheckPassages("...>01<23>45<67>89<...", "__________0123456789a__________", 10, 1, new OffsetRange(10, 12), new OffsetRange(14, 16), new OffsetRange(18, 20));

        // ...if tied, the one with longer highlight length overall.
        CheckPassages("...6>789<...", "0123456789a", 4, 1, new OffsetRange(0, 2), new OffsetRange(7, 10));

        // ...if tied, the first one in order.
        CheckPassages(">01<23...", "0123456789a", 4, 1, new OffsetRange(0, 2), new OffsetRange(8, 10));
    }

    [Fact]
    public virtual void RangeWindows()
    {
        // Add constraint windows to split the three highlights.
        CheckPassages("..._______>01<2", "__________0123456789a__________", 10, 3, Ranges(new OffsetRange(10, 12), new OffsetRange(14, 16), new OffsetRange(18, 20)), Ranges(new OffsetRange(0, 13)));

        CheckPassages(">89<a_______...", "__________0123456789a__________", 10, 3, Ranges(new OffsetRange(10, 12), new OffsetRange(14, 16), new OffsetRange(18, 20)), Ranges(new OffsetRange(18, int.MaxValue)));

        CheckPassages("...________>01<|23>45<67|>89<a_______...", "__________0123456789a__________", 10, 3, Ranges(new OffsetRange(10, 12), new OffsetRange(14, 16), new OffsetRange(18, 20)), Ranges(new OffsetRange(0, 12), new OffsetRange(12, 18), new OffsetRange(18, int.MaxValue)));
    }

    public virtual void TestHighlightAcrossAllowedValueRange()
    {
        CheckPassages("012>34<|>56<789", "0123456789", 100, 10, Ranges(new OffsetRange(3, 7)), Ranges(new OffsetRange(0, 5), new OffsetRange(5, 10)));
    }

    [Fact]
    public virtual void RandomizedSanityCheck()
    {
        PassageSelector selector = new PassageSelector();
        PassageFormatter formatter = new PassageFormatter("...", ">", "<");
        List<OffsetRange> highlights = new List<OffsetRange>();
        List<OffsetRange> permittedRanges = new List<OffsetRange>();

        for (int i = 0; i < 100; i++)
        {
            string value = RandomBoolean() ? RandomStrings.RandomAsciiLettersOfLengthBetween(Random(), 0, 100) : RandomStrings.RandomRealisticUnicodeOfCodepointLengthBetween(Random(), 0, 1000);

            int maxLength = value.Length;

            permittedRanges.Clear();
            highlights.Clear();
            for (int j = RandomIntBetween(0, 10); --j >= 0;)
            {
                int from = RandomIntBetween(0, value.Length);
                int to = Math.Min(from + RandomIntBetween(1, 10), maxLength);
                if (from < to)
                {
                    highlights.Add(new OffsetRange(from, to));
                }
            }

            int charWindow = RandomIntBetween(1, 100);
            int maxPassages = RandomIntBetween(1, 10);

            if (RandomIntBetween(0, 5) == 0)
            {
                int increment = value.Length / 10;
                for (int c = RandomIntBetween(0, 20), start = 0; --c >= 0;)
                {
                    int step = RandomIntBetween(0, increment);
                    int to = Math.Min(start + step, maxLength);
                    if (start < to)
                    {
                        permittedRanges.Add(new OffsetRange(start, to));
                    }

                    start += step + RandomIntBetween(0, 3);
                }
            }
            else
            {
                permittedRanges.Add(new OffsetRange(0, value.Length));
            }

            // Just make sure there are no exceptions.
            IList<Passage> passages = selector.PickBest(value, highlights, charWindow, maxPassages, permittedRanges);

            // Make sure no empty ranges are returned.
            passages.ForEach(p =>
            {
                AssertNotEquals(p.From, p.To);
                p.Markers.ForEach(_ =>
                {
                    AssertNotEquals(p.From, p.To);
                });
            });

            IList<string> format = formatter.Format(value, passages, permittedRanges);

            // Check that the formatted value doesn't have an 'empty range' marker.
            // If the original value contained such a sequence of characters, omit the check
            // (can happen on random inputs, see https://github.com/apache/lucene/issues/12562)
            if (!value.Contains("><"))
            {
                MatcherAssert.AssertThat(format, Matchers.Not(Matchers.HasItem("><")));
            }
        }
    }

    private void CheckPassages(string expected, string value, int charWindow, int maxPassages, params OffsetRange[] highlights)
    {
        CheckPassages(expected, value, charWindow, maxPassages, new PassageSelector(), highlights);
    }

    private void CheckPassages(string expected, string value, int charWindow, int maxPassages, PassageSelector selector, params OffsetRange[] highlights)
    {
        CheckPassages(expected, value, charWindow, maxPassages, highlights, Ranges(new OffsetRange(0, value.Length)), selector);
    }

    private void CheckPassages(string expected, string value, int charWindow, int maxPassages, OffsetRange[] highlights, OffsetRange[] ranges)
    {
        CheckPassages(expected, value, charWindow, maxPassages, highlights, ranges, new PassageSelector());
    }

    private void CheckPassages(string expected, string value, int charWindow, int maxPassages, OffsetRange[] highlights, OffsetRange[] ranges, PassageSelector selector)
    {
        string result = GetPassages(value, charWindow, maxPassages, highlights, ranges, selector);
        if (!Objects.Equals(result, expected))
        {
            JavaSystem.Out.Println("Value:  " + value);
            JavaSystem.Out.Println("Result: " + result);
            JavaSystem.Out.Println("Expect: " + expected);
        }

        MatcherAssert.AssertThat(result, Matchers.EqualTo(expected));
    }

    protected virtual string GetPassages(string value, int charWindow, int maxPassages, OffsetRange[] highlights, OffsetRange[] ranges, PassageSelector selector)
    {
        PassageFormatter passageFormatter = new PassageFormatter("...", ">", "<");
        IList<OffsetRange> rangeList = Arrays.AsList(ranges);
        IList<OffsetRange> hlist = Arrays.AsList(highlights);
        IList<Passage> passages = selector.PickBest(value, hlist, charWindow, maxPassages, rangeList);
        return string.Join("|", passageFormatter.Format(value, passages, rangeList));
    }

    protected virtual OffsetRange[] Ranges(params OffsetRange[] offsets)
    {
        return offsets;
    }
}
