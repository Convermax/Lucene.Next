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
public sealed class MockVariableLengthPayloadFilter : TokenFilter
{
    private static readonly int MAXLENGTH = 129;
    private readonly PayloadAttribute payloadAtt = AddAttribute(typeof(PayloadAttribute));
    private readonly Random random;
    private readonly byte[] bytes = new byte[MAXLENGTH];
    private readonly BytesRef payload;
    public MockVariableLengthPayloadFilter(Random random, TokenStream @in) : base(@in)
    {
        this.random = random;
        this.payload = new BytesRef(bytes);
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            random.NextBytes(bytes);
            payload.length = random.NextInt(MAXLENGTH);
            payloadAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}