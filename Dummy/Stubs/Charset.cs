
using System.Text;

namespace System;
public class Charset
{
    private Encoding uTF8;

    public Charset(Encoding uTF8)
    {
        this.uTF8 = uTF8;
    }

    public CharsetDecoder NewDecoder()
    {
        throw new NotImplementedException();
    }

    public string Name()
    {
        throw new NotImplementedException();
    }
}
