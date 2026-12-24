using System.Numerics;

namespace Lucene.Support;

public class ByteVector
{
    public static VectorSpecies<byte> SPECIES_64 { get; set; }
    public static VectorSpecies<byte> SPECIES_128 { get; set; }
    public static VectorSpecies<byte> SPECIES_256 { get; set; }
    public static VectorSpecies<byte> SPECIES_MAX { get; set; }

    public static ByteVector FromArray(VectorSpecies sPECIES_64, byte[] packed, int v)
    {
        throw new NotImplementedException();
    }

    public static ByteVector FromMemorySegment(VectorSpecies sPECIES_64, MemorySegment a, int i, object lITTLE_ENDIAN)
    {
        throw new NotImplementedException();
    }

    public Vector<short> Convert(VectorOperators b2S, int v)
    {
        throw new NotImplementedException();
    }

    public Vector<T> ConvertShape<T>(VectorOperators b2I, VectorSpecies<T> species, int v)
    {
        throw new NotImplementedException();
    }

    public ByteVector Lanewise(object lSHR, int v)
    {
        throw new NotImplementedException();
    }

    public ByteVector Mul(ByteVector vb8)
    {
        throw new NotImplementedException();
    }

    public ByteVector And(byte b)
    {
        throw new NotImplementedException();
    }
}
