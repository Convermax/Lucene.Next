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
    private static readonly IOException READ_PAST_EOF = new IOException("Read past EOF.");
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
        if (bufferPosition >= bufferLength)
            Refill();
        return buffer[bufferPosition++];
    }

    private void Refill()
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
        if (charsRead == 0)
            throw READ_PAST_EOF;
        else
            bufferLength += charsRead;
    }

    public char BeginToken()
    {
        tokenStart = bufferPosition;
        return ReadChar();
    }

    public void Backup(int amount)
    {
        bufferPosition -= amount;
    }

    public string GetImage()
    {
        return new string(buffer, tokenStart, bufferPosition - tokenStart);
    }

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

    public int GetEndColumn()
    {
        return bufferStart + bufferPosition;
    }

    public int GetEndLine()
    {
        return 1;
    }

    public int GetBeginColumn()
    {
        return bufferStart + tokenStart;
    }

    public int GetBeginLine()
    {
        return 1;
    }
}
