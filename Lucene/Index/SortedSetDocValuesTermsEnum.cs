using Lucene.Util;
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
internal class SortedSetDocValuesTermsEnum : BaseTermsEnum
{
    private readonly SortedSetDocValues values;
    private long currentOrd = -1;
    private readonly BytesRefBuilder scratch;
    /// <summary>
    /// Creates a new TermsEnum over the provided values
    /// </summary>
    public SortedSetDocValuesTermsEnum(SortedSetDocValues values)
    {
        this.values = values;
        scratch = new BytesRefBuilder();
    }

    public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        long ord = values.LookupTerm(text);
        if (ord >= 0)
        {
            currentOrd = ord;
            scratch.CopyBytes(text);
            return SeekStatus.FOUND;
        }
        else
        {
            currentOrd = -ord - 1;
            if (currentOrd == values.GetValueCount())
            {
                return SeekStatus.END;
            }
            else
            {
                // TODO: hmm can we avoid this "extra" lookup?:
                scratch.CopyBytes(values.LookupOrd(currentOrd));
                return SeekStatus.NOT_FOUND;
            }
        }
    }

    public override bool SeekExact(BytesRef text)
    {
        long ord = values.LookupTerm(text);
        if (ord >= 0)
        {
            currentOrd = ord;
            scratch.CopyBytes(text);
            return true;
        }
        else
        {
            return false;
        }
    }

    public override void SeekExact(long ord)
    {
        if (Asserts.Enabled && !(ord >= 0 && ord < values.GetValueCount()))
            throw new InvalidOperationException("ord>=0&&ord<values.GetValueCount()");
        currentOrd = (int)(ord);
        scratch.CopyBytes(values.LookupOrd(currentOrd));
    }

    public override BytesRef Next()
    {
        currentOrd++;
        if (currentOrd >= values.GetValueCount())
        {
            return null;
        }

        scratch.CopyBytes(values.LookupOrd(currentOrd));
        return scratch.Get();
    }

    public override BytesRef Term()
    {
        return scratch.Get();
    }

    public override long Ord()
    {
        return currentOrd;
    }

    public override int DocFreq()
    {
        throw new NotSupportedException();
    }

    public override long TotalTermFreq()
    {
        throw new NotSupportedException();
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        throw new NotSupportedException();
    }

    public override ImpactsEnum Impacts(int flags)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        if (Asserts.Enabled && !(state != null && state is OrdTermState))
            throw new InvalidOperationException("state!=null&&stateisOrdTermState");
        this.SeekExact(((OrdTermState)(state)).ord);
    }

    public override TermState TermState()
    {
        OrdTermState state = new OrdTermState();
        state.ord = currentOrd;
        return state;
    }
}