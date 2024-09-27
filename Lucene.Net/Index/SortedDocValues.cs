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
public abstract class SortedDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SortedDocValues()
    {
    }

    /// <summary>
    /// Returns the ordinal for the current docID. It is illegal to call this method after {@link
    /// #advanceExact(int)} returned {@code false}.
    /// </summary>
    /// <returns>ordinal for the document: this is dense, starts at 0, then increments by 1 for the next
    ///     value in sorted order.</returns>
    public abstract int OrdValue();
    /// <summary>
    /// Retrieves the value for the specified ordinal. The returned {@link BytesRef} may be re-used
    /// across calls to {@link #lookupOrd(int)} so make sure to {@link BytesRef#deepCopyOf(BytesRef)
    /// copy it} if you want to keep it around.
    /// </summary>
    /// <param name = "ord">ordinal to lookup (must be &gt;= 0 and &lt; {@link #getValueCount()})</param>
    /// <remarks>@see#ordValue()</remarks>
    public abstract BytesRef LookupOrd(int ord);
    /// <summary>
    /// Returns the number of unique values.
    /// </summary>
    /// <returns>number of unique values in this SortedDocValues. This is also equivalent to one plus
    ///     the maximum ordinal.</returns>
    public abstract int GetValueCount();
    /// <summary>
    /// If {@code key} exists, returns its ordinal, else returns {@code -insertionPoint-1}, like {@code
    /// DummyArrays.binarySearch}.
    /// </summary>
    /// <param name = "key">Key to look up</param>
    public virtual int LookupTerm(BytesRef key)
    {
        int low = 0;
        int high = GetValueCount() - 1;
        while (low <= high)
        {
            int mid = (low + high) >>> 1;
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
        return new SortedDocValuesTermsEnum(this);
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