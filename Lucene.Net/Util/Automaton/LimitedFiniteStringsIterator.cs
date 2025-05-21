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

namespace Org.Apache.Lucene.Util.Automaton;
public class LimitedFiniteStringsIterator : FiniteStringsIterator
{
    /// <summary>
    /// Maximum number of finite strings to create.
    /// </summary>
    private readonly int limit;
    /// <summary>
    /// Number of generated finite strings.
    /// </summary>
    private int count = 0;
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "a">Automaton to create finite string from.</param>
    /// <param name = "limit">Maximum number of finite strings to create, or -1 for infinite.</param>
    public LimitedFiniteStringsIterator(Org.Apache.Lucene.Util.Automaton.Automaton a, int limit) : base(a)
    {
        if (limit != -1 && limit <= 0)
        {
            throw new ArgumentException("limit must be -1 (which means no limit), or > 0; got: " + limit);
        }

        this.limit = limit > 0 ? limit : int.MaxValue;
    }

    public override IntsRef Next()
    {
        if (count >= limit)
        {
            // Abort on limit.
            return null;
        }

        IntsRef result = base.Next();
        if (result != null)
        {
            count++;
        }

        return result;
    }

    /// <summary>
    /// Number of iterated finite strings.
    /// </summary>
    public virtual int Size()
    {
        return count;
    }
}