using Lucene.Index;
using static Lucene.Misc.IndexMergeTool;
using Lucene.Tests.Util;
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

namespace Lucene.Misc;
public class TestIndexMergeTool : LuceneTestCase
{
    public virtual void TestNoParameters()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Options.Parse(new string[] { });
        }));
    }

    public virtual void TestOneParameter()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Options.Parse(new string[] { "target" });
        }));
    }

    public virtual void TestTwoParameters()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Options.Parse(new string[] { "target", "source1" });
        }));
    }

    public virtual void TestThreeParameters()
    {
        Options options = Options.Parse(new string[] { "target", "source1", "source2" });
        AssertEquals("target", options.mergedIndexPath);
        AssertArrayEquals(new string[] { "source1", "source2" }, options.indexPaths);
    }

    public virtual void TestVerboseOption()
    {
        Options options = Options.Parse(new string[] { "-verbose", "target", "source1", "source2" });
        AssertEquals(typeof(PrintStreamInfoStream), options.config.GetInfoStream().GetType());
    }

    public virtual void TestMergePolicyOption()
    {
        Options options = Options.Parse(new string[] { "-merge-policy", typeof(LogDocMergePolicy).GetName(), "target", "source1", "source2" });
        AssertEquals(typeof(LogDocMergePolicy), options.config.GetMergePolicy().GetType());
    }

    public virtual void TestMaxSegmentsOption()
    {
        Options options = Options.Parse(new string[] { "-max-segments", "42", "target", "source1", "source2" });
        AssertEquals(42, options.maxSegments);
    }
}