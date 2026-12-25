namespace Lucene.Support;

public abstract class Checksum
{
    public abstract long Value { get; }
    public abstract void Reset();

    public abstract void Update(byte[] buffer, int v, int upto);
    public virtual void Update(byte[] buffer)
    {
        Update(buffer, 0, buffer.Length);
    }

    public void Update(ByteBuffer bb)
    {
        int remaining = bb.Remaining;
        Update(bb.Array, bb.Position + bb.ArrayOffset, remaining);
        bb.Position += remaining;
    }

    public abstract void Update(int b);
}
