using System.Numerics;

namespace Lucene.Support;

public class ShortVector
{
    public static VectorSpecies<short> SPECIES_128 { get; set; }
    public static VectorSpecies<short> SPECIES_256 { get; set; }
    public static VectorSpecies<short> SPECIES_512 { get; set; }
    public static VectorSpecies<short> SPECIES_MAX { get; set; }

    public static ShortVector Zero(object sPECIES_128)
    {
        throw new NotImplementedException();
    }

    public ShortVector Add(ShortVector v)
    {
        throw new NotImplementedException();
    }

    public ShortVector Add(Vector<short> v)
    {
        throw new NotImplementedException();
    }

    public ShortVector And(short v)
    {
        throw new NotImplementedException();
    }
}
