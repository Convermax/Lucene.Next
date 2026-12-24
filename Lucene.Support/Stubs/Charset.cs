using System.Text;

namespace Lucene.Support;

public class Charset
{
    private Encoding uTF8;
    internal Encoding Encoding => uTF8;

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
        var name = uTF8.WebName;
        return name.StartsWith("windows-", StringComparison.Ordinal) ? name : name.ToUpperInvariant();
    }
}
