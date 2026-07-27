using static Lucene.Index.PointValues;
using static Lucene.Geo.Component2D;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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

namespace Lucene.Geo;
internal sealed class ComponentTree : Component2D
{
    private static readonly IComparer<Component2D> X_COMPARATOR = Comparator.ComparingDouble<Component2D>(v=>v.GetMinX()).ThenComparingDouble<Component2D>(v=>v.GetMaxX());
    private static readonly IComparer<Component2D> Y_COMPARATOR = Comparator.ComparingDouble<Component2D>(v=>v.GetMinY()).ThenComparingDouble<Component2D>(v=>v.GetMaxY());
    private static readonly bool ROOT_SPLITX = false;
    /// <summary>
    /// minimum Y of this geometry's bounding box area
    /// </summary>
    private double minY;
    /// <summary>
    /// maximum Y of this geometry's bounding box area
    /// </summary>
    private double maxY;
    /// <summary>
    /// minimum X of this geometry's bounding box area
    /// </summary>
    private double minX;
    /// <summary>
    /// maximum X of this geometry's bounding box area
    /// </summary>
    private double maxX;
    // child components, or null. Note internal nodes might mot have
    // a consistent bounding box. Internal nodes should not be accessed
    // outside if this class.
    private ComponentTree left;
    private ComponentTree right;
    /// <summary>
    /// root node of edge tree
    /// </summary>
    private readonly Component2D component;
    private ComponentTree(Component2D component)
    {
        this.minY = component.GetMinY();
        this.maxY = component.GetMaxY();
        this.minX = component.GetMinX();
        this.maxX = component.GetMaxX();
        this.component = component;
    }

    public double GetMinX()
    {
        return minX;
    }

    public double GetMaxX()
    {
        return maxX;
    }

    public double GetMinY()
    {
        return minY;
    }

    public double GetMaxY()
    {
        return maxY;
    }

    public bool Contains(double x, double y)
    {
        return Contains(x, y, ROOT_SPLITX);
    }

    private bool Contains(double x, double y, bool splitX)
    {
        if (y <= this.maxY && x <= this.maxX)
        {
            if (component.Contains(x, y))
            {
                return true;
            }

            if (left != null)
            {
                if (left.Contains(x, y, !splitX))
                {
                    return true;
                }
            }

            if (right != null && ((splitX == false && y >= this.component.GetMinY()) || (splitX && x >= this.component.GetMinX())))
            {
                return right.Contains(x, y, !splitX);
            }
        }

        return false;
    }

    public bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        return IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY, ROOT_SPLITX);
    }

    private bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, bool splitX)
    {
        if (minY <= this.maxY && minX <= this.maxX)
        {
            if (component.IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY))
            {
                return true;
            }

            if (left != null)
            {
                if (left.IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY, !splitX))
                {
                    return true;
                }
            }

            if (right != null && ((splitX == false && maxY >= this.component.GetMinY()) || (splitX && maxX >= this.component.GetMinX())))
            {
                return right.IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY, !splitX);
            }
        }

        return false;
    }

    public bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return IntersectsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, ROOT_SPLITX);
    }

    private bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY, bool splitX)
    {
        if (minY <= this.maxY && minX <= this.maxX)
        {
            if (component.IntersectsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY))
            {
                return true;
            }

            if (left != null)
            {
                if (left.IntersectsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, !splitX))
                {
                    return true;
                }
            }

            if (right != null && ((splitX == false && maxY >= this.component.GetMinY()) || (splitX && maxX >= this.component.GetMinX())))
            {
                return right.IntersectsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, !splitX);
            }
        }

        return false;
    }

    public bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        return ContainsLine(minX, maxX, minY, maxY, aX, aY, bX, bY, ROOT_SPLITX);
    }

    private bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, bool splitX)
    {
        if (minY <= this.maxY && minX <= this.maxX)
        {
            if (component.ContainsLine(minX, maxX, minY, maxY, aX, aY, bX, bY))
            {
                return true;
            }

            if (left != null)
            {
                if (left.ContainsLine(minX, maxX, minY, maxY, aX, aY, bX, bY, !splitX))
                {
                    return true;
                }
            }

            if (right != null && ((splitX == false && maxY >= this.component.GetMinY()) || (splitX && maxX >= this.component.GetMinX())))
            {
                return right.ContainsLine(minX, maxX, minY, maxY, aX, aY, bX, bY, !splitX);
            }
        }

        return false;
    }

    public bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return ContainsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, ROOT_SPLITX);
    }

    private bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY, bool splitX)
    {
        if (minY <= this.maxY && minX <= this.maxX)
        {
            if (component.ContainsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY))
            {
                return true;
            }

            if (left != null)
            {
                if (left.ContainsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, !splitX))
                {
                    return true;
                }
            }

            if (right != null && ((splitX == false && maxY >= this.component.GetMinY()) || (splitX && maxX >= this.component.GetMinX())))
            {
                return right.ContainsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, !splitX);
            }
        }

        return false;
    }

    public WithinRelation WithinPoint(double x, double y)
    {
        if (left != null || right != null)
        {
            throw new ArgumentException("withinPoint is not supported for shapes with more than one component");
        }

        return component.WithinPoint(x, y);
    }

    public WithinRelation WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        if (left != null || right != null)
        {
            throw new ArgumentException("withinLine is not supported for shapes with more than one component");
        }

        return component.WithinLine(minX, maxX, minY, maxY, aX, aY, ab, bX, bY);
    }

    public WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        if (left != null || right != null)
        {
            throw new ArgumentException("withinTriangle is not supported for shapes with more than one component");
        }

        return component.WithinTriangle(minX, maxX, minY, maxY, aX, aY, ab, bX, bY, bc, cX, cY, ca);
    }

    public Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
    {
        return Relate(minX, maxX, minY, maxY, ROOT_SPLITX);
    }

    private Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY, bool splitX)
    {
        if (minY <= this.maxY && minX <= this.maxX)
        {
            Lucene.Index.PointValues.Relation relation = component.Relate(minX, maxX, minY, maxY);
            if (relation != Relation.CELL_OUTSIDE_QUERY)
            {
                return relation;
            }

            if (left != null)
            {
                relation = left.Relate(minX, maxX, minY, maxY, !splitX);
                if (relation != Relation.CELL_OUTSIDE_QUERY)
                {
                    return relation;
                }
            }

            if (right != null && ((splitX == false && maxY >= this.component.GetMinY()) || (splitX && maxX >= this.component.GetMinX())))
            {
                relation = right.Relate(minX, maxX, minY, maxY, !splitX);
                return relation;
            }
        }

        return Relation.CELL_OUTSIDE_QUERY;
    }

    /// <summary>
    /// Creates tree from provided components
    /// </summary>
    internal static Component2D Create(Component2D[] components)
    {
        if (components.Length == 1)
        {
            return components[0];
        }

        ComponentTree root = CreateTree(components, 0, components.Length - 1, ROOT_SPLITX);
        // pull up min values for the root node so it contains a consistent bounding box
        foreach (Component2D component in components)
        {
            root.minY = Math.Min(root.minY, component.GetMinY());
            root.minX = Math.Min(root.minX, component.GetMinX());
        }

        return root;
    }

    /// <summary>
    /// Creates tree from sorted components (with range low and high inclusive)
    /// </summary>
    private static ComponentTree CreateTree(Component2D[] components, int low, int high, bool splitX)
    {
        if (low > high)
        {
            return null;
        }

        int mid = (low + high) >>> 1;
        if (low < high)
        {
            if (splitX)
            {
                ArrayUtil.Select(components, low, high + 1, mid, X_COMPARATOR);
            }
            else
            {
                ArrayUtil.Select(components, low, high + 1, mid, Y_COMPARATOR);
            }
        }

        ComponentTree newNode = new ComponentTree(components[mid]);
        // find children
        newNode.left = CreateTree(components, low, mid - 1, !splitX);
        newNode.right = CreateTree(components, mid + 1, high, !splitX);
        // pull up max values to this node
        if (newNode.left != null)
        {
            newNode.maxX = Math.Max(newNode.maxX, newNode.left.GetMaxX());
            newNode.maxY = Math.Max(newNode.maxY, newNode.left.GetMaxY());
        }

        if (newNode.right != null)
        {
            newNode.maxX = Math.Max(newNode.maxX, newNode.right.GetMaxX());
            newNode.maxY = Math.Max(newNode.maxY, newNode.right.GetMaxY());
        }

        return newNode;
    }

    Lucene.Geo.Component2D.WithinRelation Lucene.Geo.Component2D.WithinPoint(double x, double y)
    {
        return WithinPoint(x, y);
    }

    Lucene.Geo.Component2D.WithinRelation Lucene.Geo.Component2D.WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        return WithinLine(minX, maxX, minY, maxY, aX, aY, ab, bX, bY);
    }

    Lucene.Geo.Component2D.WithinRelation Lucene.Geo.Component2D.WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        return WithinTriangle(minX, maxX, minY, maxY, aX, aY, ab, bX, bY, bc, cX, cY, ca);
    }
}