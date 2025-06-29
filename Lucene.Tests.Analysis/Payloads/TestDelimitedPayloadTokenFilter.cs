using Lucene.Analysis;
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
public class TestDelimitedPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestPayloads()
    {
        string test = "The quick|JJ red|JJ fox|NN jumped|VB over the lazy|JJ brown|JJ dogs|NN";
        DelimitedPayloadTokenFilter filter = new DelimitedPayloadTokenFilter(WhitespaceMockTokenizer(test), DelimitedPayloadTokenFilter.DEFAULT_DELIMITER, new IdentityEncoder());
        CharTermAttribute termAtt = filter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PayloadAttribute payAtt = filter.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        filter.Reset();
        AssertTermEquals("The", filter, termAtt, payAtt, null);
        AssertTermEquals("quick", filter, termAtt, payAtt, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("red", filter, termAtt, payAtt, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("fox", filter, termAtt, payAtt, "NN".GetBytes(Encoding.UTF8));
        AssertTermEquals("jumped", filter, termAtt, payAtt, "VB".GetBytes(Encoding.UTF8));
        AssertTermEquals("over", filter, termAtt, payAtt, null);
        AssertTermEquals("the", filter, termAtt, payAtt, null);
        AssertTermEquals("lazy", filter, termAtt, payAtt, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("brown", filter, termAtt, payAtt, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("dogs", filter, termAtt, payAtt, "NN".GetBytes(Encoding.UTF8));
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    public virtual void TestNext()
    {
        string test = "The quick|JJ red|JJ fox|NN jumped|VB over the lazy|JJ brown|JJ dogs|NN";
        DelimitedPayloadTokenFilter filter = new DelimitedPayloadTokenFilter(WhitespaceMockTokenizer(test), DelimitedPayloadTokenFilter.DEFAULT_DELIMITER, new IdentityEncoder());
        filter.Reset();
        AssertTermEquals("The", filter, null);
        AssertTermEquals("quick", filter, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("red", filter, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("fox", filter, "NN".GetBytes(Encoding.UTF8));
        AssertTermEquals("jumped", filter, "VB".GetBytes(Encoding.UTF8));
        AssertTermEquals("over", filter, null);
        AssertTermEquals("the", filter, null);
        AssertTermEquals("lazy", filter, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("brown", filter, "JJ".GetBytes(Encoding.UTF8));
        AssertTermEquals("dogs", filter, "NN".GetBytes(Encoding.UTF8));
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    public virtual void TestFloatEncoding()
    {
        string test = "The quick|1.0 red|2.0 fox|3.5 jumped|0.5 over the lazy|5 brown|99.3 dogs|83.7";
        DelimitedPayloadTokenFilter filter = new DelimitedPayloadTokenFilter(WhitespaceMockTokenizer(test), '|', new FloatEncoder());
        CharTermAttribute termAtt = filter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PayloadAttribute payAtt = filter.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        filter.Reset();
        AssertTermEquals("The", filter, termAtt, payAtt, null);
        AssertTermEquals("quick", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(1.0F));
        AssertTermEquals("red", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(2.0F));
        AssertTermEquals("fox", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(3.5F));
        AssertTermEquals("jumped", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(0.5F));
        AssertTermEquals("over", filter, termAtt, payAtt, null);
        AssertTermEquals("the", filter, termAtt, payAtt, null);
        AssertTermEquals("lazy", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(5.0F));
        AssertTermEquals("brown", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(99.3F));
        AssertTermEquals("dogs", filter, termAtt, payAtt, PayloadHelper.EncodeFloat(83.7F));
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    public virtual void TestIntEncoding()
    {
        string test = "The quick|1 red|2 fox|3 jumped over the lazy|5 brown|99 dogs|83";
        DelimitedPayloadTokenFilter filter = new DelimitedPayloadTokenFilter(WhitespaceMockTokenizer(test), '|', new IntegerEncoder());
        CharTermAttribute termAtt = filter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PayloadAttribute payAtt = filter.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        filter.Reset();
        AssertTermEquals("The", filter, termAtt, payAtt, null);
        AssertTermEquals("quick", filter, termAtt, payAtt, PayloadHelper.EncodeInt(1));
        AssertTermEquals("red", filter, termAtt, payAtt, PayloadHelper.EncodeInt(2));
        AssertTermEquals("fox", filter, termAtt, payAtt, PayloadHelper.EncodeInt(3));
        AssertTermEquals("jumped", filter, termAtt, payAtt, null);
        AssertTermEquals("over", filter, termAtt, payAtt, null);
        AssertTermEquals("the", filter, termAtt, payAtt, null);
        AssertTermEquals("lazy", filter, termAtt, payAtt, PayloadHelper.EncodeInt(5));
        AssertTermEquals("brown", filter, termAtt, payAtt, PayloadHelper.EncodeInt(99));
        AssertTermEquals("dogs", filter, termAtt, payAtt, PayloadHelper.EncodeInt(83));
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, byte[] expectPay)
    {
        CharTermAttribute termAtt = stream.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PayloadAttribute payloadAtt = stream.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        BytesRef payload = payloadAtt.GetPayload();
        if (payload != null)
        {
            AssertTrue(payload.length + " does not equal: " + expectPay.Length, payload.length == expectPay.Length);
            for (int i = 0; i < expectPay.Length; i++)
            {
                AssertTrue(expectPay[i] + " does not equal: " + payload.bytes[i + payload.offset], expectPay[i] == payload.bytes[i + payload.offset]);
            }
        }
        else
        {
            AssertTrue("expectPay is not null and it should be", expectPay == null);
        }
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, CharTermAttribute termAtt, PayloadAttribute payAtt, byte[] expectPay)
    {
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        BytesRef payload = payAtt.GetPayload();
        if (payload != null)
        {
            AssertTrue(payload.length + " does not equal: " + expectPay.Length, payload.length == expectPay.Length);
            for (int i = 0; i < expectPay.Length; i++)
            {
                AssertTrue(expectPay[i] + " does not equal: " + payload.bytes[i + payload.offset], expectPay[i] == payload.bytes[i + payload.offset]);
            }
        }
        else
        {
            AssertTrue("expectPay is not null and it should be", expectPay == null);
        }
    }
}