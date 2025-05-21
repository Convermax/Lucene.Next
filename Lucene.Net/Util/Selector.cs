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

namespace Org.Apache.Lucene.Util;
public abstract class Selector
{
    /// <summary>
    /// Reorder elements so that the element at position {@code k} is the same as if all elements were
    /// sorted and all other elements are partitioned around it: {@code [from, k)} only contains
    /// elements that are less than or equal to {@code k} and {@code (k, to)} only contains elements
    /// that are greater than or equal to {@code k}.
    /// </summary>
    public abstract void Select(int from, int to, int k);
    internal virtual void CheckArgs(int from, int to, int k)
    {
        if (k < from)
        {
            throw new ArgumentException("k must be >= from");
        }

        if (k >= to)
        {
            throw new ArgumentException("k must be < to");
        }
    }

    /// <summary>
    /// Swap values at slots <code>i</code> and <code>j</code>.
    /// </summary>
    protected abstract void Swap(int i, int j);
}