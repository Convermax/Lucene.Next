using Lucene.Util;
using static Lucene.Index.TermsEnum;

namespace Lucene.Index;

/// <summary>
/// Wrapper around a <see cref="TermsEnum"/> and an integer that identifies it. All operations that move
/// the current position of the <see cref="TermsEnum"/> must be performed via this wrapper class, not
/// directly on the wrapped <see cref="TermsEnum"/>.
/// </summary>
internal class TermsEnumIndex
{
    /// <summary>
    /// Copy the first 8 bytes of the given term as a comparable unsigned long. In case the term has
    /// less than 8 bytes, missing bytes will be replaced with zeroes. Note that two terms that produce
    /// the same long could still be different due to the fact that missing bytes are replaced with
    /// zeroes, e.g. <c>[1, 0]</c> and <c>[1]</c> get mapped to the same long.
    /// </summary>
    internal static long Prefix8ToComparableUnsignedLong(BytesRef term)
    {
        // Use Big Endian so that longs are comparable
        if (term.Length >= sizeof(long))
        {
            return (long)BitUtil.VhBeLong.Get(term.Bytes, term.Offset);
        }
        else
        {
            long l;
            int o;
            if (sizeof(int) <= term.Length)
            {
                l = (int)BitUtil.VhBeInt.Get(term.Bytes, term.Offset);
                o = sizeof(int);
            }
            else
            {
                l = 0;
                o = 0;
            }

            if (o + sizeof(short) <= term.Length)
            {
                l = (l << (sizeof(short) * 8)) | (long)ShortUtils.ToUnsignedLong((short)BitUtil.VhBeShort.Get(term.Bytes, term.Offset + o));
                o += sizeof(short);
            }

            if (o < term.Length)
            {
                l = (l << (sizeof(byte) * 8)) | (long)(ulong)term.Bytes[term.Offset + o];
            }

            l <<= (sizeof(long) - term.Length) << 3;
            return l;
        }
    }

    internal readonly int subIndex;
    internal TermsEnum termsEnum;
    private BytesRef currentTerm;
    private long currentTermPrefix8;
    internal TermsEnumIndex(TermsEnum termsEnum, int subIndex)
    {
        this.termsEnum = termsEnum;
        this.subIndex = subIndex;
    }

    internal virtual BytesRef Term
    {
        get => currentTerm;
        private set
        {
            currentTerm = value;
            if (currentTerm == null)
            {
                currentTermPrefix8 = 0;
            }
            else
            {
                currentTermPrefix8 = Prefix8ToComparableUnsignedLong(currentTerm);
            }
        }
    }

    internal virtual BytesRef Next()
    {
        BytesRef term = termsEnum.Next();
        Term = term;
        return term;
    }

    internal virtual TermsEnum.SeekStatus SeekCeil(BytesRef term)
    {
        TermsEnum.SeekStatus status = termsEnum.SeekCeil(term);
        if (status == SeekStatus.End)
        {
            Term = null;
        }
        else
        {
            Term = termsEnum.Term;
        }

        return status;
    }

    internal virtual bool SeekExact(BytesRef term)
    {
        bool found = termsEnum.SeekExact(term);
        if (found)
        {
            Term = termsEnum.Term;
        }
        else
        {
            Term = null;
        }

        return found;
    }

    internal virtual void SeekExact(long ord)
    {
        termsEnum.SeekExact(ord);
        Term = termsEnum.Term;
    }

    internal virtual void Reset(TermsEnumIndex tei)
    {
        termsEnum = tei.termsEnum;
        currentTerm = tei.currentTerm;
        currentTermPrefix8 = tei.currentTermPrefix8;
    }

    internal virtual int CompareTermTo(TermsEnumIndex that)
    {
        if (currentTermPrefix8 != that.currentTermPrefix8)
        {
            int cmp = LongUtils.CompareUnsigned(currentTermPrefix8, that.currentTermPrefix8);
            if (Asserts.Enabled && !(Integer.Signum(cmp) == Integer.Signum(Arrays.CompareUnsigned(currentTerm.Bytes, currentTerm.Offset, currentTerm.Offset + currentTerm.Length, that.currentTerm.Bytes, that.currentTerm.Offset, that.currentTerm.Offset + that.currentTerm.Length))))
                throw new InvalidOperationException("Integer.Signum(cmp)==Integer.Signum(Arrays.CompareUnsigned(currentTerm.bytes,currentTerm.offset,currentTerm.offset+currentTerm.length,that.currentTerm.bytes,that.currentTerm.offset,that.currentTerm.offset+that.currentTerm.length))");
            return cmp;
        }

        return Arrays.CompareUnsigned(currentTerm.Bytes, currentTerm.Offset, currentTerm.Offset + currentTerm.Length, that.currentTerm.Bytes, that.currentTerm.Offset, that.currentTerm.Offset + that.currentTerm.Length);
    }

    public override string ToString()
    {
        return Objects.ToString(termsEnum);
    }

    /// <summary>
    /// Wrapper around a term that allows for quick equals comparisons.
    /// </summary>
    internal class TermState
    {
        internal readonly BytesRefBuilder term = new BytesRefBuilder();
        internal long termPrefix8;
        internal virtual void CopyFrom(TermsEnumIndex tei)
        {
            term.CopyBytes(tei.Term);
            termPrefix8 = tei.currentTermPrefix8;
        }
    }

    internal virtual bool TermEquals(TermState that)
    {
        if (currentTermPrefix8 != that.termPrefix8)
        {
            return false;
        }

        return Arrays.Equals(currentTerm.Bytes, currentTerm.Offset, currentTerm.Offset + currentTerm.Length, that.term.Bytes, 0, that.term.Length);
    }
}
