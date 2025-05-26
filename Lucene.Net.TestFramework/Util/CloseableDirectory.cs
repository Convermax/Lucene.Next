using Org.Apache.Lucene.Tests.Store;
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
internal sealed class CloseableDirectory : IDisposable
{
    private readonly BaseDirectoryWrapper dir;
    private readonly TestRuleMarkFailure failureMarker;
    public CloseableDirectory(BaseDirectoryWrapper dir, TestRuleMarkFailure failureMarker)
    {
        this.dir = dir;
        this.failureMarker = failureMarker;
    }

    public void Dispose()
    {
        // We only attempt to check open/closed state if there were no other test
        // failures.
        try
        {
            if (failureMarker.WasSuccessful() && dir.IsOpen())
            {
                DummyAssert.Fail("Directory not closed: " + dir);
            }
        }
        finally
        {
        }
    }
}