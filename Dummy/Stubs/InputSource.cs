using System.IO;

namespace Org.Xml.Sax;
public class InputSource
{
    private string? publicId;
    private string? systemId;
    private Stream? byteStream;
    private string? encoding;
    private TextReader? characterStream;

    public InputSource()
    {
    }

    public InputSource(string systemId)
    {
        this.systemId = systemId;
    }

    public InputSource(Stream byteStream)
    {
        this.byteStream = byteStream;
    }

    public InputSource(TextReader characterStream)
    {
        this.characterStream = characterStream;
    }

    public string? GetSystemId() => systemId;
    public void SetSystemId(string? systemId) => this.systemId = systemId;
    public string? GetPublicId() => publicId;
    public void SetPublicId(string? publicId) => this.publicId = publicId;
    public Stream? GetByteStream() => byteStream;
    public void SetByteStream(Stream? byteStream) => this.byteStream = byteStream;
    public TextReader? GetCharacterStream() => characterStream;
    public void SetCharacterStream(TextReader? characterStream) => this.characterStream = characterStream;
    public string? GetEncoding() => encoding;
    public void SetEncoding(string? encoding) => this.encoding = encoding;
}