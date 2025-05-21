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
public sealed class MockFixedLengthPayloadFilter : TokenFilter
{
    private readonly PayloadAttribute payloadAtt = AddAttribute(typeof(PayloadAttribute));
    private readonly Random random;
    private readonly byte[] bytes;
    private readonly BytesRef payload;
    public MockFixedLengthPayloadFilter(Random random, TokenStream @in, int length) : base(@in)
    {
        if (length < 0)
        {
            throw new ArgumentException("length must be >= 0");
        }

        this.random = random;
        this.bytes = new byte[length];
        this.payload = new BytesRef(bytes);
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            random.NextBytes(bytes);
            payloadAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}