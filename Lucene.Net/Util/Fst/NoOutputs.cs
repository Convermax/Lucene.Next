using Org.Apache.Lucene.Store;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Fst;
public sealed class NoOutputs : Outputs<object>
{
    internal static readonly object NO_OUTPUT = new Anonymousobject();
    private sealed class Anonymousobject : object
    {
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
        return NO_OUTPUT;
    }

    public override object Subtract(object output, object inc)
    {
        return NO_OUTPUT;
    }

    public override object Add(object prefix, object output)
    {
        return NO_OUTPUT;
    }

    public override object Merge(object first, object second)
    {
        return NO_OUTPUT;
    }

    public override void Write(object prefix, Org.Apache.Lucene.Store.DataOutput @out)
    {
    }

    public override object Read(Org.Apache.Lucene.Store.DataInput @in)
    {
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