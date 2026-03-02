
using J2N.IO;
using System.Text;

namespace J2N;
public class CharsetDecoder
{
    public object Decode(Special.ByteBuffer byteBuffer)
    {
        throw new NotImplementedException();
    }

    public CharsetDecoder OnMalformedInput(CodingErrorAction rEPORT)
    {
        throw new NotImplementedException();
    }
    public CharsetDecoder OnUnmappableCharacter(CodingErrorAction rEPORT)
    {
        throw new NotImplementedException();
    }

    public Encoding ToEncoding()
    {
        throw new NotImplementedException();
    }
}
public enum CodingErrorAction
{
    REPORT
}