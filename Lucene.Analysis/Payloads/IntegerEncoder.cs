using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// <para>
/// Encode a character array Integer as a <see cref="BytesRef"/>.
/// </para>
/// <para>
/// See <c>Lucene.Analysis.Payloads.PayloadHelper.EncodeInt(int, byte[], int)</c>.
/// </para>
/// </summary>
public class IntegerEncoder : AbstractEncoder
{
    public override BytesRef Encode(char[] buffer, int offset, int length)
    {
        // TODO: improve this so that we don't have to new Strings
        int payload = ArrayUtil.ParseInt(buffer, offset, length);
        byte[] bytes = PayloadHelper.EncodeInt(payload);
        BytesRef result = new BytesRef(bytes);
        return result;
    }
}
