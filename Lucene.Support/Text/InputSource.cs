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

    public string? SystemId
    {
        get => systemId;
        set => this.systemId = value;
    }

    public Stream? ByteStream => byteStream;
    public TextReader? CharacterStream => characterStream;
    public string? Encoding
    {
        get => encoding;
        set => this.encoding = value;
    }
}
