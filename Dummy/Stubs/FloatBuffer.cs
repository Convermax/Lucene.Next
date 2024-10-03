
namespace System;
public class FloatBuffer
{
    public int Position { get; set; }
    public byte Remaining { get; set; }

    public void Get(float[] dst, int v, int cnt)
    {
        throw new NotImplementedException();
    }

    public void Put(float[] value)
    {
        throw new NotImplementedException();
    }
}