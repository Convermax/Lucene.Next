using System.Text;

namespace Lucene.Support;

public static class StandardCharsets
{
    public static Charset UTF_8 { get; } = new Charset(Encoding.UTF8);
    public static Encoding ISO_8859_1 => Encoding.Latin1;
    public static Encoding UTF_16LE => Encoding.Unicode;
}
