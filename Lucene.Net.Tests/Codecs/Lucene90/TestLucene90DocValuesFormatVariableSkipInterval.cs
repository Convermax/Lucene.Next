using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Tests.Index;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90DocValuesFormatVariableSkipInterval : BaseDocValuesFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(Random().NextInt(2, 1024)));
    }

    public virtual void TestSkipIndexIntervalSize()
    {
        ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new Lucene90DocValuesFormat(Random().NextInt(int.MinValue, 2))));
        AssertTrue(ex.GetMessage().Contains("skipIndexIntervalSize must be > 1"));
    }
}