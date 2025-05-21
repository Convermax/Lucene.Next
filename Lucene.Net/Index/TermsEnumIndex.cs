using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Util;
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
internal class TermsEnumIndex
{
    internal static readonly TermsEnumIndex[] EMPTY_ARRAY = new TermsEnumIndex[0];
    /// <summary>
    /// Copy the first 8 bytes of the given term as a comparable unsigned long. In case the term has
    /// less than 8 bytes, missing bytes will be replaced with zeroes. Note that two terms that produce
    /// the same long could still be different due to the fact that missing bytes are replaced with
    /// zeroes, e.g. {@code [1, 0]} and {@code [1]} get mapped to the same long.
    /// </summary>
    internal static long Prefix8ToComparableUnsignedLong(BytesRef term)
    {
        // Use Big Endian so that longs are comparable
        if (term.length >= sizeof(long) )
        {
            return (long)(BitUtil.VH_BE_LONG.Get(term.bytes, term.offset));
        }
        else
        {
            long l;
            int o;
            if (sizeof(int) <= term.length)
            {
                l = (int)(BitUtil.VH_BE_INT.Get(term.bytes, term.offset));
                o = sizeof(int);
            }
            else
            {
                l = 0;
                o = 0;
            }

            if (o + sizeof(short) <= term.length)
            {
                l = (l << (sizeof(short) * 8)) | Short.ToUnsignedLong((short)(BitUtil.VH_BE_SHORT.Get(term.bytes, term.offset + o)));
                o += sizeof(short);
            }

            if (o < term.length)
            {
                l = (l << (sizeof(byte) * 8)) | (ulong)(term.bytes[term.offset + o]);
            }

            l <<= (sizeof(long)  - term.length) << 3;
            return l;
        }
    }

    internal readonly int subIndex;
    internal Org.Apache.Lucene.Index.TermsEnum termsEnum;
    private BytesRef currentTerm;
    private long currentTermPrefix8;
    internal TermsEnumIndex(Org.Apache.Lucene.Index.TermsEnum termsEnum, int subIndex)
    {
        this.termsEnum = termsEnum;
        this.subIndex = subIndex;
    }

    internal virtual BytesRef Term()
    {
        return currentTerm;
    }

    private void SetTerm(BytesRef term)
    {
        currentTerm = term;
        if (currentTerm == null)
        {
            currentTermPrefix8 = 0;
        }
        else
        {
            currentTermPrefix8 = Prefix8ToComparableUnsignedLong(currentTerm);
        }
    }

    internal virtual BytesRef Next()
    {
        BytesRef term = termsEnum.Next();
        SetTerm(term);
        return term;
    }

    internal virtual Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef term)
    {
        Org.Apache.Lucene.Index.TermsEnum.SeekStatus status = termsEnum.SeekCeil(term);
        if (status == SeekStatus.END)
        {
            SetTerm(null);
        }
        else
        {
            SetTerm(termsEnum.Term());
        }

        return status;
    }

    internal virtual bool SeekExact(BytesRef term)
    {
        bool found = termsEnum.SeekExact(term);
        if (found)
        {
            SetTerm(termsEnum.Term());
        }
        else
        {
            SetTerm(null);
        }

        return found;
    }

    internal virtual void SeekExact(long ord)
    {
        termsEnum.SeekExact(ord);
        SetTerm(termsEnum.Term());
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
            int cmp = Long.CompareUnsigned(currentTermPrefix8, that.currentTermPrefix8);
            if (!(Integer.Signum(cmp) == Integer.Signum(Arrays.CompareUnsigned(currentTerm.bytes, currentTerm.offset, currentTerm.offset + currentTerm.length, that.currentTerm.bytes, that.currentTerm.offset, that.currentTerm.offset + that.currentTerm.length))))
                Debug.Fail("Integer.Signum(cmp)==Integer.Signum(Arrays.CompareUnsigned(currentTerm.bytes,currentTerm.offset,currentTerm.offset+currentTerm.length,that.currentTerm.bytes,that.currentTerm.offset,that.currentTerm.offset+that.currentTerm.length))");
            return cmp;
        }

        return DummyArrays.CompareUnsigned(currentTerm.bytes, currentTerm.offset, currentTerm.offset + currentTerm.length, that.currentTerm.bytes, that.currentTerm.offset, that.currentTerm.offset + that.currentTerm.length);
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
        private readonly BytesRefBuilder term = new BytesRefBuilder();
        private long termPrefix8;
        internal virtual void CopyFrom(TermsEnumIndex tei)
        {
            term.CopyBytes(tei.Term());
            termPrefix8 = tei.currentTermPrefix8;
        }
    }

    internal virtual bool TermEquals(TermState that)
    {
        if (currentTermPrefix8 != that.termPrefix8)
        {
            return false;
        }

        return DummyArrays.Equals(currentTerm.bytes, currentTerm.offset, currentTerm.offset + currentTerm.length, that.term.Bytes(), 0, that.term.Length());
    }
}