using Lucene.Index;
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

namespace Lucene.Tests.Index;
public abstract class SuppressingConcurrentMergeScheduler : ConcurrentMergeScheduler
{
    protected override void HandleMergeException(Exception exc)
    {
        // Suppress if any exception in the cause chain is OK. Rethrow the original otherwise.
        Exception cause = exc;
        while (cause != null)
        {
            if (IsOK(cause))
            {
                return;
            }

            cause = cause.GetCause();
        }

        base.HandleMergeException(exc);
    }

    protected abstract bool IsOK(Exception t);
}