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
public sealed class Impact
{
    /// <summary>
    /// Term frequency of the term in the document.
    /// </summary>
    public int freq;
    /// <summary>
    /// Norm factor of the document.
    /// </summary>
    public long norm;
    /// <summary>
    /// Constructor.
    /// </summary>
    public Impact(int freq, long norm)
    {
        this.freq = freq;
        this.norm = norm;
    }

    public override string ToString()
    {
        return "{freq=" + freq + ",norm=" + norm + "}";
    }

    public override int GetHashCode()
    {
        int h = freq;
        h = 31 * h + Long.GetHashCode(norm);
        return h;
    }

    public override bool Equals(object obj)
    {
        if (obj == null || GetType() != obj.GetType())
            return false;
        Org.Apache.Lucene.Index.Impact other = (Org.Apache.Lucene.Index.Impact)(obj);
        return freq == other.freq && norm == other.norm;
    }
}