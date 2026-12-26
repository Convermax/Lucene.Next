using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Expert: Responsible for executing the query against an appropriate suggester and collecting the
/// results via a collector.
/// </para>
/// <para>
/// <see cref="Score(ILeafCollector, IBits, int, int)"/> is called for each leaf reader.
/// </para>
/// <para>
/// <see cref="Accept(int, IBits)"/> and <see cref="Score(float, float)"/> is called for every matched
/// completion (i.e. document)
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class CompletionScorer : BulkScorer
{
    private readonly NRTSuggester suggester;
    private readonly IBits filterDocs;

    // values accessed by suggester
    /// <summary>
    /// weight that created this scorer
    /// </summary>
    protected internal readonly CompletionWeight weight;

    internal readonly LeafReader reader;
    internal readonly bool filtered;
    internal readonly Automaton automaton;

    /// <summary>
    /// Creates a scorer for a field-specific <c>suggester</c> scoped by <c>acceptDocs</c>
    /// </summary>
    protected internal CompletionScorer(CompletionWeight weight, NRTSuggester suggester, LeafReader reader, IBits filterDocs, bool filtered, Automaton automaton)
    {
        this.weight = weight;
        this.suggester = suggester;
        this.reader = reader;
        this.automaton = automaton;
        this.filtered = filtered;
        this.filterDocs = filterDocs;
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        if (!(collector is TopSuggestDocsCollector))
        {
            throw new ArgumentException("collector is not of type TopSuggestDocsCollector");
        }

        suggester.Lookup(this, acceptDocs, ((TopSuggestDocsCollector)collector));
        return max;
    }

    public override long Cost => 0;

    /// <summary>
    /// Returns true if a document with <c>docID</c> is accepted, false if the docID maps to a
    /// deleted document or has been filtered out
    /// </summary>
    /// <param name="liveDocs">the <see cref="IBits"/> representing live docs, or possibly <c>null</c> if all docs
    ///     are live</param>
    public bool Accept(int docID, IBits liveDocs)
    {
        return (filterDocs == null || filterDocs.Get(docID)) && (liveDocs == null || liveDocs.Get(docID));
    }

    /// <summary>
    /// Returns the score for a matched completion based on the query time boost and the index time
    /// weight.
    /// </summary>
    public virtual float Score(float weight, float boost)
    {
        if (boost == 0F)
        {
            return weight;
        }

        if (weight == 0F)
        {
            return boost;
        }

        return weight * boost;
    }
}
