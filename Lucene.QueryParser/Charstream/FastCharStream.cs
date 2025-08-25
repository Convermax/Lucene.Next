using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Charstream;
public sealed class FastCharStream : CharStream
{
    // See SOLR-11314
    private static readonly System.IO.IOException READ_PAST_EOF = new System.IO.IOException("Read past EOF.");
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
    internal System.IO.TextReader input;
    /// <summary>
    /// Constructs from a Reader.
    /// </summary>
    public FastCharStream(System.IO.TextReader r)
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
        if (charsRead == -1)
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
        return new string (buffer, tokenStart, bufferPosition - tokenStart);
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
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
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