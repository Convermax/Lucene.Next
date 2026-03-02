
using J2N.IO;

namespace J2N;
public abstract class Checksum
{
    public abstract long GetValue();
    public abstract void Reset();

    public abstract void Update(byte[] buffer, int v, int upto);
    public virtual void Update(byte[] buffer)
    {
        Update(buffer, 0, buffer.Length);
    }


    public void Update(Special.ByteBuffer bb)
    {
        Update(bb.Array, bb.Position + bb.ArrayOffset, bb.Remaining);
    }

    public virtual void Update(int b)
    {
        byte[] intBytes = BitConverter.GetBytes(b);
        Update(intBytes);
    }
}