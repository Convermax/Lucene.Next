using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A multi-valued version of <see cref="SortedDocValues"/>.
/// </para>
/// <para>
/// Per-Document values in a SortedSetDocValues are deduplicated, dereferenced, and sorted into a
/// dictionary of unique values. A pointer to the dictionary value (ordinal) can be retrieved for
/// each document. Ordinals are dense and in increasing sorted order.
/// </para>
/// </summary>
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
    /// <c>AdvanceExact(int)</c> returned <c>false</c>. It is illegal to call this more than <see cref="DocValueCount"/> times for the currently-positioned doc.
    /// </summary>
    /// <returns>next ordinal for the document. ordinals are dense, start at 0, then increment by 1 for
    ///     the next value in sorted order.</returns>
    public abstract long NextOrd();
    /// <summary>
    /// The ordinals of many documents, as <see cref="SortedNumericDocValues.AllOrdinals"/> gives them.
    /// </summary>
    internal virtual int AllOrdinals(ReadOnlySpan<int> docs, ref int[] ordinals)
    {
        return -1;
    }

    /// <summary>
    /// Retrieves the number of unique ords for the current document. This must always be greater than
    /// zero. It is illegal to call this method after <c>AdvanceExact(int)</c> returned <c>false</c>.
    /// </summary>
    public abstract int DocValueCount { get; }
    /// <summary>
    /// Retrieves the value for the specified ordinal. The returned <see cref="BytesRef"/> may be re-used
    /// across calls to lookupOrd so make sure to copy it if you
    /// want to keep it around.
    /// </summary>
    /// <param name="ord">ordinal to lookup</param>
    /// <seealso cref="NextOrd"/>
    public abstract BytesRef LookupOrd(long ord);
    /// <summary>
    /// Returns the number of unique values.
    /// </summary>
    /// <returns>number of unique values in this SortedDocValues. This is also equivalent to one plus
    ///     the maximum ordinal.</returns>
    public abstract long ValueCount { get; }
    /// <summary>
    /// If <c>key</c> exists, returns its ordinal, else returns <c>-insertionPoint-1</c>, like <c>Arrays.binarySearch</c>.
    /// </summary>
    /// <param name="key">Key to look up</param>
    public virtual long LookupTerm(BytesRef key)
    {
        long low = 0;
        long high = ValueCount - 1;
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
    /// Returns a <see cref="Lucene.Index.TermsEnum"/> over the values. The enum supports <see cref="Lucene.Index.TermsEnum.Ord"/> and
    /// <see cref="Lucene.Index.TermsEnum.SeekExact(long)"/>.
    /// </summary>
    public virtual TermsEnum GetTermsEnum()
    {
        return new SortedSetDocValuesTermsEnum(this);
    }

    /// <summary>
    /// Returns a <see cref="Lucene.Index.TermsEnum"/> over the values, filtered by a <see cref="CompiledAutomaton"/> The enum
    /// supports <see cref="Lucene.Index.TermsEnum.Ord"/>.
    /// </summary>
    public virtual TermsEnum Intersect(CompiledAutomaton automaton)
    {
        TermsEnum @in = GetTermsEnum();
        switch (automaton.Type)
        {
            case CompiledAutomaton.AutomatonType.None:
                return Index.TermsEnum.Empty;
            case CompiledAutomaton.AutomatonType.All:
                return @in;
            case CompiledAutomaton.AutomatonType.Single:
                return new SingleTermsEnum(@in, automaton.Term);
            case CompiledAutomaton.AutomatonType.Normal:
                return new AutomatonTermsEnum(@in, automaton);
            default:
                // unreachable
                throw new Exception("unhandled case");
        }
    }
}
