namespace Lucene.Support;

public class VectorSpecies<T1> : VectorSpecies
{
    public int Length { get; set; }

    public int LoopBound(long length)
    {
        throw new NotImplementedException();
    }

    public int VectorBitSize()
    {
        throw new NotImplementedException();
    }

    public VectorSpecies<T>? WithLanes<T>(Type type)
    {
        throw new NotImplementedException();
    }

    public VectorSpecies<T1>? WithShape(VectorShape vectorShape)
    {
        throw new NotImplementedException();
    }
}

public class VectorSpecies
{
    public static VectorSpecies<T>? Of<T>(Type type, VectorShape value)
    {
        throw new NotImplementedException();
    }
}
