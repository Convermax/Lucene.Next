
namespace System;
public class VectorSpecies<T1>: VectorSpecies
{
    public int Length { get; set; }

    public int LoopBound(int length)
    {
        throw new NotImplementedException();
    }
}

public class VectorSpecies
{

}