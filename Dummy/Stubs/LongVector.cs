using J2N.IO;

namespace J2N;

public class LongVector
{
    public static object SPECIES_128;

    public static object SPECIES_256 { get; set; }

    public static LongVector FromArray(VectorSpecies<long> lONG_SPECIES, long[] scratch, int v)
    {
        throw new NotImplementedException();
    }

    public static LongVector FromMemorySegment(VectorSpecies<long> lONG_SPECIES, MemorySegment memorySegment, long offset, ByteOrder littleEndian)
    {
        throw new NotImplementedException();
    }

    public static object Zero(object sPECIES_256)
    {
        throw new NotImplementedException();
    }

    public object Compare(object gE, long minValue)
    {
        throw new NotImplementedException();
    }

    public void IntoArray(long[] c, int v)
    {
        throw new NotImplementedException();
    }

    public LongVector Lanewise(VectorOperators aND, long cMask)
    {
        throw new NotImplementedException();
    }
}
