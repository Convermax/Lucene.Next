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

    public override int OrdValue()
    {
        return @in.OrdValue();
    }

    public override BytesRef LookupOrd(int ord)
    {
        return @in.LookupOrd(ord);
    }

    public override int GetValueCount()
    {
        return @in.GetValueCount();
    }

    public override int LookupTerm(BytesRef key)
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