using System.IO;

namespace System;

public class PrintWriter : IDisposable
{
    private readonly TextWriter writer;

    public PrintWriter(TextWriter writer)
    {
        this.writer = writer;
    }

    public PrintWriter(Stream stream)
    {
        this.writer = new StreamWriter(stream);
    }

    public void Print(string? s) => writer.Write(s);

    public void Println(string? s = null) => writer.WriteLine(s);

    public void Flush() => writer.Flush();

    public void Dispose() => writer.Dispose();
}
