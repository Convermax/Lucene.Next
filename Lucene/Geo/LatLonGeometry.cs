namespace Lucene.Geo;

/// <summary>
/// Lat/Lon Geometry object.
/// </summary>
public abstract class LatLonGeometry : Geometry
{
    /// <summary>
    /// Creates a Component2D from the provided LatLonGeometry array
    /// </summary>
    public static IComponent2D Create(params LatLonGeometry[] latLonGeometries)
    {
        if (latLonGeometries == null)
        {
            throw new ArgumentException("geometries must not be null");
        }

        if (latLonGeometries.Length == 0)
        {
            throw new ArgumentException("geometries must not be empty");
        }

        if (latLonGeometries.Length == 1)
        {
            if (latLonGeometries[0] == null)
            {
                throw new ArgumentException("geometries[0] must not be null");
            }

            return latLonGeometries[0].ToComponent2D();
        }

        IComponent2D[] components = new IComponent2D[latLonGeometries.Length];
        for (int i = 0; i < latLonGeometries.Length; i++)
        {
            if (latLonGeometries[i] == null)
            {
                throw new ArgumentException("geometries[" + i + "] must not be null");
            }

            components[i] = latLonGeometries[i].ToComponent2D();
        }

        return ComponentTree.Create(components);
    }
}
