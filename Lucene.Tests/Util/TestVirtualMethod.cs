using Lucene.Tests.Util;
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

namespace Lucene.Util;

public class TestVirtualMethod : LuceneTestCase
{
    private static readonly VirtualMethod<Base> publicTestMethod = new VirtualMethod<Base>(typeof(Base), "publicTest", typeof(string));
    private static readonly VirtualMethod<Base> protectedTestMethod = new VirtualMethod<Base>(typeof(Base), "protectedTest", typeof(int));
    internal class Base
    {
        public virtual void PublicTest(string test)
        {
        }

        protected virtual void ProtectedTest(int test)
        {
        }
    }

    internal class Nested1 : Base
    {
        public override void PublicTest(string test)
        {
        }

        protected override void ProtectedTest(int test)
        {
        }
    }

    internal class Nested2 : Nested1
    {
        protected override void ProtectedTest(int test)
        {
        }
    }

    internal class Nested3 : Nested2
    {
        public override void PublicTest(string test)
        {
        }
    }

    internal class Nested4 : Base
    {
    }

    internal class Nested5 : Nested4
    {
    }

    public virtual void TestGeneral()
    {
        AssertEquals(0, publicTestMethod.GetImplementationDistance(typeof(Base)));
        AssertEquals(1, publicTestMethod.GetImplementationDistance(typeof(Nested1)));
        AssertEquals(1, publicTestMethod.GetImplementationDistance(typeof(Nested2)));
        AssertEquals(3, publicTestMethod.GetImplementationDistance(typeof(Nested3)));
        AssertFalse(publicTestMethod.IsOverriddenAsOf(typeof(Nested4)));
        AssertFalse(publicTestMethod.IsOverriddenAsOf(typeof(Nested5)));
        AssertEquals(0, protectedTestMethod.GetImplementationDistance(typeof(Base)));
        AssertEquals(1, protectedTestMethod.GetImplementationDistance(typeof(Nested1)));
        AssertEquals(2, protectedTestMethod.GetImplementationDistance(typeof(Nested2)));
        AssertEquals(2, protectedTestMethod.GetImplementationDistance(typeof(Nested3)));
        AssertFalse(protectedTestMethod.IsOverriddenAsOf(typeof(Nested4)));
        AssertFalse(protectedTestMethod.IsOverriddenAsOf(typeof(Nested5)));
        AssertTrue(VirtualMethod<Nested3>.CompareImplementationDistance(typeof(Nested3), publicTestMethod, protectedTestMethod) > 0);
        AssertEquals(0, VirtualMethod<Nested5>.CompareImplementationDistance(typeof(Nested5), publicTestMethod, protectedTestMethod));
    }

    public virtual void TestExceptions()
    {
        // Object is not a subclass and can never override publicTest(String)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            publicTestMethod.GetImplementationDistance((Type)(typeof(object)));
        }));
        // Method bogus() does not exist, so IAE should be thrown
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new VirtualMethod<Base>(typeof(Base), "bogus");
        }));
        // Method publicTest(String) is not declared in TestClass2, so IAE should be thrown
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new VirtualMethod<Nested2>(typeof(Nested2), "publicTest", typeof(string));
        }));
        // try to create a second instance of the same baseClass / method combination
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            new VirtualMethod<Base>(typeof(Base), "publicTest", typeof(string));
        }));
    }
}
