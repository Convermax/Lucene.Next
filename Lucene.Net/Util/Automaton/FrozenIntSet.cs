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

namespace Org.Apache.Lucene.Util.Automaton;
internal sealed class FrozenIntSet : IntSet
{
    internal readonly int[] values;
    internal readonly int state;
    internal readonly long hashCode;
    internal FrozenIntSet(int[] values, long hashCode, int state)
    {
        this.values = values;
        this.state = state;
        this.hashCode = hashCode;
    }

    internal override int[] GetArray()
    {
        return values;
    }

    internal override int Size()
    {
        return values.Length;
    }

    internal override long LongHashCode()
    {
        return hashCode;
    }

    public override string ToString()
    {
        return DummyArrays.ToString(values);
    }
}