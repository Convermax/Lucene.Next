using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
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
public class TestTokenOffsetPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The quick red fox jumped over the lazy brown dogs";
        TokenOffsetPayloadTokenFilter nptf = new TokenOffsetPayloadTokenFilter(WhitespaceMockTokenizer(test));
        int count = 0;
        PayloadAttribute payloadAtt = nptf.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        OffsetAttribute offsetAtt = nptf.GetAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        nptf.Reset();
        while (nptf.IncrementToken())
        {
            BytesRef pay = payloadAtt.GetPayload();
            AssertTrue("pay is null and it shouldn't be", pay != null);
            byte[] data = pay.bytes;
            int start = PayloadHelper.DecodeInt(data, 0);
            AssertTrue(start + " does not equal: " + offsetAtt.StartOffset(), start == offsetAtt.StartOffset());
            int end = PayloadHelper.DecodeInt(data, 4);
            AssertTrue(end + " does not equal: " + offsetAtt.EndOffset(), end == offsetAtt.EndOffset());
            count++;
        }

        AssertTrue(count + " does not equal: " + 10, count == 10);
    }
}