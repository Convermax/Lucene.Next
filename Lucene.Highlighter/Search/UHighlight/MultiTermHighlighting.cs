using Lucene.Queries.Spans;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Support for highlighting multi-term queries.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class MultiTermHighlighting
{
    private MultiTermHighlighting()
    {
    }

    /// <summary>
    /// Extracts MultiTermQueries that match the provided field predicate. Returns equivalent automata
    /// that will match terms.
    /// </summary>
    internal static ILabelledCharArrayMatcher[] ExtractAutomata(Query query, Predicate<string> fieldMatcher, bool lookInSpan)
    {
        AutomataCollector collector = new AutomataCollector(lookInSpan, fieldMatcher);
        query.Visit(collector);
        return collector.runAutomata.ToArray();
    }

    /// <summary>
    /// Indicates if the leaf query (from <see cref="QueryVisitor.VisitLeaf(Query)"/>) is a type of query
    /// that we can extract automata from.
    /// </summary>
    public static bool CanExtractAutomataFromLeafQuery(Query query)
    {
        return query is AutomatonQuery || query is FuzzyQuery;
    }

    private class AutomataCollector : QueryVisitor
    {
        internal IList<ILabelledCharArrayMatcher> runAutomata = new List<ILabelledCharArrayMatcher>();
        internal readonly bool lookInSpan;
        internal readonly Predicate<string> fieldMatcher;

        internal AutomataCollector(bool lookInSpan, Predicate<string> fieldMatcher)
        {
            this.lookInSpan = lookInSpan;
            this.fieldMatcher = fieldMatcher;
        }

        public override bool AcceptField(string field)
        {
            return fieldMatcher(field);
        }

        public override QueryVisitor GetSubVisitor(Occur occur, Query parent)
        {
            if (lookInSpan == false && parent is SpanQuery)
            {
                return QueryVisitor.EmptyVisitor;
            }

            return base.GetSubVisitor(occur, parent);
        }

        public override void ConsumeTermsMatching(Query query, string field, Func<IByteRunnable> automaton)
        {
            runAutomata.Add(ILabelledCharArrayMatcher.Wrap(query.ToString(), automaton()));
        }
    }
}
