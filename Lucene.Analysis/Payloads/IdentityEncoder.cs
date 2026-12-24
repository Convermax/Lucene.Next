using System.Text;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Does nothing other than convert the char array to a byte array using the specified encoding.
/// </summary>
public class IdentityEncoder : AbstractEncoder
{
    protected Encoding charset = Encoding.UTF8;
    public IdentityEncoder()
    {
    }

    public IdentityEncoder(Encoding charset)
    {
        this.charset = charset;
    }

    public override BytesRef Encode(char[] buffer, int offset, int length)
    {
        ByteBuffer bb = ByteBuffer.Wrap(charset.GetBytes(buffer, offset, length));
        if (bb.HasArray)
        {
            return new BytesRef(bb.Array, bb.ArrayOffset + bb.Position, bb.Remaining);
        }
        else
        {
            // normally it should always have an array, but who knows?
            byte[] b = new byte[bb.Remaining];
            bb.Get(b);
            return new BytesRef(b);
        }
    }
}
