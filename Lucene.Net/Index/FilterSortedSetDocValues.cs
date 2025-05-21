using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Index;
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

    public override Org.Apache.Lucene.Index.TermsEnum TermsEnum()
    {
        return @in.TermsEnum();
    }

    public override Org.Apache.Lucene.Index.TermsEnum Intersect(CompiledAutomaton automaton)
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