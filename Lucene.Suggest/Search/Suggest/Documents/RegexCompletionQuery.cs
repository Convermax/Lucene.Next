using Lucene.Index;
using Lucene.Util.Automaton;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// A <see cref="CompletionQuery"/> which takes a regular expression as the prefix of the query term.
/// </para>
/// <para>
/// Example usage of querying a prefix of 'sug' and 'sub' as a regular expression against a
/// suggest field 'suggest_field':
/// </para>
/// <code>
///  CompletionQuery query = new RegexCompletionQuery(new Term("suggest_field", "su[g|b]"));
/// </code>
/// <para>
/// See <see cref="RegExp"/> for the supported regular expression syntax
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class RegexCompletionQuery : CompletionQuery
{
    private readonly int flags;
    private readonly int determinizeWorkLimit;

    /// <summary>
    /// Calls <see cref="RegexCompletionQuery.RegexCompletionQuery(Term, BitsProducer)"/> with no filter
    /// </summary>
    public RegexCompletionQuery(Term term) : this(term, null)
    {
    }

    /// <summary>
    /// Calls <see cref="RegexCompletionQuery.RegexCompletionQuery(Term, int, int, BitsProducer)"/> enabling
    /// all optional regex syntax and <c>determinizeWorkLimit</c> of <see cref="Operations.DefaultDeterminizeWorkLimit"/>
    /// </summary>
    public RegexCompletionQuery(Term term, BitsProducer filter) : this(term, RegExp.All, Operations.DefaultDeterminizeWorkLimit, filter)
    {
    }

    /// <summary>
    /// Calls <see cref="RegexCompletionQuery.RegexCompletionQuery(Term, int, int, BitsProducer)"/> with no
    /// filter
    /// </summary>
    public RegexCompletionQuery(Term term, int flags, int determinizeWorkLimit) : this(term, flags, determinizeWorkLimit, null)
    {
    }

    /// <summary>
    /// Constructs a regular expression completion query
    /// </summary>
    /// <param name="term">query is run against <see cref="Term.Field"/> and <see cref="Term.Text"/> is interpreted as
    ///     a regular expression</param>
    /// <param name="flags">used as syntax_flag in <see cref="RegExp.RegExp(string, int)"/></param>
    /// <param name="determinizeWorkLimit">used in <see cref="Operations.Determinize(Automaton, int)"/></param>
    /// <param name="filter">used to query on a sub set of documents</param>
    public RegexCompletionQuery(Term term, int flags, int determinizeWorkLimit, BitsProducer filter) : base(term, filter)
    {
        this.flags = flags;
        this.determinizeWorkLimit = determinizeWorkLimit;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        // If an empty regex is provided, we return an automaton that matches nothing. This ensures
        // consistency with PrefixCompletionQuery, which returns no results for an empty term.
        Automaton automaton = Term.Text.IsEmpty() ? Automata.MakeEmpty() : Operations.Determinize(new RegExp(Term.Text, flags).ToAutomaton(), determinizeWorkLimit);
        return new CompletionWeight(this, automaton);
    }

    /// <summary>
    /// Get the regex flags
    /// </summary>
    public virtual int Flags => flags;

    /// <summary>
    /// Get the maximum effort permitted to determinize the automaton
    /// </summary>
    public virtual int DeterminizeWorkLimit => determinizeWorkLimit;

    public override bool Equals(Query o)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }
}
