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
public class NullInfoStream : InfoStream
{
    public override void Message(string component, string message)
    {
        if (Asserts.Enabled && !(component != null))
            throw new InvalidOperationException("component!=null");
        if (Asserts.Enabled && !(message != null))
            throw new InvalidOperationException("message!=null");
    }

    public override bool IsEnabled(string component)
    {
        if (Asserts.Enabled && !(component != null))
            throw new InvalidOperationException("component!=null");
        // to actually enable logging, we just ignore on message()
        return true;
    }

    public override void Dispose()
    {
    }
}