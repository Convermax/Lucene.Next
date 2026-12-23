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
public class MutableValueInt : MutableValue
{
    public int value;
    public override object ToObject()
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        return exists ? value : null;
    }

    public override void Copy(MutableValue source)
    {
        MutableValueInt s = (MutableValueInt)(source);
        value = s.value;
        exists = s.exists;
    }

    public override MutableValue Duplicate()
    {
        MutableValueInt v = new MutableValueInt();
        v.value = this.value;
        v.exists = this.exists;
        return v;
    }

    public override bool EqualsSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        MutableValueInt b = (MutableValueInt)(other);
        return value == b.value && exists == b.exists;
    }

    public override int CompareSameType(object other)
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        MutableValueInt b = (MutableValueInt)(other);
        int ai = value;
        int bi = b.value;
        if (ai < bi)
            return -1;
        else if (ai > bi)
            return 1;
        if (exists == b.exists)
            return 0;
        return exists ? 1 : -1;
    }

    public override int GetHashCode()
    {
        if (Asserts.Enabled && !(exists || 0 == value))
            throw new InvalidOperationException("exists||0==value");
        // TODO: if used in HashMap, it already mixes the value... maybe use a straight value?
        return (value >> 8) + (value >> 16);
    }
}