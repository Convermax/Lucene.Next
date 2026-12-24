namespace Lucene.Support;

public class InputSource
{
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
    public Stream? GetByteStream() => byteStream;
    public TextReader? GetCharacterStream() => characterStream;
    public string? GetEncoding() => encoding;
    public void SetEncoding(string? encoding) => this.encoding = encoding;
}
