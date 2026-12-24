using J2N.IO;

namespace J2N;

public class FloatVector
{
    public static VectorSpecies<float> SPECIES_PREFERRED { get; set; }

    public static FloatVector FromArray(VectorSpecies<float> fLOAT_SPECIES, float[] a, int i)
    {
        throw new NotImplementedException();
    }

    public static FloatVector Zero(VectorSpecies<float> fLOAT_SPECIES)
    {
        throw new NotImplementedException();
    }

    public FloatVector Add(FloatVector acc2)
    {
        throw new NotImplementedException();
    }

    public float ReduceLanes(VectorOperators aDD)
    {
        throw new NotImplementedException();
    }

    public FloatVector Sub(FloatVector vf)
    {
        throw new NotImplementedException();
    }

    public FloatVector Mul(FloatVector vf)
    {
        throw new NotImplementedException();
    }

    public FloatVector Fma(FloatVector vf, FloatVector vf2)
    {
        throw new NotImplementedException();
    }

    public static FloatVector FromMemorySegment(VectorSpecies<float> fLOAT_SPECIES, MemorySegment seg, long v, ByteOrder lE)
    {
        throw new NotImplementedException();
    }

    public FloatVector Broadcast(float oldMinQuantile)
    {
        throw new NotImplementedException();
    }

    public static FloatVector Broadcast(VectorSpecies<float> fLOAT_SPECIES, float invNorm)
    {
        throw new NotImplementedException();
    }

    public void IntoArray(float[] v, int i)
    {
        throw new NotImplementedException();
    }
}
