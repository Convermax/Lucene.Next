namespace Lucene.QueryParsers.CharStreams;

/// <summary>
/// <para>
/// An efficient implementation of JavaCC's CharStream interface.
/// </para>
/// <para>
/// Note that this does not do line-number counting, but instead keeps track of the character
/// position of the token in the input, as required by Lucene's <c>Lucene.Analysis.TokenAttributes.OffsetAttribute</c> API.
/// </para>
/// </summary>
public sealed class FastCharStream : ICharStream
{
    // See SOLR-11314
    private static readonly IOException ReadPastEof = new IOException("Read past EOF.");
    internal char[] buffer = null;
    // end of valid chars
    internal int bufferLength = 0;
    // next char to read
    internal int bufferPosition = 0;
    // offset in buffer
    internal int tokenStart = 0;
    // position in file of buffer
    internal int bufferStart = 0;
    // source of chars
    internal TextReader input;
    /// <summary>
    /// Constructs from a Reader.
    /// </summary>
    public FastCharStream(TextReader r)
    {
        input = r;
    }

    public char ReadChar()
    {
        return TryReadChar(out char next) ? next : throw ReadPastEof;
    }

    public bool TryReadChar(out char next)
    {
        if (bufferPosition >= bufferLength && Refill() == false)
        {
            next = default;
            return false;
        }

        next = buffer[bufferPosition++];
        return true;
    }

    // False at the end of the input
    private bool Refill()
    {
        int newPosition = bufferLength - tokenStart;
        if (tokenStart == 0)
        {
            // token won't fit in buffer
            if (buffer == null)
            {
                // first time: alloc buffer
                buffer = new char[2048];
            }
            else if (bufferLength == buffer.Length)
            {
                // grow buffer
                char[] newBuffer = new char[buffer.Length * 2];
                Array.Copy(buffer, 0, newBuffer, 0, bufferLength);
                buffer = newBuffer;
            }
        }
        else
        {
            // shift token to front
            Array.Copy(buffer, tokenStart, buffer, 0, newPosition);
        }

        // update state
        bufferLength = newPosition;
        bufferPosition = newPosition;
        bufferStart += tokenStart;
        tokenStart = 0;
        // fill space in buffer
        int charsRead = input.Read(buffer, newPosition, buffer.Length - newPosition);
        bufferLength += charsRead;
        return charsRead > 0;
    }

    public char BeginToken()
    {
        tokenStart = bufferPosition;
        return ReadChar();
    }

    public bool TryBeginToken(out char next)
    {
        tokenStart = bufferPosition;
        return TryReadChar(out next);
    }

    public void Backup(int amount)
    {
        bufferPosition -= amount;
    }

    public string Image => new string(buffer, tokenStart, bufferPosition - tokenStart);

    public char[] GetSuffix(int len)
    {
        char[] value = new char[len];
        Array.Copy(buffer, bufferPosition - len, value, 0, len);
        return value;
    }

    public void Done()
    {
        try
        {
            input.Dispose();
        }
        catch (IOException e)
        {
            throw new IOException(nameof(IOException), e);
        }
    }

    public int EndColumn => bufferStart + bufferPosition;

    public int EndLine => 1;

    public int BeginColumn => bufferStart + tokenStart;

    public int BeginLine => 1;
}
