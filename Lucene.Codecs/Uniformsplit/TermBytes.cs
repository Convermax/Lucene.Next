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

namespace Lucene.Codecs.Uniformsplit;
public class TermBytes : Accountable
{
    private static readonly long BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermBytes));
    protected int mdpLength;
    protected BytesRef term;
    public TermBytes(int mdpLength, BytesRef term)
    {
        Reset(mdpLength, term);
    }

    public virtual TermBytes Reset(int mdpLength, BytesRef term)
    {
        if (Asserts.Enabled && !(term.length > 0 && mdpLength > 0 || term.length == 0 && mdpLength == 0))
            throw new InvalidOperationException("Inconsistent mdpLength=" + mdpLength + ", term.length=" + term.length);
        if (Asserts.Enabled && !(term.length == 0 || mdpLength <= term.length))
            throw new InvalidOperationException("Too large mdpLength=" + mdpLength + ", term.length=" + term.length);
        if (Asserts.Enabled && !(term.offset == 0))
            throw new InvalidOperationException("term.offset==0");
        this.mdpLength = mdpLength;
        this.term = term;
        return this;
    }

    /// <summary>
    /// </summary>
    /// <returns>This term MDP length.</returns>
    /// <remarks>@seeTermBytes</remarks>
    public virtual int GetMdpLength()
    {
        return mdpLength;
    }

    /// <summary>
    /// </summary>
    /// <returns>This term bytes.</returns>
    public virtual BytesRef GetTerm()
    {
        return term;
    }

    /// <summary>
    /// </summary>
    /// <returns>The offset of this term incremental encoding suffix.</returns>
    /// <remarks>@seeTermBytes</remarks>
    public virtual int GetSuffixOffset()
    {
        return Math.Max(mdpLength - 1, 0);
    }

    /// <summary>
    /// </summary>
    /// <returns>The length of this term incremental encoding suffix.</returns>
    /// <remarks>@seeTermBytes</remarks>
    public virtual int GetSuffixLength()
    {
        return term.length - GetSuffixOffset();
    }

    /// <summary>
    /// Computes the length of the minimal distinguishing prefix (MDP) between a current term and its
    /// previous term (terms are alphabetically sorted).
    /// 
    /// <p>Example: If previous="car" and current="cartridge", then MDP length is 4. It is the length
    /// of the minimal prefix distinguishing "cartridge" from "car", that is, the length of "cart".
    /// </summary>
    /// <remarks>@seeTermBytes</remarks>
    public static int ComputeMdpLength(BytesRef previousTerm, BytesRef currentTerm)
    {
        int mdpLength = previousTerm == null ? 1 : StringHelper.SortKeyLength(previousTerm, currentTerm);
        return Math.Min(mdpLength, currentTerm.length);
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_USAGE + RamUsageUtil.RamBytesUsed(term);
    }
}