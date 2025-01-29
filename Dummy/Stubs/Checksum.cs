
using J2N.IO;

namespace System;
public abstract class Checksum
{
    public abstract long GetValue();
    public abstract void Reset();

    public abstract void Update(byte[] buffer, int v, int upto);
    public virtual void Update(byte[] buffer)
    {
        Update(buffer, 0, buffer.Length);
    }


    public void Update(ByteBuffer bb)
    {
        while (bb.Position < bb.Limit)
        {
            Update(new byte[] { bb.Get() });
        }
    }

    public virtual void Update(int b)
    {
        byte[] intBytes = BitConverter.GetBytes(b);
        Update(intBytes);
    }
}