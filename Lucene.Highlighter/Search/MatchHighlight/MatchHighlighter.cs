using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// <para>
/// An example highlighter that combines several lower-level utility classes in this package into a
/// fully featured, ready-to-use component.
/// </para>
/// <para>
/// Note: if you need to customize or tweak the details of highlighting, it is better to assemble
/// your own highlighter using those low-level building blocks, rather than extend or modify this
/// one.
/// </para>
/// </summary>
public class MatchHighlighter
{
    private readonly IndexSearcher searcher;
    private readonly IOffsetsRetrievalStrategySupplier offsetsRetrievalStrategies;
    private readonly Analyzer analyzer;

    private readonly HashSet<string> fieldsAlwaysReturned = new HashSet<string>();
    private readonly IList<IFieldValueHighlighter> fieldHighlighters = new List<IFieldValueHighlighter>();

    /// <summary>
    /// Actual per-field highlighter. Field highlighters are probed whether they are applicable to a
    /// particular combination of (field, hasMatches) pair. If a highlighter declares it is applicable,
    /// its <see cref="Format"/> method is invoked and the result is returned as the field's value.
    /// </summary>
    /// <seealso cref="FieldValueHighlighters"/>
    public interface IFieldValueHighlighter
    {
        /// <summary>
        /// Check if this highlighter can be applied to a given field.
        /// </summary>
        /// <param name="field">Field name</param>
        /// <param name="hasMatches"><c>true</c> if the field has a non-empty set of match regions.</param>
        bool IsApplicable(string field, bool hasMatches);

        /// <summary>
        /// Format field values into a list of final "highlights".
        /// </summary>
        IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<QueryOffsetRange> matchOffsets);

        /// <returns>Returns a set of fields that must be loaded from each document, regardless of whether
        ///     they had matches or not. This is useful to load and return certain fields that should
        ///     always be included (identifiers, document titles, etc.).</returns>
        ICollection<string> AlwaysFetchedFields()
        {
            return Collections.EmptyList<string>();
        }

        /// <summary>
        /// Returns a new field value highlighter that is a combination of this one and another one.
        /// </summary>
        IFieldValueHighlighter Or(IFieldValueHighlighter other)
        {
            IFieldValueHighlighter first = this;
            IFieldValueHighlighter second = other;

            HashSet<string> fieldUnion = new HashSet<string>();
            fieldUnion.AddAll(first.AlwaysFetchedFields());
            fieldUnion.AddAll(second.AlwaysFetchedFields());

            return new AnonymousFieldValueHighlighter(first, second, fieldUnion);
        }

        private sealed class AnonymousFieldValueHighlighter(IFieldValueHighlighter first, IFieldValueHighlighter second, HashSet<string> fieldUnion) : IFieldValueHighlighter
        {
            public bool IsApplicable(string field, bool hasMatches)
            {
                return first.IsApplicable(field, hasMatches) || second.IsApplicable(field, hasMatches);
            }

            public IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<QueryOffsetRange> matchOffsets)
            {
                IFieldValueHighlighter @delegate = first.IsApplicable(field, matchOffsets != null && !matchOffsets.IsEmpty()) ? first : second;
                return @delegate.Format(field, values, contiguousValue, valueRanges, matchOffsets);
            }

            public ICollection<string> AlwaysFetchedFields()
            {
                return fieldUnion;
            }
        }
    }

    /// <summary>
    /// Append a new highlighter to field highlighters chain. The order of field highlighters is
    /// important (first-matching wins).
    /// </summary>
    public virtual MatchHighlighter AppendFieldHighlighter(IFieldValueHighlighter highlighter)
    {
        fieldHighlighters.Add(highlighter);
        fieldsAlwaysReturned.AddAll(highlighter.AlwaysFetchedFields());
        return this;
    }

    /// <summary>
    /// Always fetch the given set of fields for all input documents.
    /// </summary>
    public virtual void AlwaysFetchFields(params string[] fields)
    {
        foreach (string fld in fields)
        {
            fieldsAlwaysReturned.Add(Objects.RequireNonNull(fld));
        }
    }

    /// <summary>
    /// Single document's highlights.
    /// </summary>
    public class DocHighlights
    {
        public readonly int DocId;
        public readonly Dictionary<string, IList<string>> Fields = new LinkedHashMap<string, IList<string>>();

        public DocHighlights(int docId)
        {
            this.DocId = docId;
        }
    }

    /// <summary>
    /// An <see cref="OffsetRange"/> of a match, together with the source query that caused it.
    /// </summary>
    public class QueryOffsetRange : OffsetRange
    {
        public readonly Query Query;

        public QueryOffsetRange(Query query, int from, int to) : base(from, to)
        {
            this.Query = query;
        }

        public override QueryOffsetRange Slice(int from, int to)
        {
            return new QueryOffsetRange(Query, from, to);
        }
    }

    private class DocHit
    {
        internal readonly int docId;
        internal readonly LinkedHashMap<string, IList<QueryOffsetRange>> matchRanges = new LinkedHashMap<string, IList<QueryOffsetRange>>();
        internal readonly LinkedHashMap<string, IList<string>> fieldValues = new LinkedHashMap<string, IList<string>>();

        internal DocHit(int docId, MatchRegionRetriever.IFieldValueProvider fieldValueProvider)
        {
            this.docId = docId;
            foreach (var fieldName in fieldValueProvider)
            {
                fieldValues.Put(fieldName, fieldValueProvider.GetValues(fieldName));
            }
        }

        internal virtual void AddMatches(Query query, IDictionary<string, IList<OffsetRange>> hits)
        {
            foreach (KeyValuePair<string, IList<OffsetRange>> entry in hits)
            {
                IList<QueryOffsetRange> target = matchRanges.ComputeIfAbsent(entry.Key, _ => new List<QueryOffsetRange>());
                entry.Value.ForEach(o => target.Add(new QueryOffsetRange(query, o.From, o.To)));
            }
        }
    }

    public MatchHighlighter(IndexSearcher searcher, Analyzer analyzer) : this(searcher, analyzer, MatchRegionRetriever.ComputeOffsetRetrievalStrategies(searcher.IndexReader, analyzer))
    {
    }

    public MatchHighlighter(IndexSearcher searcher, Analyzer analyzer, IOffsetsRetrievalStrategySupplier offsetsRetrievalStrategies)
    {
        this.searcher = searcher;
        this.offsetsRetrievalStrategies = offsetsRetrievalStrategies;
        this.analyzer = analyzer;
    }

    public virtual IEnumerable<DocHighlights> Highlight(TopDocs topDocs, params Query[] queries)
    {
        // We want to preserve topDocs document ordering and MatchRegionRetriever is optimized
        // for streaming, so we'll just populate the map in proper order.
        LinkedHashMap<int, DocHit> docHits = new LinkedHashMap<int, DocHit>();
        foreach (ScoreDoc scoreDoc in topDocs.ScoreDocs)
        {
            docHits.Put(scoreDoc.Doc, null);
        }

        Predicate<string> fieldsToLoadUnconditionally = fieldsAlwaysReturned.Contains;
        Predicate<string> fieldsToLoadIfWithHits = fieldName =>
        {
            // We're interested in any fields for which existing highlighters are applicable (with or
            // without hits).
            return fieldHighlighters.Stream().AnyMatch(highlighter => highlighter.IsApplicable(fieldName, true) || highlighter.IsApplicable(fieldName, false));
        };

        // Collect match ranges for each query and associate each range to the origin query.
        foreach (Query q in queries)
        {
            MatchRegionRetriever highlighter = new MatchRegionRetriever(searcher, searcher.Rewrite(q), offsetsRetrievalStrategies, fieldsToLoadUnconditionally, fieldsToLoadIfWithHits);

            highlighter.HighlightDocuments(topDocs, (int docId, LeafReader _, int _, MatchRegionRetriever.IFieldValueProvider fieldValueProvider, IDictionary<string, IList<OffsetRange>> hits) =>
            {
                DocHit docHit = docHits.GetValueOrDefault(docId);
                if (docHit == null)
                {
                    docHit = new DocHit(docId, fieldValueProvider);
                    docHits.Put(docId, docHit);
                }

                docHit.AddMatches(q, hits);
            });
        }

        return docHits.Values().Stream().Filter(x => x != null) /* This should always the case? */ .Map(this.ComputeDocFieldValues).ToList();
    }

    private DocHighlights ComputeDocFieldValues(DocHit docHit)
    {
        DocHighlights docHighlights = new DocHighlights(docHit.docId);

        foreach (var e in docHit.fieldValues.GetEntrySet())
        {
            string field = e.Key;
            IList<string> values = e.Value;
            string contiguousValue = ContiguousFieldValue(field, values);
            IList<OffsetRange> valueRanges = ComputeValueRanges(field, values);
            IList<QueryOffsetRange> offsets = docHit.matchRanges.GetValueOrDefault(field);

            IList<string> formattedValues = FieldValueHighlighter(field, offsets != null).Format(field, values, contiguousValue, valueRanges, offsets);

            if (formattedValues != null)
            {
                docHighlights.Fields.Put(field, formattedValues);
            }
        }

        return docHighlights;
    }

    private IList<OffsetRange> ComputeValueRanges(string field, IList<string> values)
    {
        List<OffsetRange> valueRanges = new List<OffsetRange>();
        int offset = 0;
        foreach (string v in values)
        {
            valueRanges.Add(new OffsetRange(offset, offset + v.Length));
            offset += v.Length;
            offset += analyzer.GetOffsetGap(field);
        }

        return valueRanges;
    }

    private string ContiguousFieldValue(string field, IList<string> values)
    {
        string value;
        if (values.Count == 1)
        {
            value = values[0];
        }
        else
        {
            // TODO: This can be inefficient if offset gap is large but the logic
            // of applying offsets would get much more complicated so leaving for now
            // (would have to recalculate all offsets to omit gaps).
            string fieldGapPadding = " ".Repeat(analyzer.GetOffsetGap(field));
            value = string.Join(fieldGapPadding, values);
        }

        return value;
    }

    private IFieldValueHighlighter FieldValueHighlighter(string field, bool hasMatches)
    {
        foreach (IFieldValueHighlighter highlighter in fieldHighlighters)
        {
            if (highlighter.IsApplicable(field, hasMatches))
            {
                return highlighter;
            }
        }

        throw new Exception("No field highlighter could be matched to field: " + field);
    }
}
