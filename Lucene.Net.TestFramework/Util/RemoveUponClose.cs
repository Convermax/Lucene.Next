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

namespace Org.Apache.Lucene.Tests.Util;
internal sealed class RemoveUponClose : IDisposable
{
    private readonly System.IO.DirectoryInfo path;
    private readonly TestRuleMarkFailure failureMarker;
    private readonly string creationStack;
    public RemoveUponClose(System.IO.DirectoryInfo path, TestRuleMarkFailure failureMarker)
    {
        this.path = path;
        this.failureMarker = failureMarker;
        StringBuilder b = new StringBuilder();
        foreach (StackTraceElement e in Thread.CurrentThread().GetStackTrace())
        {
            b.Append('\t').Append(e.ToString()).Append('\n');
        }

        creationStack = b.ToString();
    }

    public void Dispose()
    {
        // only if there were no other test failures.
        if (failureMarker.WasSuccessful())
        {
            if (Files.Exists(path))
            {
                try
                {
                    IOUtils.Rm(path);
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException("Could not remove temporary location '" + path.ToAbsolutePath() + "', created at stack trace:\n" + creationStack, e);
                }
            }
        }
    }
}