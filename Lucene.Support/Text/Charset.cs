using System.Text;

namespace Lucene.Support;

public class Charset
{
    internal Encoding Encoding { get; }

    public Charset(Encoding encoding)
    {
        Encoding = encoding;
    }

    public string Name
    {
        get
        {
            var name = Encoding.WebName;
            return name.StartsWith("windows-", StringComparison.Ordinal) ? name : name.ToUpperInvariant();
        }
    }

    public override string ToString() => Name;
}
