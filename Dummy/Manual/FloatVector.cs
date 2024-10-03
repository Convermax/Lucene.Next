
namespace System;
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
}