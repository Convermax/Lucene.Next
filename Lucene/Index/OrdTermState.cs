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
public class OrdTermState : TermState
{
    /// <summary>
    /// Term ordinal, i.e. its position in the full list of sorted terms.
    /// </summary>
    public long ord;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public OrdTermState()
    {
    }

    public override void CopyFrom(TermState other)
    {
        if (Asserts.Enabled && !(other is OrdTermState))
            throw new InvalidOperationException("can not copy from " + other.GetType().GetName());
        this.ord = ((OrdTermState)(other)).ord;
    }

    public override string ToString()
    {
        return "OrdTermState ord=" + ord;
    }
}