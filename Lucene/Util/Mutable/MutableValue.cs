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
public abstract class MutableValue : IComparable<MutableValue>
{
    public bool exists = true;
    public abstract void Copy(MutableValue source);
    public abstract MutableValue Duplicate();
    public abstract bool EqualsSameType(object other);
    public abstract int CompareSameType(object other);
    public abstract object ToObject();
    public virtual bool Exists()
    {
        return exists;
    }

    public virtual int CompareTo(MutableValue other)
    {
        Type c1 = this.GetType();
        Type c2 = other.GetType();
        if (c1 != c2)
        {
            int c = c1.GetHashCode() - c2.GetHashCode();
            if (c == 0)
            {
                c = string.CompareOrdinal(c1.GetCanonicalName(), c2.GetCanonicalName());
            }

            return c;
        }

        return CompareSameType(other);
    }

    public override bool Equals(object other)
    {
        return (GetType() == other.GetType()) && this.EqualsSameType(other);
    }

    public abstract override int GetHashCode();
    public override string ToString()
    {
        return Exists() ? ToObject().ToString() : "(null)";
    }
}