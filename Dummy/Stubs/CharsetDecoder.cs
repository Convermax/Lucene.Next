
namespace System;
public class CharsetDecoder
{
    public CharsetDecoder OnMalformedInput(CodingErrorAction rEPORT)
    {
        throw new NotImplementedException();
    }
    public CharsetDecoder OnUnmappableCharacter(CodingErrorAction rEPORT)
    {
        throw new NotImplementedException();
    }
}
public enum CodingErrorAction
{
    REPORT
}