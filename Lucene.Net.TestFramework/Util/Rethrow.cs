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

namespace Org.Apache.Lucene.Tests.Util;
public sealed class Rethrow
{
    private Rethrow()
    {
    }

    /// <summary>
    /// Rethrows <code>t</code> (identical object).
    /// </summary>
    public static void Rethrow(Exception t)
    {
        Rethrow.Rethrow0(t);
    }

    private static void Rethrow0<T>(Exception t)
        where T : Exception
    {
        throw (T)(t);
    }
}