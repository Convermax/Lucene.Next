using System.Text;

namespace Lucene.Support;

public static class StandardCharsets
{
    public static Charset Utf8 { get; } = new Charset(Encoding.UTF8);
    public static Encoding Iso8859_1 => Encoding.Latin1;
    public static Encoding Utf16le => Encoding.Unicode;
}
