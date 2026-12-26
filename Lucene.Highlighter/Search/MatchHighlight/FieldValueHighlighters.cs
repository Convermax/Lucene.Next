namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A factory of <see cref="Lucene.Search.MatchHighlight.MatchHighlighter.FieldValueHighlighter"/> classes that
/// cover typical use cases (verbatim values, highlights, abbreviations).
/// </summary>
/// <seealso cref="MatchHighlighter.AppendFieldHighlighter"/>
public sealed class FieldValueHighlighters
{
    private FieldValueHighlighters()
    {
    }

    private abstract class AbstractFieldValueHighlighter : MatchHighlighter.IFieldValueHighlighter
    {
        private readonly Func<string, bool, bool> testPredicate;

        protected AbstractFieldValueHighlighter(Func<string, bool, bool> testPredicate)
        {
            this.testPredicate = testPredicate;
        }

        public bool IsApplicable(string field, bool hasMatches)
        {
            return testPredicate(field, hasMatches);
        }

        public abstract IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets);

        public virtual ICollection<string> AlwaysFetchedFields()
        {
            return Collections.EmptyList<string>();
        }
    }

    /// <summary>
    /// Displays up to <c>maxLeadingCharacters</c> of the field's value, regardless of whether it
    /// contained highlights or not.
    /// </summary>
    public static MatchHighlighter.IFieldValueHighlighter MaxLeadingCharacters(int maxLeadingCharacters, string ellipsis, HashSet<string> fields)
    {
        PassageSelector passageSelector = DefaultPassageSelector();
        PassageFormatter passageFormatter = new PassageFormatter(ellipsis, "", "");
        return new AnonymousAbstractFieldValueHighlighter(passageSelector, maxLeadingCharacters, passageFormatter, fields);
    }

    private sealed class AnonymousAbstractFieldValueHighlighter(PassageSelector passageSelector, int maxLeadingCharacters, PassageFormatter passageFormatter, HashSet<string> fields) : AbstractFieldValueHighlighter((field, _) => fields.Contains(field))
    {
        public override IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets)
        {
            IList<Passage> bestPassages = passageSelector.PickBest(contiguousValue, Collections.EmptyList<OffsetRange>(), maxLeadingCharacters, 1, valueRanges);

            return passageFormatter.Format(contiguousValue, bestPassages, valueRanges);
        }

        public override ICollection<string> AlwaysFetchedFields()
        {
            return fields;
        }
    }

    /// <summary>
    /// Default preconfigured <see cref="PassageSelector"/>.
    /// </summary>
    public static PassageSelector DefaultPassageSelector()
    {
        return new PassageSelector(PassageSelector.DefaultScorer, new BreakIteratorShrinkingAdjuster());
    }

    /// <summary>
    /// Highlights fields matching predicate <c>matchFields</c> only if they contained query matches.
    /// </summary>
    public static MatchHighlighter.IFieldValueHighlighter Highlighted(int maxPassageWindow, int maxPassages, PassageFormatter passageFormatter, Predicate<string> matchFields)
    {
        PassageSelector passageSelector = DefaultPassageSelector();
        return new AnonymousAbstractFieldValueHighlighter1(passageSelector, maxPassageWindow, maxPassages, passageFormatter, matchFields);
    }

    private sealed class AnonymousAbstractFieldValueHighlighter1(PassageSelector passageSelector, int maxPassageWindow, int maxPassages, PassageFormatter passageFormatter, Predicate<string> matchFields) : AbstractFieldValueHighlighter((field, hasMatches) => matchFields(field) && hasMatches)
    {
        public override IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets)
        {
            if (Asserts.Enabled && !(matchOffsets != null))
                throw new InvalidOperationException("matchOffsets!=null");

            IList<Passage> bestPassages = passageSelector.PickBest(contiguousValue, matchOffsets.Cast<OffsetRange>().ToList(), maxPassageWindow, maxPassages, valueRanges);

            return passageFormatter.Format(contiguousValue, bestPassages, valueRanges);
        }
    }

    /// <summary>
    /// Always returns raw field values, no highlighting or value truncation is applied.
    /// </summary>
    public static MatchHighlighter.IFieldValueHighlighter VerbatimValue(string field, params string[] moreFields)
    {
        HashSet<string> matchFields = new HashSet<string>(Arrays.AsList(moreFields));
        matchFields.Add(field);
        return new AnonymousAbstractFieldValueHighlighter2(matchFields);
    }

    private sealed class AnonymousAbstractFieldValueHighlighter2(HashSet<string> matchFields) : AbstractFieldValueHighlighter((fld, _) => matchFields.Contains(fld))
    {
        public override ICollection<string> AlwaysFetchedFields()
        {
            return matchFields;
        }

        public override IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets)
        {
            return values;
        }
    }

    /// <summary>
    /// Matches all fields and omits their value in the output (so that no highlight or value is
    /// emitted).
    /// </summary>
    public static MatchHighlighter.IFieldValueHighlighter SkipRemaining()
    {
        return new AnonymousAbstractFieldValueHighlighter3();
    }

    private sealed class AnonymousAbstractFieldValueHighlighter3() : AbstractFieldValueHighlighter((_, _) => true)
    {
        public override IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets)
        {
            return null;
        }
    }
}
