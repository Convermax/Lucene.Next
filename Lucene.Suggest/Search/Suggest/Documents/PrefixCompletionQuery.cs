using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// A <see cref="CompletionQuery"/> which takes an <see cref="Analyzer"/> to analyze the prefix of the query
/// term.
/// </para>
/// <para>
/// Example usage of querying an analyzed prefix 'sugg' against a field 'suggest_field' is as
/// follows:
/// </para>
/// <code>
///  CompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg"));
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class PrefixCompletionQuery : CompletionQuery
{
    /// <summary>
    /// Used to analyze the term text
    /// </summary>
    protected readonly CompletionAnalyzer analyzer;

    /// <summary>
    /// Calls <see cref="PrefixCompletionQuery.PrefixCompletionQuery(Analyzer, Term, BitsProducer)"/> with no
    /// filter
    /// </summary>
    public PrefixCompletionQuery(Analyzer analyzer, Term term) : this(analyzer, term, null)
    {
    }

    /// <summary>
    /// Constructs an analyzed prefix completion query
    /// </summary>
    /// <param name="analyzer">used to analyze the provided <see cref="Term.Text"/></param>
    /// <param name="term">query is run against <see cref="Term.Field"/> and <see cref="Term.Text"/> is analyzed with
    ///     <c>analyzer</c></param>
    /// <param name="filter">used to query on a sub set of documents</param>
    public PrefixCompletionQuery(Analyzer analyzer, Term term, BitsProducer filter) : base(term, filter)
    {
        if (!(analyzer is CompletionAnalyzer))
        {
            this.analyzer = new CompletionAnalyzer(analyzer);
        }
        else
        {
            this.analyzer = (CompletionAnalyzer)analyzer;
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        using (CompletionTokenStream stream = (CompletionTokenStream)analyzer.GetTokenStream(Field, Term.Text))
        {
            return new CompletionWeight(this, stream.ToAutomaton());
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    /// <summary>
    /// Gets the analyzer used to analyze the prefix.
    /// </summary>
    public virtual Analyzer Analyzer => analyzer;

    public override bool Equals(Query o)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }
}
