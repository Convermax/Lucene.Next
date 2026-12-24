using System.Text;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="Query"/> that will match terms against a finite-state machine.
/// </para>
/// <para>
/// This query will match documents that contain terms accepted by a given finite-state machine.
/// The automaton can be constructed with the <c>Lucene.Util.Automaton</c> API.
/// Alternatively, it can be created from a regular expression with <see cref="RegexpQuery"/> or from the
/// standard Lucene wildcard syntax with <see cref="WildcardQuery"/>.
/// </para>
/// <para>
/// When the query is executed, it will enumerate the term dictionary in an intelligent way to
/// reduce the number of comparisons. For example: the regular expression of <c>[dl]og?</c>
/// will make approximately four comparisons: do, dog, lo, and log.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AutomatonQuery : MultiTermQuery, Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(AutomatonQuery));
    /// <summary>
    /// the automaton to match index terms against
    /// </summary>
    protected readonly Automaton automaton;
    protected readonly CompiledAutomaton compiled;
    /// <summary>
    /// term containing the field, and possibly some pattern structure
    /// </summary>
    protected internal readonly Term term;
    protected readonly bool automatonIsBinary;
    // cache
    private readonly long ramBytesUsed;
    /// <summary>
    /// Create a new AutomatonQuery from an <see cref="Automaton"/>.
    /// </summary>
    /// <param name="term">Term containing field and possibly some pattern structure. The term text is
    ///     ignored.</param>
    /// <param name="automaton">Automaton to run, terms that are accepted are considered a match.</param>
    public AutomatonQuery(Term term, Automaton automaton) : this(term, automaton, false)
    {
    }

    /// <summary>
    /// Create a new AutomatonQuery from an <see cref="Automaton"/>.
    /// </summary>
    /// <param name="term">Term containing field and possibly some pattern structure. The term text is
    ///     ignored.</param>
    /// <param name="automaton">Automaton to run, terms that are accepted are considered a match.</param>
    /// <param name="isBinary">if true, this automaton is already binary and will not go through the
    ///     UTF32ToUTF8 conversion</param>
    public AutomatonQuery(Term term, Automaton automaton, bool isBinary) : this(term, automaton, isBinary, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Create a new AutomatonQuery from an <see cref="Automaton"/>.
    /// </summary>
    /// <param name="term">Term containing field and possibly some pattern structure. The term text is
    ///     ignored.</param>
    /// <param name="automaton">Automaton to run, terms that are accepted are considered a match.</param>
    /// <param name="isBinary">if true, this automaton is already binary and will not go through the
    ///     UTF32ToUTF8 conversion</param>
    /// <param name="rewriteMethod">the rewriteMethod to use to build the final query from the automaton</param>
    public AutomatonQuery(Term term, Automaton automaton, bool isBinary, MultiTermQuery.RewriteMethod rewriteMethod) : base(term.Field(), rewriteMethod)
    {
        this.term = term;
        this.automaton = automaton;
        this.automatonIsBinary = isBinary;
        this.compiled = new CompiledAutomaton(automaton, false, true, isBinary);

        // compiled may already reference the same Automaton instance; only count its bytes once.
        long automatonBytes = compiled.SharesAutomaton(automaton) ? 0L : automaton.RamBytesUsed();
        this.ramBytesUsed = BASE_RAM_BYTES + term.RamBytesUsed() + automatonBytes + compiled.RamBytesUsed();
    }

    protected override TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
    {
        return compiled.GetTermsEnum(terms);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + compiled.GetHashCode();
        result = prime * result + ((term == null) ? 0 : term.GetHashCode());
        return result;
    }

    public override bool Equals(Query obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (!SameClassAs(obj))
            return false;
        AutomatonQuery other = (AutomatonQuery)obj;
        if (!compiled.Equals(other.compiled))
            return false;
        if (term == null)
        {
            if (other.term != null)
                return false;
        }
        else if (!term.Equals(other.term))
            return false;
        return true;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!term.Field().Equals(field))
        {
            buffer.Append(term.Field());
            buffer.Append(":");
        }

        buffer.Append(GetType().GetSimpleName());
        buffer.Append(" {");
        buffer.Append('\n');
        buffer.Append(automaton.ToString());
        buffer.Append("}");
        return buffer.ToString();
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            compiled.Visit(visitor, this, field);
        }
    }

    /// <summary>
    /// Returns the automaton used to create this query
    /// </summary>
    public virtual Automaton GetAutomaton()
    {
        return automaton;
    }

    public virtual CompiledAutomaton GetCompiled()
    {
        return compiled;
    }

    /// <summary>
    /// Is this a binary (byte) oriented automaton. See the constructor.
    /// </summary>
    public virtual bool IsAutomatonBinary()
    {
        return automatonIsBinary;
    }

    public virtual long RamBytesUsed()
    {
        return ramBytesUsed;
    }
}
