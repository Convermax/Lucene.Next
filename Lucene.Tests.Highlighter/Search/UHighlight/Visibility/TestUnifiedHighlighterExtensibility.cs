using Lucene.Analysis;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.UHighlight.Visibility;

/// <summary>
/// Helps us be aware of visibility/extensibility concerns.
/// </summary>
public class TestUnifiedHighlighterExtensibility : LuceneTestCase
{
    /// <summary>
    /// This test is for maintaining the extensibility of the FieldOffsetStrategy for customizations
    /// out of package.
    /// </summary>
    public virtual void TestFieldOffsetStrategyExtensibility()
    {
        UnifiedHighlighter.OffsetSource offsetSource = UnifiedHighlighter.OffsetSource.NoneNeeded;
        FieldOffsetStrategy strategy = new AnonymousFieldOffsetStrategy(offsetSource);
        AssertEquals(offsetSource, strategy.OffsetSource);
    }

    private sealed class AnonymousFieldOffsetStrategy(UnifiedHighlighter.OffsetSource offsetSource) : FieldOffsetStrategy(new UHComponents("field", _ => false, MatchAllDocsQuery.Instance, new BytesRef[0], PhraseHelper.None, new ILabelledCharArrayMatcher[0], false, new HashSet<UnifiedHighlighter.HighlightFlag>()))
    {
        public override UnifiedHighlighter.OffsetSource OffsetSource => offsetSource;

        public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
        {
            return OffsetsEnum.Empty;
        }

        protected override OffsetsEnum CreateOffsetsEnumFromReader(LeafReader leafReader, int doc)
        {
            return base.CreateOffsetsEnumFromReader(leafReader, doc);
        }
    }

    /// <summary>
    /// This test is for maintaining the extensibility of the UnifiedHighlighter for customizations out
    /// of package.
    /// </summary>
    public virtual void TestExtensibility()
    {
        int maxLength = 1000;
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(null, new MockAnalyzer(Random()));
        UnifiedHighlighter uh = new AnonymousUnifiedHighlighter(maxLength, uhBuilder);
        AssertEquals(uh.MaxLength, maxLength);
    }

    private sealed class AnonymousUnifiedHighlighter(int maxLength, UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
    {
        protected internal override Dictionary<string, object[]> HighlightFieldsAsObjects(string[] fieldsIn, Query query, int[] docIdsIn, int[] maxPassagesIn)
        {
            return base.HighlightFieldsAsObjects(fieldsIn, query, docIdsIn, maxPassagesIn);
        }

        protected override OffsetSource GetOffsetSource(string field)
        {
            return base.GetOffsetSource(field);
        }

        protected override BreakIterator GetBreakIterator(string field)
        {
            return base.GetBreakIterator(field);
        }

        protected override PassageScorer GetScorer(string field)
        {
            return base.GetScorer(field);
        }

        protected internal override PassageFormatter GetFormatter(string field)
        {
            return base.GetFormatter(field);
        }

        protected override IComparer<Passage> GetPassageSortComparator(string field)
        {
            return base.GetPassageSortComparator(field);
        }

        public override Analyzer IndexAnalyzer => base.IndexAnalyzer;

        public override IndexSearcher IndexSearcher => base.IndexSearcher;

        protected override int GetMaxNoHighlightPassages(string field)
        {
            return base.GetMaxNoHighlightPassages(field);
        }

        protected override bool? RequiresRewrite(SpanQuery spanQuery)
        {
            return base.RequiresRewrite(spanQuery);
        }

        protected override LimitedStoredFieldVisitor NewLimitedStoredFieldsVisitor(string[] fields)
        {
            return base.NewLimitedStoredFieldsVisitor(fields);
        }

        protected override IList<string[]> LoadFieldValues(string[] fields, DocIdSetIterator docIter, int cacheCharsThreshold)
        {
            return base.LoadFieldValues(fields, docIter, cacheCharsThreshold);
        }

        protected override FieldHighlighter GetFieldHighlighter(string field, Query query, HashSet<Term> allTerms, int maxPassages)
        {
            // THIS IS A COPY of the superclass impl; but use CustomFieldHighlighter
            UHComponents components = GetHighlightComponents(field, query, allTerms);
            OffsetSource offsetSource = GetOptimizedOffsetSource(components);

            // test all is accessible
            _ = components.Field;
            _ = components.FieldMatcher;
            _ = components.Query;
            _ = components.Terms;
            _ = components.PhraseHelper;
            _ = components.Automata;
            _ = components.HasUnrecognizedQueryPart;
            _ = components.HighlightFlags;

            return new CustomFieldHighlighter(field, GetOffsetStrategy(offsetSource, components), new SplittingBreakIterator(GetBreakIterator(field), UnifiedHighlighter.MultivalSepChar), GetScorer(field), maxPassages, GetMaxNoHighlightPassages(field), GetFormatter(field), GetPassageSortComparator(field));
        }

        protected override UHComponents GetHighlightComponents(string field, Query query, HashSet<Term> allTerms)
        {
            Predicate<string> fieldMatcher = GetFieldMatcher(field);
            BytesRef[] terms = FilterExtractedTerms(fieldMatcher, allTerms);
            HashSet<HighlightFlag> highlightFlags = GetFlags(field);
            PhraseHelper phraseHelper = GetPhraseHelper(field, query, highlightFlags);
            ILabelledCharArrayMatcher[] automata = GetAutomata(field, query, highlightFlags);
            bool queryHasUnrecognizedPart = false;
            return new UHComponents(field, fieldMatcher, query, terms, phraseHelper, automata, queryHasUnrecognizedPart, highlightFlags);
        }

        protected override FieldOffsetStrategy GetOffsetStrategy(OffsetSource offsetSource, UHComponents components)
        {
            return base.GetOffsetStrategy(offsetSource, components);
        }

        public override int MaxLength => maxLength;
    }

    public virtual void TestPassageFormatterExtensibility()
    {
        object formattedResponse = new object();
        PassageFormatter formatter = new AnonymousPassageFormatter(formattedResponse);
        AssertEquals(formattedResponse, formatter.Format(new Passage[0], ""));
    }

    private sealed class AnonymousPassageFormatter(object formattedResponse) : PassageFormatter
    {
        public override object Format(Passage[] passages, string content)
        {
            return formattedResponse;
        }
    }

    public virtual void TestFieldHighlighterExtensibility()
    {
        string fieldName = "fieldName";
        FieldHighlighter fieldHighlighter = new AnonymousFieldHighlighter(fieldName);

        AssertEquals(fieldHighlighter.Field, fieldName);
    }

    private sealed class AnonymousFieldHighlighter(string fieldName) : FieldHighlighter(fieldName, null, null, null, 1, 1, null, null)
    {
        protected override Passage[] HighlightOffsetsEnums(OffsetsEnum offsetsEnums)
        {
            return base.HighlightOffsetsEnums(offsetsEnums);
        }
    }

    /// <summary>
    /// Tests maintaining extensibility/visibility of <see cref="Lucene.Search.UHighlight.FieldHighlighter"/> out of package.
    /// </summary>
    protected internal class CustomFieldHighlighter : FieldHighlighter
    {
        internal CustomFieldHighlighter(string field, FieldOffsetStrategy fieldOffsetStrategy, BreakIterator breakIterator, PassageScorer passageScorer, int maxPassages, int maxNoHighlightPassages, PassageFormatter passageFormatter, IComparer<Passage> passageSortComparator) : base(field, fieldOffsetStrategy, breakIterator, passageScorer, maxPassages, maxNoHighlightPassages, passageFormatter, passageSortComparator)
        {
        }

        public override object HighlightFieldForDoc(LeafReader reader, int docId, string content)
        {
            return base.HighlightFieldForDoc(reader, docId, content);
        }

        protected override Passage[] HighlightOffsetsEnums(OffsetsEnum offsetsEnums)
        {
            // TEST OffsetsEnums & Passage visibility

            // this code never runs; just for compilation
            Passage p;
            using (OffsetsEnum oe = new OffsetsEnum.OfPostings(null, null))
            {
                _ = oe.Term;
                oe.NextPosition();
                oe.StartOffset();
                oe.EndOffset();
                oe.Freq();
            }

            p = new Passage();
            p.StartOffset = 0;
            p.EndOffset = 9;
            p.AddMatch(1, 2, new BytesRef(), 1);
            p.Reset();
            p.Score = 1;
            // ... getters are all exposed; custom PassageFormatter impls uses them
            return base.HighlightOffsetsEnums(offsetsEnums);
        }
    }
}
