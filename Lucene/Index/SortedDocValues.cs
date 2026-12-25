using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Packed;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A per-document byte[] with presorted values. This is fundamentally an iterator over the int ord
/// values per document, with random access APIs to resolve an int ord to BytesRef.
/// </para>
/// <para>
/// Per-Document values in a SortedDocValues are deduplicated, dereferenced, and sorted into a
/// dictionary of unique values. A pointer to the dictionary value (ordinal) can be retrieved for
/// each document. Ordinals are dense and in increasing sorted order.
/// </para>
/// </summary>
public abstract class SortedDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SortedDocValues()
    {
    }

    /// <summary>
    /// Returns the ordinal for the current docID. It is illegal to call this method after <c>AdvanceExact(int)</c> returned <c>false</c>.
    /// </summary>
    /// <returns>ordinal for the document: this is dense, starts at 0, then increments by 1 for the next
    ///     value in sorted order.</returns>
    public abstract int OrdValue { get; }

    /// <summary>
    /// A way to the ordinals of all documents without a call for each, if every document has one, else null. It does not move this iterator.
    /// </summary>
    internal virtual DirectBlock.Reader GetOrdsAhead()
    {
        return null;
    }

    /// <summary>
    /// Retrieves the value for the specified ordinal. The returned <see cref="BytesRef"/> may be re-used
    /// across calls to <see cref="LookupOrd(int)"/> so make sure to copy it if you want to keep it around.
    /// </summary>
    /// <param name="ord">ordinal to lookup (must be &gt;= 0 and &lt; <see cref="ValueCount"/>)</param>
    /// <seealso cref="OrdValue"/>
    public abstract BytesRef LookupOrd(int ord);
    /// <summary>
    /// Returns the number of unique values.
    /// </summary>
    /// <returns>number of unique values in this SortedDocValues. This is also equivalent to one plus
    ///     the maximum ordinal.</returns>
    public abstract int ValueCount { get; }
    /// <summary>
    /// If <c>key</c> exists, returns its ordinal, else returns <c>-insertionPoint-1</c>, like <c>Arrays.binarySearch</c>.
    /// </summary>
    /// <param name="key">Key to look up</param>
    public virtual int LookupTerm(BytesRef key)
    {
        int low = 0;
        int high = ValueCount - 1;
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
    /// Returns a <see cref="Lucene.Index.TermsEnum"/> over the values. The enum supports <see cref="Lucene.Index.TermsEnum.Ord"/> and
    /// <see cref="Lucene.Index.TermsEnum.SeekExact(long)"/>.
    /// </summary>
    public virtual TermsEnum GetTermsEnum()
    {
        return new SortedDocValuesTermsEnum(this);
    }

    /// <summary>
    /// <para>
    /// Fills <c>bitSet</c> with the doc IDs in <c>[fromDoc, toDoc)</c> whose ordinals are in <c>[minOrd, maxOrd]</c>. This is a bulk operation that avoids per-doc virtual dispatch overhead.
    /// </para>
    /// <para>
    /// The default implementation falls back to per-doc evaluation via <c>AdvanceExact</c> and
    /// <see cref="OrdValue"/>. Subclasses with random-access storage (e.g., dense fixed-bitsPerValue
    /// fields) can override this for significantly better performance.
    /// </para>
    /// </summary>
    /// <param name="fromDoc">first doc ID to evaluate (inclusive)</param>
    /// <param name="toDoc">last doc ID to evaluate (exclusive)</param>
    /// <param name="minOrd">lower bound of the ordinal range (inclusive)</param>
    /// <param name="maxOrd">upper bound of the ordinal range (inclusive)</param>
    /// <param name="bitSet">the bitset to fill</param>
    /// <param name="offset">subtracted from each doc ID before setting the bit</param>
    public virtual void OrdinalRangeIntoBitSet(int fromDoc, int toDoc, long minOrd, long maxOrd, FixedBitSet bitSet, int offset)
    {
        for (int doc = DocID >= fromDoc ? DocID : Advance(fromDoc); doc < toDoc; doc = NextDoc())
        {
            long ord = OrdValue;
            if (ord >= minOrd && ord <= maxOrd)
            {
                bitSet.Set(doc - offset);
            }
        }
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
