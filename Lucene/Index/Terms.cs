using System.Text;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Index;

/// <summary>
/// Access to the terms in a specific field. See <see cref="Fields"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Terms
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected Terms()
    {
    }

    /// <summary>
    /// Returns the <see cref="Terms"/> index for this field, or <see cref="EMPTY"/> if it has none.
    /// </summary>
    /// <returns>terms instance, or an empty instance if <c>field</c> does not exist in this reader</returns>
    /// <exception cref="IOException">if an I/O error occurs.</exception>
    public static Terms GetTerms(LeafReader reader, string field)
    {
        Terms terms = reader.Terms(field);
        if (terms == null)
        {
            return EMPTY;
        }

        return terms;
    }

    /// <summary>
    /// Returns an iterator that will step through all terms. This method will not return null.
    /// </summary>
    public abstract TermsEnum GetEnumerator();
    /// <summary>
    /// <para>
    /// Returns a TermsEnum that iterates over all terms and documents that are accepted by the
    /// provided <see cref="CompiledAutomaton"/>. If the <c>startTerm</c> is provided then the returned
    /// enum will only return terms <c>&gt; startTerm</c>, but you still must call next() first to get to
    /// the first term. Note that the provided <c>startTerm</c> must be accepted by the
    /// automaton.
    /// </para>
    /// <para>
    /// This is an expert low-level API and will only work for <c>NORMAL</c> compiled automata. To
    /// handle any compiled automata you should instead use <c>CompiledAutomaton.GetTermsEnum</c>
    /// instead.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: the returned TermsEnum cannot seek.
    /// </para>
    /// </summary>
    public virtual TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        TermsEnum termsEnum = GetEnumerator();
        if (compiled.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }

        if (startTerm == null)
        {
            return new AutomatonTermsEnum(termsEnum, compiled);
        }
        else
        {
            return new AnonymousAutomatonTermsEnum(termsEnum, compiled, startTerm);
        }
    }

    private sealed class AnonymousAutomatonTermsEnum : AutomatonTermsEnum
    {
        protected override BytesRef NextSeekTerm(BytesRef term)
        {
            if (term == null)
            {
                term = startTerm;
            }

            return base.NextSeekTerm(term);
        }

        private readonly BytesRef startTerm;
        public AnonymousAutomatonTermsEnum(TermsEnum termsEnum, CompiledAutomaton compiled, BytesRef startTerm) : base(termsEnum, compiled)
        {
            this.startTerm = startTerm;
        }
    }

    /// <summary>
    /// Like <see cref="Intersect(CompiledAutomaton, BytesRef)"/>, but the returned enum may also check the
    /// timeout while it scans terms internally. The default implementation ignores the timeout.
    /// </summary>
    /// <param name="queryTimeout">the timeout to check, or <c>null</c></param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm, QueryTimeout queryTimeout)
    {
        return Intersect(compiled, startTerm);
    }

    /// <summary>
    /// Returns the number of terms for this field, or -1 if this measure isn't stored by the codec.
    /// Note that, just like other term measures, this measure does not take deleted documents into
    /// account.
    /// </summary>
    public abstract long Size();
    /// <summary>
    /// Returns the sum of <see cref="TermsEnum.TotalTermFreq"/> for all terms in this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    public abstract long GetSumTotalTermFreq();
    /// <summary>
    /// Returns the sum of <see cref="TermsEnum.DocFreq()"/> for all terms in this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    public abstract long GetSumDocFreq();
    /// <summary>
    /// Returns the number of documents that have at least one term for this field. Note that, just
    /// like other term measures, this measure does not take deleted documents into account.
    /// </summary>
    public abstract int GetDocCount();
    /// <summary>
    /// Returns true if documents in this field store per-document term frequency (<see cref="PostingsEnum.Freq"/>).
    /// </summary>
    public abstract bool HasFreqs();
    /// <summary>
    /// Returns true if documents in this field store offsets.
    /// </summary>
    public abstract bool HasOffsets();
    /// <summary>
    /// Returns true if documents in this field store positions.
    /// </summary>
    public abstract bool HasPositions();
    /// <summary>
    /// Returns true if documents in this field store payloads.
    /// </summary>
    public abstract bool HasPayloads();
    /// <summary>
    /// Returns the smallest term (in lexicographic order) in the field. Note that, just like other
    /// term measures, this measure does not take deleted documents into account. This returns null
    /// when there are no terms.
    /// </summary>
    public virtual BytesRef GetMin()
    {
        return GetEnumerator().Next();
    }

    /// <summary>
    /// Returns the largest term (in lexicographic order) in the field. Note that, just like other term
    /// measures, this measure does not take deleted documents into account. This returns null when
    /// there are no terms.
    /// </summary>
    public virtual BytesRef GetMax()
    {
        long size = Size();
        if (size == 0)
        {
            // empty: only possible from a FilteredTermsEnum...
            return null;
        }
        else if (size >= 0)
        {
            // try to seek-by-ord
            try
            {
                TermsEnum firstiterator = GetEnumerator();
                firstiterator.SeekExact(size - 1);
                return firstiterator.Term();
            }
            catch (NotSupportedException)
            {
            }
        }

        // otherwise: binary search
        TermsEnum iterator = GetEnumerator();
        BytesRef v = iterator.Next();
        if (v == null)
        {
            // empty: only possible from a FilteredTermsEnum...
            return v;
        }

        BytesRefBuilder scratch = new BytesRefBuilder();
        scratch.Append((byte)0);
        // Iterates over digits:
        while (true)
        {
            int low = 0;
            int high = 256;
            // Binary search current digit to find the highest
            // digit before END:
            while (low != high)
            {
                int mid = (low + high) >>> 1;
                scratch.SetByteAt(scratch.Length() - 1, (byte)mid);
                if (iterator.SeekCeil(scratch.Get()) == TermsEnum.SeekStatus.END)
                {
                    // Scratch was too high
                    if (mid == 0)
                    {
                        scratch.SetLength(scratch.Length() - 1);
                        return scratch.Get();
                    }

                    high = mid;
                }
                else
                {
                    // Scratch was too low; there is at least one term
                    // still after it:
                    if (low == mid)
                    {
                        break;
                    }

                    low = mid;
                }
            }

            // Recurse to next digit:
            scratch.SetLength(scratch.Length() + 1);
            scratch.Grow(scratch.Length());
        }
    }

    /// <summary>
    /// Expert: returns additional information about this Terms instance for debugging purposes.
    /// </summary>
    public virtual object GetStats()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("impl=").Append(GetType().GetSimpleName());
        sb.Append(",size=").Append(Size());
        sb.Append(",docCount=").Append(GetDocCount());
        sb.Append(",sumTotalTermFreq=").Append(GetSumTotalTermFreq());
        sb.Append(",sumDocFreq=").Append(GetSumDocFreq());
        return sb.ToString();
    }

    /// <summary>
    /// An empty <see cref="Terms"/> which returns no terms
    /// </summary>
    private static readonly Terms EMPTY = new AnonymousTerms();
    private sealed class AnonymousTerms : Terms
    {
        public override TermsEnum GetEnumerator()
        {
            return TermsEnum.EMPTY;
        }

        public override long Size()
        {
            return 0;
        }

        public override long GetSumTotalTermFreq()
        {
            return 0;
        }

        public override long GetSumDocFreq()
        {
            return 0;
        }

        public override int GetDocCount()
        {
            return 0;
        }

        public override bool HasFreqs()
        {
            return false;
        }

        public override bool HasOffsets()
        {
            return false;
        }

        public override bool HasPositions()
        {
            return false;
        }

        public override bool HasPayloads()
        {
            return false;
        }
    }
}
