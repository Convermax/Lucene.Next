using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Util;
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
public sealed class SimplePayloadFilter : TokenFilter
{
    internal int pos;
    internal readonly PayloadAttribute payloadAttr;
    internal readonly CharTermAttribute termAttr;
    public SimplePayloadFilter(TokenStream input) : base(input)
    {
        pos = 0;
        payloadAttr = input.AddAttribute(typeof(PayloadAttribute));
        termAttr = input.AddAttribute(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            payloadAttr.SetPayload(new BytesRef(("pos: " + pos).GetBytes(StandardCharsets.UTF_8)));
            pos++;
            return true;
        }
        else
        {
            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        pos = 0;
    }
}