using System.Globalization;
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

    /// <summary>
    /// The encoding that Java finds by this name. .NET has the old code pages as well, but <see cref="Encoding.GetEncoding(string)"/> finds them only in
    /// programs that register them, and does not know names like ISO8859-2 and cp1251.
    /// </summary>
    public static Encoding ForName(string name)
    {
        if (name.StartsWith("cp", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int page))
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(page) ?? Encoding.GetEncoding(page);
        }
        else if (name.StartsWith("ISO8859-", StringComparison.OrdinalIgnoreCase))
        {
            name = "iso-8859-" + name["ISO8859-".Length..];
        }

        return CodePagesEncodingProvider.Instance.GetEncoding(name) ?? Encoding.GetEncoding(name);
    }

    /// <summary>
    /// The same encoding, which does this with what it cannot write or read.
    /// </summary>
    public static Encoding With(Encoding charset, EncoderFallback unwritable, DecoderFallback unreadable)
    {
        Encoding changed = (Encoding)charset.Clone();
        changed.EncoderFallback = unwritable;
        changed.DecoderFallback = unreadable;
        return changed;
    }
}
