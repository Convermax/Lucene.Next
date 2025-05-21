using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestBytesRefAttImpl : LuceneTestCase
{
    public virtual void TestCopyTo()
    {
        BytesTermAttributeImpl t = new BytesTermAttributeImpl();
        BytesTermAttributeImpl copy = AssertCopyIsEqual(t);
        // first do empty
        AssertEquals(t.GetBytesRef(), copy.GetBytesRef());
        AssertNull(copy.GetBytesRef());
        // now after setting it
        t.SetBytesRef(new BytesRef("hello"));
        copy = AssertCopyIsEqual(t);
        AssertEquals(t.GetBytesRef(), copy.GetBytesRef());
        AssertNotSame(t.GetBytesRef(), copy.GetBytesRef());
    }

    public static T AssertCopyIsEqual<T>(T att)
        where T : AttributeImpl
    {
        T copy = (T)(att.GetType().GetConstructor().NewInstance());
        att.CopyTo(copy);
        AssertEquals("Copied instance must be equal", att, copy);
        AssertEquals("Copied instance's hashcode must be equal", att.GetHashCode(), copy.GetHashCode());
        return copy;
    }

    public virtual void TestLucene9856()
    {
        AssertTrue("BytesTermAttributeImpl must explicitly declare to implement TermToBytesRefAttribute", DummyArrays.AsList(typeof(BytesTermAttributeImpl).GetInterfaces()).Contains(typeof(TermToBytesRefAttribute)));
    }
}