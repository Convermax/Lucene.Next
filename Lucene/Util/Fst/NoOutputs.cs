using Lucene.Store;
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

namespace Lucene.Util.Fst;
public sealed class NoOutputs : Outputs<object>
{
    internal static readonly object NO_OUTPUT = new Anonymousobject();
    private sealed class Anonymousobject : object
    {
        // NodeHash calls hashCode for this output; we fix this
        // so we get deterministic hashing.
        public override int GetHashCode()
        {
            return 42;
        }

        public override bool Equals(object other)
        {
            return other == this;
        }
    }

    private static readonly NoOutputs singleton = new NoOutputs();
    private NoOutputs()
    {
    }

    public static NoOutputs GetSingleton()
    {
        return singleton;
    }

    public override object Common(object output1, object output2)
    {
        if (Asserts.Enabled && !(output1 == NO_OUTPUT))
            throw new InvalidOperationException("output1==NO_OUTPUT");
        if (Asserts.Enabled && !(output2 == NO_OUTPUT))
            throw new InvalidOperationException("output2==NO_OUTPUT");
        return NO_OUTPUT;
    }

    public override object Subtract(object output, object inc)
    {
        if (Asserts.Enabled && !(output == NO_OUTPUT))
            throw new InvalidOperationException("output==NO_OUTPUT");
        if (Asserts.Enabled && !(inc == NO_OUTPUT))
            throw new InvalidOperationException("inc==NO_OUTPUT");
        return NO_OUTPUT;
    }

    public override object Add(object prefix, object output)
    {
        if (Asserts.Enabled && !(prefix == NO_OUTPUT))
            throw new InvalidOperationException("got " + prefix);
        if (Asserts.Enabled && !(output == NO_OUTPUT))
            throw new InvalidOperationException("output==NO_OUTPUT");
        return NO_OUTPUT;
    }

    public override object Merge(object first, object second)
    {
        if (Asserts.Enabled && !(first == NO_OUTPUT))
            throw new InvalidOperationException("first==NO_OUTPUT");
        if (Asserts.Enabled && !(second == NO_OUTPUT))
            throw new InvalidOperationException("second==NO_OUTPUT");
        return NO_OUTPUT;
    }

    public override void Write(object prefix, Lucene.Store.DataOutput @out)
    {
    }

    public override object Read(Lucene.Store.DataInput @in)
    {
        // assert false;
        // return null;
        return NO_OUTPUT;
    }

    public override object GetNoOutput()
    {
        return NO_OUTPUT;
    }

    public override string OutputToString(object output)
    {
        return "";
    }

    public override long RamBytesUsed(object output)
    {
        return 0;
    }

    public override string ToString()
    {
        return "NoOutputs";
    }
}