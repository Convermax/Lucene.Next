
using J2N.IO;

namespace System;
public class IntBuffer
{
    private Int32Buffer int32Buffer;

    public IntBuffer(Int32Buffer int32Buffer)
    {
        this.int32Buffer = int32Buffer;
    }

    public void Get(int[] dst, int v, int cnt)
    {
        int32Buffer.Get(dst, v, cnt);
    }
}