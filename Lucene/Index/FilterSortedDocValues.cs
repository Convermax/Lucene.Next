using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Index;

/// <summary>
/// Delegates all methods to a wrapped <see cref="SortedDocValues"/>.
/// </summary>
public abstract class FilterSortedDocValues : SortedDocValues
{
    /// <summary>
    /// Wrapped values
    /// </summary>
    protected readonly SortedDocValues @in;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public FilterSortedDocValues(SortedDocValues @in)
    {
        Objects.RequireNonNull(@in);
        this.@in = @in;
    }

    public override bool AdvanceExact(int target)
    {
        return @in.AdvanceExact(target);
    }

    public override int OrdValue => @in.OrdValue;

    public override BytesRef LookupOrd(int ord)
    {
        return @in.LookupOrd(ord);
    }

    public override int ValueCount => @in.ValueCount;

    public override int LookupTerm(BytesRef key)
    {
        return @in.LookupTerm(key);
    }

    public override TermsEnum GetTermsEnum()
    {
        return @in.GetTermsEnum();
    }

    public override TermsEnum Intersect(CompiledAutomaton automaton)
    {
        return @in.Intersect(automaton);
    }

    public override int DocID => @in.DocID;

    public override int NextDoc()
    {
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        return @in.Advance(target);
    }

    public override long Cost => @in.Cost;
}
