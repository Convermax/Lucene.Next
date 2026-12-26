using System.Globalization;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Encode a character array Float as a <see cref="BytesRef"/>.
/// </summary>
/// <remarks>See <c>Lucene.Analysis.Payloads.PayloadHelper.EncodeFloat(float, byte[], int)</c></remarks>
public class FloatEncoder : AbstractEncoder
{
    public override BytesRef Encode(char[] buffer, int offset, int length)
    {
        // TODO: improve this so that we don't have to new Strings
        float payload = float.Parse(new string(buffer, offset, length), NumberStyles.Float, CultureInfo.InvariantCulture);
        byte[] bytes = PayloadHelper.EncodeFloat(payload);
        BytesRef result = new BytesRef(bytes);
        return result;
    }
}
