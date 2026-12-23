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
public class MutableValueDouble : MutableValue
{
    public double value = 0.0D;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueDouble s = (MutableValueDouble)(source);
        value = s.value;
        exists = s.exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueDouble v = new MutableValueDouble();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        MutableValueDouble b = (MutableValueDouble)(other);
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        MutableValueDouble b = (MutableValueDouble)(other);
        int c = DoubleUtils.Compare(value, b.value);
        if (c != 0)
            return c;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0.0D == value))
            throw new InvalidOperationException("exists||0.0D==value");
        long x = DoubleUtils.DoubleToInt64Bits(value);
        return (int)(x) + (int)((x >>> 32));
    }
}