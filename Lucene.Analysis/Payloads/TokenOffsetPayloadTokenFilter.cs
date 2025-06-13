using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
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

namespace Lucene.Analysis.Payloads;
public class TokenOffsetPayloadTokenFilter : TokenFilter
{
    private readonly OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
    private readonly PayloadAttribute payAtt = AddAttribute(typeof(PayloadAttribute));
    public TokenOffsetPayloadTokenFilter(TokenStream input) : base(input)
    {
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            byte[] data = new byte[8];
            PayloadHelper.EncodeInt(offsetAtt.StartOffset(), data, 0);
            PayloadHelper.EncodeInt(offsetAtt.EndOffset(), data, 4);
            BytesRef payload = new BytesRef(data);
            payAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}