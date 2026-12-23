using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public class AutomatonQuery : MultiTermQuery, Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(AutomatonQuery));
    /// <summary>
    /// the automaton to match index terms against
    /// </summary>
    protected readonly Lucene.Util.Automaton.Automaton automaton;
    protected readonly CompiledAutomaton compiled;
    /// <summary>
    /// term containing the field, and possibly some pattern structure
    /// </summary>
    protected internal readonly Term term;
    protected readonly bool automatonIsBinary;
    // cache
    private readonly long ramBytesUsed;
    /// <summary>
    /// Create a new AutomatonQuery from an {@link Automaton}.
    /// </summary>
    /// <param name = "term">Term containing field and possibly some pattern structure. The term text is
    ///     ignored.</param>
    /// <param name = "automaton">Automaton to run, terms that are accepted are considered a match.</param>
    public AutomatonQuery(Term term, Lucene.Util.Automaton.Automaton automaton) : this(term, automaton, false)
    {
    }

    /// <summary>
    /// Create a new AutomatonQuery from an {@link Automaton}.
    /// </summary>
    /// <param name = "term">Term containing field and possibly some pattern structure. The term text is
    ///     ignored.</param>
    /// <param name = "automaton">Automaton to run, terms that are accepted are considered a match.</param>
    /// <param name = "isBinary">if true, this automaton is already binary and will not go through the
    ///     UTF32ToUTF8 conversion</param>
    public AutomatonQuery(Term term, Lucene.Util.Automaton.Automaton automaton, bool isBinary) : this(term, automaton, isBinary, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Create a new AutomatonQuery from an {@link Automaton}.
    /// </summary>
    /// <param name = "term">Term containing field and possibly some pattern structure. The term text is
    ///     ignored.</param>
    /// <param name = "automaton">Automaton to run, terms that are accepted are considered a match.</param>
    /// <param name = "isBinary">if true, this automaton is already binary and will not go through the
    ///     UTF32ToUTF8 conversion</param>
    /// <param name = "rewriteMethod">the rewriteMethod to use to build the final query from the automaton</param>
    public AutomatonQuery(Term term, Lucene.Util.Automaton.Automaton automaton, bool isBinary, Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : base(term.Field(), rewriteMethod)
    {
        this.term = term;
        this.automaton = automaton;
        this.automatonIsBinary = isBinary;
        this.compiled = new CompiledAutomaton(automaton, false, true, isBinary);

        // compiled may already reference the same Automaton instance; only count its bytes once.
        long automatonBytes = compiled.SharesAutomaton(automaton) ? 0L : automaton.RamBytesUsed();
        this.ramBytesUsed = BASE_RAM_BYTES + term.RamBytesUsed() + automatonBytes + compiled.RamBytesUsed();
    }

    protected override Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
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
        AutomatonQuery other = (AutomatonQuery)(obj);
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
    public virtual Lucene.Util.Automaton.Automaton GetAutomaton()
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