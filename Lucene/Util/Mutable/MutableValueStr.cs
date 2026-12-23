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
public class MutableValueStr : MutableValue
{
    public BytesRefBuilder value = new BytesRefBuilder();
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        return exists ? value.Get().Utf8ToString() : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueStr s = (MutableValueStr)(source);
        exists = s.exists;
        value.CopyBytes(s.value);
    }

    public override MutableValue Duplicate()
    {
        MutableValueStr v = new MutableValueStr();
        v.value.CopyBytes(value);
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        MutableValueStr b = (MutableValueStr)(other);
        return value.Get().Equals(b.value.Get()) && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        MutableValueStr b = (MutableValueStr)(other);
        int c = value.Get().CompareTo(b.value.Get());
        if (c != 0)
            return c;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0 == value.Length()))
            throw new InvalidOperationException("exists||0==value.Length()");
        return value.Get().GetHashCode();
    }
}