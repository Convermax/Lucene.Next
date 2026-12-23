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

namespace Lucene.Util.Mutable;
public class TestMutableValues : LuceneTestCase
{
    public virtual void TestStr()
    {
        MutableValueStr xxx = new MutableValueStr();
        if (Asserts.Enabled && !(xxx.value.Get().Equals(new BytesRef())))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !(xxx.exists))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueStr yyy = new MutableValueStr();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        AssertEquality(xxx, yyy);
        xxx.value.Clear();
        xxx.value.CopyChars(CharBuffer.Wrap("zzz"));
        xxx.exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.value.Clear();
        yyy.value.CopyChars(CharBuffer.Wrap("aaa"));
        yyy.exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        // but leave bytes alone
        xxx.value.Clear();
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        // but leave bytes alone
        yyy.value.Clear();
        AssertEquality(xxx, yyy);
    }

    public virtual void TestDouble()
    {
        MutableValueDouble xxx = new MutableValueDouble();
        if (Asserts.Enabled && !(xxx.value == 0.0D))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !(xxx.exists))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueDouble yyy = new MutableValueDouble();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        AssertEquality(xxx, yyy);
        xxx.value = 42.0D;
        xxx.exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.value = -99.0D;
        yyy.exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
    }

    public virtual void TestInt()
    {
        MutableValueInt xxx = new MutableValueInt();
        if (Asserts.Enabled && !(xxx.value == 0))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !(xxx.exists))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueInt yyy = new MutableValueInt();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        AssertEquality(xxx, yyy);
        xxx.value = 42;
        xxx.exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.value = -99;
        yyy.exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
    }

    public virtual void TestFloat()
    {
        MutableValueFloat xxx = new MutableValueFloat();
        if (Asserts.Enabled && !(xxx.value == 0.0F))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !(xxx.exists))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueFloat yyy = new MutableValueFloat();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        AssertEquality(xxx, yyy);
        xxx.value = 42.0F;
        xxx.exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.value = -99.0F;
        yyy.exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
    }

    public virtual void TestLong()
    {
        MutableValueLong xxx = new MutableValueLong();
        if (Asserts.Enabled && !(xxx.value == 0L))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !(xxx.exists))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueLong yyy = new MutableValueLong();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        AssertEquality(xxx, yyy);
        xxx.value = 42L;
        xxx.exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.value = -99L;
        yyy.exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
    }

    public virtual void TestBool()
    {
        MutableValueBool xxx = new MutableValueBool();
        if (Asserts.Enabled && !(xxx.value == false))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !(xxx.exists))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueBool yyy = new MutableValueBool();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.exists = false;
        AssertEquality(xxx, yyy);
        xxx.value = true;
        xxx.exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.value = false;
        yyy.exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
    }

    private void AssertSanity(MutableValue x)
    {
        AssertEquality(x, x);
        MutableValue y = x.Duplicate();
        AssertEquality(x, y);
    }

    private void AssertEquality(MutableValue x, MutableValue y)
    {
        AssertEquals(x.GetHashCode(), y.GetHashCode());
        AssertEquals(x, y);
        AssertEquals(y, x);
        AssertTrue(x.EqualsSameType(y));
        AssertTrue(y.EqualsSameType(x));
        AssertEquals(0, x.CompareTo(y));
        AssertEquals(0, y.CompareTo(x));
        AssertEquals(0, x.CompareSameType(y));
        AssertEquals(0, y.CompareSameType(x));
    }

    private void AssertInEquality(MutableValue x, MutableValue y)
    {
        AssertFalse(x.Equals(y));
        AssertFalse(y.Equals(x));
        AssertFalse(x.EqualsSameType(y));
        AssertFalse(y.EqualsSameType(x));
        AssertFalse(0 == x.CompareTo(y));
        AssertFalse(0 == y.CompareTo(x));
    }
}