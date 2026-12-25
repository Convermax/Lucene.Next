using Lucene.Tests.Util;

namespace Lucene.Util.Mutable;

public class TestMutableValues : LuceneTestCase
{
    public virtual void TestStr()
    {
        MutableValueStr xxx = new MutableValueStr();
        if (Asserts.Enabled && !xxx.Value.Get().Equals(new BytesRef()))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !xxx.Exists)
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueStr yyy = new MutableValueStr();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        AssertEquality(xxx, yyy);
        xxx.Value.Clear();
        xxx.Value.CopyChars(CharBuffer.Wrap("zzz"));
        xxx.Exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Value.Clear();
        yyy.Value.CopyChars(CharBuffer.Wrap("aaa"));
        yyy.Exists = true;
        AssertSanity(yyy);
        AssertInEquality(xxx, yyy);
        AssertTrue(0 < xxx.CompareTo(yyy));
        AssertTrue(yyy.CompareTo(xxx) < 0);
        xxx.Copy(yyy);
        AssertSanity(xxx);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        // but leave bytes alone
        xxx.Value.Clear();
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        // but leave bytes alone
        yyy.Value.Clear();
        AssertEquality(xxx, yyy);
    }

    public virtual void TestDouble()
    {
        MutableValueDouble xxx = new MutableValueDouble();
        if (Asserts.Enabled && !(xxx.Value == 0.0D))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !xxx.Exists)
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueDouble yyy = new MutableValueDouble();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        AssertEquality(xxx, yyy);
        xxx.Value = 42.0D;
        xxx.Exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Value = -99.0D;
        yyy.Exists = true;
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
        if (Asserts.Enabled && !(xxx.Value == 0))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !xxx.Exists)
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueInt yyy = new MutableValueInt();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        AssertEquality(xxx, yyy);
        xxx.Value = 42;
        xxx.Exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Value = -99;
        yyy.Exists = true;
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
        if (Asserts.Enabled && !(xxx.Value == 0.0F))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !xxx.Exists)
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueFloat yyy = new MutableValueFloat();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        AssertEquality(xxx, yyy);
        xxx.Value = 42.0F;
        xxx.Exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Value = -99.0F;
        yyy.Exists = true;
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
        if (Asserts.Enabled && !(xxx.Value == 0L))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !xxx.Exists)
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueLong yyy = new MutableValueLong();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        AssertEquality(xxx, yyy);
        xxx.Value = 42L;
        xxx.Exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Value = -99L;
        yyy.Exists = true;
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
        if (Asserts.Enabled && !(xxx.Value == false))
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        if (Asserts.Enabled && !xxx.Exists)
            throw new InvalidOperationException("defaults have changed, test utility may not longer be as high");
        AssertSanity(xxx);
        MutableValueBool yyy = new MutableValueBool();
        AssertSanity(yyy);
        AssertEquality(xxx, yyy);
        xxx.Exists = false;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Exists = false;
        AssertEquality(xxx, yyy);
        xxx.Value = true;
        xxx.Exists = true;
        AssertSanity(xxx);
        AssertInEquality(xxx, yyy);
        yyy.Value = false;
        yyy.Exists = true;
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
