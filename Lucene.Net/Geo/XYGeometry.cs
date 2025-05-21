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
public abstract class XYGeometry : Geometry
{
    /// <summary>
    /// Creates a Component2D from the provided XYGeometries array
    /// </summary>
    public static Component2D Create(params XYGeometry[] xyGeometries)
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

        Component2D[] components = new Component2D[xyGeometries.Length];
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