using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util;
public class TestNamedSPILoader : LuceneTestCase
{
    public virtual void TestLookup()
    {
        string currentName = TestUtil.GetDefaultCodec().GetName();
        Codec codec = Codec.ForName(currentName);
        AssertEquals(currentName, codec.GetName());
    }

    // we want an exception if it's not found.
    public virtual void TestBogusLookup()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            Codec.ForName("dskfdskfsdfksdfdsf");
        }));
    }

    public virtual void TestAvailableServices()
    {
        HashSet<string> codecs = Codec.AvailableCodecs();
        AssertTrue(codecs.Contains(TestUtil.GetDefaultCodec().GetName()));
    }
}