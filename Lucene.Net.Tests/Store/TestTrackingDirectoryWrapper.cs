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

namespace Org.Apache.Lucene.Store;
public class TestTrackingDirectoryWrapper : BaseDirectoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return new TrackingDirectoryWrapper(new ByteBuffersDirectory());
    }

    public virtual void TestTrackEmpty()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        AssertEquals(Collections.EmptySet(), dir.GetCreatedFiles());
    }

    public virtual void TestTrackCreate()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        dir.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), dir.GetCreatedFiles());
    }

    public virtual void TestTrackDelete()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        dir.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), dir.GetCreatedFiles());
        dir.DeleteFile("foo");
        AssertEquals(Collections.EmptySet(), dir.GetCreatedFiles());
    }

    public virtual void TestTrackRename()
    {
        TrackingDirectoryWrapper dir = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        dir.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), dir.GetCreatedFiles());
        dir.Rename("foo", "bar");
        AssertEquals(AsSet("bar"), dir.GetCreatedFiles());
    }

    public virtual void TestTrackCopyFrom()
    {
        TrackingDirectoryWrapper source = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        TrackingDirectoryWrapper dest = new TrackingDirectoryWrapper(new ByteBuffersDirectory());
        source.CreateOutput("foo", NewIOContext(Random())).Dispose();
        AssertEquals(AsSet("foo"), source.GetCreatedFiles());
        dest.CopyFrom(source, "foo", "bar", NewIOContext(Random()));
        AssertEquals(AsSet("bar"), dest.GetCreatedFiles());
        AssertEquals(AsSet("foo"), source.GetCreatedFiles());
    }
}