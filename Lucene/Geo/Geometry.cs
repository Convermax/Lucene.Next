namespace Lucene.Geo;

public abstract class Geometry : IEquatable<object>
{
    /// <summary>
    /// get a Component2D from the geometry object
    /// </summary>
    public abstract Component2D ToComponent2D();
    public abstract override bool Equals(object other);
    public abstract override int GetHashCode();
}
