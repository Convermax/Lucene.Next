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
public class Transition : Accountable
{
    /// <summary>
    /// static estimation of bytes used
    /// </summary>
    public static readonly long BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Transition));
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Transition()
    {
    }

    /// <summary>
    /// Source state.
    /// </summary>
    public int source;
    /// <summary>
    /// Destination state.
    /// </summary>
    public int dest;
    /// <summary>
    /// Minimum accepted label (inclusive).
    /// </summary>
    public int min;
    /// <summary>
    /// Maximum accepted label (inclusive).
    /// </summary>
    public int max;
    /// <summary>
    /// Remembers where we are in the iteration; init to -1 to provoke exception if nextTransition is
    /// called without first initTransition.
    /// </summary>
    internal int transitionUpto = -1;
    public override string ToString()
    {
        return source + " --> " + dest + " " + (char)(min) + "-" + (char)(max);
    }

    public virtual long RamBytesUsed()
    {
        return BYTES_USED;
    }
}