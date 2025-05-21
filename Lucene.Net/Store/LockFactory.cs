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

namespace Org.Apache.Lucene.Store;
public abstract class LockFactory
{
    /// <summary>
    /// Return a new obtained Lock instance identified by lockName.
    /// </summary>
    /// <param name = "lockName">name of the lock to be created.</param>
    /// <exception cref = "LockObtainFailedException">(optional specific exception) if the lock could not be
    ///     obtained because it is currently held elsewhere.</exception>
    /// <exception cref = "IOException">if any i/o error occurs attempting to gain the lock</exception>
    public abstract Org.Apache.Lucene.Store.Lock ObtainLock(Org.Apache.Lucene.Store.Directory dir, string lockName);
}