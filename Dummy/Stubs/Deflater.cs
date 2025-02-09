
using J2N.IO;
using System.IO.Compression;

namespace System;
public class Deflater
{
    private ICSharpCode.SharpZipLib.Zip.Compression.Deflater deflater;
    private int level;
    private bool header;

    public Deflater(int level, bool v)
    {
        deflater = new ICSharpCode.SharpZipLib.Zip.Compression.Deflater(level, v);
        this.level = level;
        this.header = v;

    }

    public int Deflate(byte[] compressed, int totalCount, int v)
    {
        return deflater.Deflate(compressed, totalCount, v);
    }

    public void End()
    {
    }

    public void Finish()
    {
        deflater.Finish();
    }

    public bool Finished()
    {
        return deflater.IsFinished;
    }

    public bool NeedsInput()
    {
        return deflater.IsNeedingInput;
    }

    public void Reset()
    {
        deflater.Reset();
    }

    public void SetDictionary(byte[] buffer, int v, int dictLength)
    {
        deflater.SetDictionary(buffer, v, dictLength);
    }

    public void SetInput(byte[] bytes, int v, int len)
    {
        deflater.SetInput(bytes, v, len);
    }
}