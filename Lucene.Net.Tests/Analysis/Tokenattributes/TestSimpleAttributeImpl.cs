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

namespace Org.Apache.Lucene.Analysis.Tokenattributes;
public class TestSimpleAttributeImpl : LuceneTestCase
{
    // this checks using reflection API if the defaults are correct
    public virtual void TestAttributes()
    {
        TestUtil.AssertAttributeReflection(new PositionIncrementAttributeImpl(), Collections.SingletonMap(typeof(PositionIncrementAttribute).GetName() + "#positionIncrement", 1));
        TestUtil.AssertAttributeReflection(new PositionLengthAttributeImpl(), Collections.SingletonMap(typeof(PositionLengthAttribute).GetName() + "#positionLength", 1));
        TestUtil.AssertAttributeReflection(new FlagsAttributeImpl(), Collections.SingletonMap(typeof(Org.Apache.Lucene.Analysis.Tokenattributes.FlagsAttribute).GetName() + "#flags", 0));
        TestUtil.AssertAttributeReflection(new TypeAttributeImpl(), Collections.SingletonMap(typeof(TypeAttribute).GetName() + "#type", TypeAttribute.DEFAULT_TYPE));
        TestUtil.AssertAttributeReflection(new PayloadAttributeImpl(), Collections.SingletonMap(typeof(PayloadAttribute).GetName() + "#payload", null));
        TestUtil.AssertAttributeReflection(new KeywordAttributeImpl(), Collections.SingletonMap(typeof(KeywordAttribute).GetName() + "#keyword", false));
        TestUtil.AssertAttributeReflection(new OffsetAttributeImpl(), new AnonymousDictionary());
    }

    private sealed class AnonymousDictionary : Dictionary<string, object>
    {
        AnonymousDictionary()
        {
            Put(typeof(OffsetAttribute).GetName() + "#startOffset", 0);
            Put(typeof(OffsetAttribute).GetName() + "#endOffset", 0);
        }
    }
}