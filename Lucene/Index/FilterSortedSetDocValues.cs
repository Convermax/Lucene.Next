using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Index;

/// <summary>
/// Delegates all methods to a wrapped <see cref="SortedSetDocValues"/>.
/// </summary>
public class FilterSortedSetDocValues : SortedSetDocValues
{
    /// <summary>
    /// Wrapped values
    /// </summary>
    protected readonly SortedSetDocValues @in;
    /// <summary>
    /// Initializes delegate
    /// </summary>
    public FilterSortedSetDocValues(SortedSetDocValues @in)
    {
        Objects.RequireNonNull(@in);
        this.@in = @in;
    }

    public override bool AdvanceExact(int target)
    {
        return @in.AdvanceExact(target);
    }

    public override long NextOrd()
    {
        return @in.NextOrd();
    }

    public override int DocValueCount()
    {
        return @in.DocValueCount();
    }

    public override BytesRef LookupOrd(long ord)
    {
        return @in.LookupOrd(ord);
    }

    public override long GetValueCount()
    {
        return @in.GetValueCount();
    }

    public override long LookupTerm(BytesRef key)
    {
        return @in.LookupTerm(key);
    }

    public override TermsEnum TermsEnum()
    {
        return @in.TermsEnum();
    }

    public override TermsEnum Intersect(CompiledAutomaton automaton)
    {
        return @in.Intersect(automaton);
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextDoc()
    {
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        return @in.Advance(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }
}
