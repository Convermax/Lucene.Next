namespace Lucene.Geo;

/// <summary>
/// Cartesian Geometry object.
/// </summary>
public abstract class XYGeometry : Geometry
{
    /// <summary>
    /// Creates a Component2D from the provided XYGeometries array
    /// </summary>
    public static IComponent2D Create(params XYGeometry[] xyGeometries)
    {
        if (xyGeometries == null)
        {
            throw new ArgumentException("geometries must not be null");
        }

        if (xyGeometries.Length == 0)
        {
            throw new ArgumentException("geometries must not be empty");
        }

        if (xyGeometries.Length == 1)
        {
            if (xyGeometries[0] == null)
            {
                throw new ArgumentException("geometries[0] must not be null");
            }

            return xyGeometries[0].ToComponent2D();
        }

        IComponent2D[] components = new IComponent2D[xyGeometries.Length];
        for (int i = 0; i < xyGeometries.Length; i++)
        {
            if (xyGeometries[i] == null)
            {
                throw new ArgumentException("geometries[" + i + "] must not be null");
            }

            components[i] = xyGeometries[i].ToComponent2D();
        }

        return ComponentTree.Create(components);
    }
}
