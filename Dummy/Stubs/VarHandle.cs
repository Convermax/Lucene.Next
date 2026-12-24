using J2N.IO;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace J2N;

/// <summary>
/// Java's view of a byte array as values of type <typeparamref name="T"/> in a byte order. Kept in a static readonly field a
/// read is a single load for the JIT.
/// </summary>
public readonly struct VarHandle<T>
    where T : unmanaged
{
    private readonly bool reverse;

    public VarHandle(ByteOrder order)
    {
        reverse = order == ByteOrder.LittleEndian != BitConverter.IsLittleEndian;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T Get(byte[] buffer, int offset)
    {
        T value = Unsafe.ReadUnaligned<T>(ref At(buffer, offset));
        return reverse ? Reverse(value) : value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(byte[] buffer, int offset, T value)
    {
        Unsafe.WriteUnaligned(ref At(buffer, offset), reverse ? Reverse(value) : value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref byte At(byte[] buffer, int offset)
    {
        if ((ulong)(uint)offset + (uint)Unsafe.SizeOf<T>() > (uint)buffer.Length)
            ThrowOutOfRange();
        return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(buffer), (nint)(uint)offset);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T Reverse(T value)
    {
        if (Unsafe.SizeOf<T>() == sizeof(short))
            return Unsafe.BitCast<short, T>(BinaryPrimitives.ReverseEndianness(Unsafe.BitCast<T, short>(value)));
        if (Unsafe.SizeOf<T>() == sizeof(int))
            return Unsafe.BitCast<int, T>(BinaryPrimitives.ReverseEndianness(Unsafe.BitCast<T, int>(value)));
        return Unsafe.BitCast<long, T>(BinaryPrimitives.ReverseEndianness(Unsafe.BitCast<T, long>(value)));
    }

    [DoesNotReturn]
    private static void ThrowOutOfRange()
    {
        throw new IndexOutOfRangeException();
    }
}
