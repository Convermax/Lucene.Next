using Lucene.Util;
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

namespace Lucene.Tests.Util;
public class FailOnNonBulkMergesInfoStream : InfoStream
{
    public override void Dispose()
    {
    }

    public override bool IsEnabled(string component)
    {
        return true;
    }

    public override void Message(string component, string message)
    {
        if (Asserts.Enabled && !(!message.Contains("non-bulk merges")))
            throw new InvalidOperationException("!message.Contains(\"non-bulk merges\")");
    }
}