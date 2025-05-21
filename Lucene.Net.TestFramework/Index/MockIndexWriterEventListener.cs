using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Tests.Index;
public class MockIndexWriterEventListener : IndexWriterEventListener
{
    private bool beginMergeCalled = false;
    private bool endMergeCalled = false;
    public virtual void BeginMergeOnFullFlush(MergePolicy.MergeSpecification merge)
    {
        beginMergeCalled = true;
    }

    public virtual void EndMergeOnFullFlush(MergePolicy.MergeSpecification merge)
    {
        endMergeCalled = true;
    }

    public virtual bool IsEventsRecorded()
    {
        return beginMergeCalled && endMergeCalled;
    }
}