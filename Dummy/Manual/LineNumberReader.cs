using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class LineNumberReader: TextReader, IDisposable
{
    private TextReader streamReader;
    int lineNumber = 0;

    public LineNumberReader(TextReader streamReader)
    {
        this.streamReader = streamReader;
    }

    public int GetLineNumber()
    {
        return lineNumber;
    }

    public override int Read()
    {
        var ch = streamReader.Read();
        if (ch == '\r')
            return streamReader.Read();

        return ch;
    }


    protected override void Dispose(bool disposing)
    {
        streamReader.Dispose();
    }

    public override string? ReadLine()
    {
        var line = base.ReadLine();
        lineNumber++;
        return line;
    }

    private int markedLineNumber;

    public void Mark(int readAheadLimit)
    {
        if (streamReader is not MarkableReader)
            streamReader = new MarkableReader(streamReader);

        ((MarkableReader)streamReader).Mark();
        markedLineNumber = lineNumber;
    }

    public void Reset()
    {
        if (streamReader is not MarkableReader markable || !markable.Reset())
            throw new IOException("Stream not marked");

        lineNumber = markedLineNumber;
    }

    private sealed class MarkableReader : TextReader
    {
        private readonly TextReader source;
        private readonly List<int> buffer = new List<int>();
        private int position;
        private bool marked;

        public MarkableReader(TextReader source)
        {
            this.source = source;
        }

        public void Mark()
        {
            buffer.RemoveRange(0, position);
            position = 0;
            marked = true;
        }

        public bool Reset()
        {
            position = 0;
            return marked;
        }

        public override int Read()
        {
            if (position < buffer.Count)
                return buffer[position++];

            var ch = source.Read();
            if (marked && ch >= 0)
            {
                buffer.Add(ch);
                position++;
            }

            return ch;
        }

        protected override void Dispose(bool disposing)
        {
            source.Dispose();
        }
    }
}
