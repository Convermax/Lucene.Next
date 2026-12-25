namespace Lucene.Geo;

/// <summary>
/// Base class for <see cref="LatLonGeometry"/> and <see cref="XYGeometry"/>
/// </summary>
public abstract class Geometry : IEquatable<object>
{
    /// <summary>
    /// get a Component2D from the geometry object
    /// </summary>
    protected internal abstract IComponent2D ToComponent2D();
    public abstract override bool Equals(object other);
    public abstract override int GetHashCode();
}
