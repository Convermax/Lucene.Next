using Org.Apache.Lucene.Analysis;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public sealed class CrankyTokenFilter : TokenFilter
{
    internal readonly Random random;
    internal int thingToDo;
    /// <summary>
    /// Creates a new CrankyTokenFilter
    /// </summary>
    public CrankyTokenFilter(TokenStream input, Random random) : base(input)
    {
        this.random = random;
    }

    public override bool IncrementToken()
    {
        if (thingToDo == 0 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.incrementToken()");
        }

        return input.IncrementToken();
    }

    public override void End()
    {
        base.End();
        if (thingToDo == 1 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.end()");
        }
    }

    public override void Reset()
    {
        base.Reset();
        thingToDo = random.NextInt(100);
        if (thingToDo == 2 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.reset()");
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        if (thingToDo == 3 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.close()");
        }
    }
}