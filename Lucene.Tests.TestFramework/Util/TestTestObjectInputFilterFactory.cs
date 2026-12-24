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

[SuppressForbidden(reason: "tests the forbidden code")]
public sealed class TestTestObjectInputFilterFactory : LuceneTestCase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        AssumeTrue("Only works when TestObjectInputFilterFactory is installed in JVM", GetSerialFilterFactory() is TestObjectInputFilterFactory);
    }

    private System.IO.Stream OpenStream()
    {
        var @out = new System.IO.MemoryStream();
        using (var stream = new ObjectOutputStream(@out))
        {
            stream.WriteObject(new Dictionary());
        }

        return new System.IO.MemoryStream(@out.ToByteArray());
    }

    public void TestDeserializationWithoutFilter()
    {
        using (var stream = new ObjectInputStream(OpenStream()))
        {
            // no filter set!
            var ex = AssertThrows(typeof(InvalidClassException), (() => stream.ReadObject()));
            AssertTrue(ex.GetMessage().Contains("REJECTED"));
        }
    }

    public void TestDeserializationWithAllowFilter()
    {
        using (var stream = new ObjectInputStream(OpenStream()))
        {
            stream.SetObjectInputFilter(CreateFilter("java.util.HashMap;!*"));
            stream.ReadObject();
        }
    }

    public void TestDeserializationWithDenyFilter()
    {
        using (var stream = new ObjectInputStream(OpenStream()))
        {
            stream.SetObjectInputFilter(CreateFilter("!*"));
            var ex = AssertThrows(typeof(InvalidClassException), (() => stream.ReadObject()));
            AssertTrue(ex.GetMessage().Contains("REJECTED"));
        }
    }

    public void TestBadCodeJustSettingNullFilter()
    {
        using (var stream = new ObjectInputStream(OpenStream()))
        {
            AssertThrows(typeof(InvalidOperationException), (() => stream.SetObjectInputFilter(null)));
        }
    }
}
