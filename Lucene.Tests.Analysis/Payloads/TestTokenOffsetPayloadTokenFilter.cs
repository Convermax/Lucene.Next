using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

public class TestTokenOffsetPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The quick red fox jumped over the lazy brown dogs";
        TokenOffsetPayloadTokenFilter nptf = new TokenOffsetPayloadTokenFilter(WhitespaceMockTokenizer(test));
        int count = 0;
        IPayloadAttribute payloadAtt = nptf.GetAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        IOffsetAttribute offsetAtt = nptf.GetAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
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
