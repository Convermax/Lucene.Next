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
}
