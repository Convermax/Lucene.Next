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

namespace Lucene.Index;
public abstract class SortedSetDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SortedSetDocValues()
    {
    }

    /// <summary>
    /// Returns the next ordinal for the current document. It is illegal to call this method after
    /// {@link #advanceExact(int)} returned {@code false}. It is illegal to call this more than {@link
    /// #docValueCount()} times for the currently-positioned doc.
    /// </summary>
    /// <returns>next ordinal for the document. ordinals are dense, start at 0, then increment by 1 for
    ///     the next value in sorted order.</returns>
    public abstract long NextOrd();
    /// <summary>
    /// Retrieves the number of unique ords for the current document. This must always be greater than
    /// zero. It is illegal to call this method after {@link #advanceExact(int)} returned {@code
    /// false}.
    /// </summary>
    public abstract int DocValueCount();
    /// <summary>
    /// Retrieves the value for the specified ordinal. The returned {@link BytesRef} may be re-used
    /// across calls to lookupOrd so make sure to {@link BytesRef#deepCopyOf(BytesRef) copy it} if you
    /// want to keep it around.
    /// </summary>
    /// <param name = "ord">ordinal to lookup</param>
    /// <remarks>@see#nextOrd</remarks>
    public abstract BytesRef LookupOrd(long ord);
    /// <summary>
    /// Returns the number of unique values.
    /// </summary>
    /// <returns>number of unique values in this SortedDocValues. This is also equivalent to one plus
    ///     the maximum ordinal.</returns>
    public abstract long GetValueCount();
    /// <summary>
    /// If {@code key} exists, returns its ordinal, else returns {@code -insertionPoint-1}, like {@code
    /// DummyArrays.binarySearch}.
    /// </summary>
    /// <param name = "key">Key to look up</param>
    public virtual long LookupTerm(BytesRef key)
    {
        long low = 0;
        long high = GetValueCount() - 1;
        while (low <= high)
        {
            long mid = (low + high) >>> 1;
            BytesRef term = LookupOrd(mid);
            int cmp = term.CompareTo(key);
            if (cmp < 0)
            {
                low = mid + 1;
            }
            else if (cmp > 0)
            {
                high = mid - 1;
            }
            else
            {
                // key found
                return mid;
            }
        }

        // key not found.
        return -(low + 1);
    }

    /// <summary>
    /// Returns a {@link TermsEnum} over the values. The enum supports {@link TermsEnum#ord()} and
    /// {@link TermsEnum#seekExact(long)}.
    /// </summary>
    public virtual Lucene.Index.TermsEnum TermsEnum()
    {
        return new SortedSetDocValuesTermsEnum(this);
    }

    /// <summary>
    /// Returns a {@link TermsEnum} over the values, filtered by a {@link CompiledAutomaton} The enum
    /// supports {@link TermsEnum#ord()}.
    /// </summary>
    public virtual Lucene.Index.TermsEnum Intersect(CompiledAutomaton automaton)
    {
        Lucene.Index.TermsEnum @in = TermsEnum();
        switch (automaton.type)
        {
            case CompiledAutomaton.AUTOMATON_TYPE.NONE:
                return Index.TermsEnum.EMPTY;
            case CompiledAutomaton.AUTOMATON_TYPE.ALL:
                return @in;
            case CompiledAutomaton.AUTOMATON_TYPE.SINGLE:
                return new SingleTermsEnum(@in, automaton.term);
            case CompiledAutomaton.AUTOMATON_TYPE.NORMAL:
                return new AutomatonTermsEnum(@in, automaton);
            default:
                // unreachable
                throw new Exception("unhandled case");
                break;
        }
    }
}