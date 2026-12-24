using System.Numerics;

namespace Lucene.Support;

public class IntVector
{
    public static VectorSpecies<int> SPECIES_256 { get; set; }
    public static VectorSpecies<int> SPECIES_128 { get; set; }
    public static VectorSpecies<int> SPECIES_512 { get; set; }

    public static IntVector FromArray(VectorSpecies<int> iNT_SPECIES, int[] arr, int i)
    {
        throw new NotImplementedException();
    }

    public static IntVector Zero(VectorSpecies<int> iNT_SPECIES)
    {
        throw new NotImplementedException();
    }

    public IntVector Add(IntVector value)
    {
        throw new NotImplementedException();
    }

    public IntVector Add(Vector<int> value)
    {
        throw new NotImplementedException();
    }

    public object And(int v)
    {
        throw new NotImplementedException();
    }

    public object Lanewise(VectorOperators lSHR, int v)
    {
        throw new NotImplementedException();
    }

    public int ReduceLanes(VectorOperators aDD)
    {
        throw new NotImplementedException();
    }
}
