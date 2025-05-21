using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Geo;
public abstract class LatLonGeometry : Geometry
{
    /// <summary>
    /// Creates a Component2D from the provided LatLonGeometry array
    /// </summary>
    public static Component2D Create(params LatLonGeometry[] latLonGeometries)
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

        Component2D[] components = new Component2D[latLonGeometries.Length];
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