
using ICSharpCode.SharpZipLib.Zip.Compression;
using System.Reflection.Emit;

namespace System;
public class Inflater
{
    private ICSharpCode.SharpZipLib.Zip.Compression.Inflater inflater;

    public Inflater(bool v)
    {
        inflater = new ICSharpCode.SharpZipLib.Zip.Compression.Inflater(v);
    }

    public void End()
    {
    }

    public bool Finished()
    {
        return inflater.IsFinished;
    }

    public int Inflate(byte[] bytes, int length, int originalLength)
    {
        return inflater.Inflate(bytes, length, originalLength);
    }

    public bool NeedsDictionary()
    {
        return inflater.IsNeedingDictionary;
    }

    public bool NeedsInput()
    {
        return inflater.IsNeedingInput;
    }

    public void Reset()
    {
        throw new NotImplementedException();
    }

    public void SetDictionary(byte[] bytes, int v, int dictLength)
    {
        throw new NotImplementedException();
    }

    public void SetInput(byte[] compressed, int v, int paddedLength)
    {
        inflater.SetInput(compressed, v, paddedLength);
    }
}