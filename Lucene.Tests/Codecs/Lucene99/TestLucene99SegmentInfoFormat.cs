using Lucene.Codecs;
using Lucene.Tests.Index;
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

namespace Lucene.Codecs.Lucene99;
public class TestLucene99SegmentInfoFormat : BaseSegmentInfoFormatTestCase
{
    public TestLucene99SegmentInfoFormat(ITestOutputHelper? helper) : base(helper)
    {
    }
    protected override Lucene.Util.Version[] GetVersions()
    {
        return new Lucene.Util.Version[]
        {
            Util.Version.LATEST
        };
    }

    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }
}