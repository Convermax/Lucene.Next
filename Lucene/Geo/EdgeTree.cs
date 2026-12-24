using static Lucene.Geo.GeoUtils;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Internal tree node: represents geometry edge from [x1, y1] to [x2, y2]. The sort value is <c>low</c>, which is the minimum y of the edge. <c>max</c> stores the maximum y of this edge or any
/// children.
/// </para>
/// <para>
/// Construction takes <c>O(n log n)</c> time for sorting and tree construction. Methods are
/// <c>O(n)</c>, but for most practical lines and polygons are much faster than brute force.
/// </para>
/// </summary>
internal sealed class EdgeTree
{
    // X-Y pair (in original order) of the two vertices
    internal readonly double y1, y2;
    internal readonly double x1, x2;
    /// <summary>
    /// min Y of this edge
    /// </summary>
    internal readonly double low;
    /// <summary>
    /// max Y of this edge or any children
    /// </summary>
    internal double max;
    /// <summary>
    /// left child edge, or null
    /// </summary>
    internal EdgeTree left;
    /// <summary>
    /// right child edge, or null
    /// </summary>
    internal EdgeTree right;
    /// <summary>
    /// helper bytes to signal if a point is on an edge, it is within the edge tree or disjoint
    /// </summary>
    private static readonly byte FALSE = 0x00;
    private static readonly byte TRUE = 0x01;
    private static readonly byte ON_EDGE = 0x02;
    private EdgeTree(double x1, double y1, double x2, double y2, double low, double max)
    {
        this.y1 = y1;
        this.x1 = x1;
        this.y2 = y2;
        this.x2 = x2;
        this.low = low;
        this.max = max;
    }

    /// <summary>
    /// Returns true if the point is on an edge or crosses the edge subtree an odd number of times.
    /// </summary>
    internal bool Contains(double x, double y)
    {
        return ContainsPnPoly(x, y) > FALSE;
    }

    // ported to java from https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html
    // original code under the BSD license
    // (https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html#License%20to%20Use)
    //
    // Copyright (c) 1970-2003, Wm. Randolph Franklin
    //
    // Permission is hereby granted, free of charge, to any person obtaining a copy of this software
    // and associated
    // documentation files (the "Software"), to deal in the Software without restriction, including
    // without limitation
    // the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
    // the Software, and
    // to permit persons to whom the Software is furnished to do so, subject to the following
    // conditions:
    //
    // 1. Redistributions of source code must retain the above copyright
    //    notice, this list of conditions and the following disclaimers.
    // 2. Redistributions in binary form must reproduce the above copyright
    //    notice in the documentation and/or other materials provided with
    //    the distribution.
    // 3. The name of W. Randolph Franklin may not be used to endorse or
    //    promote products derived from this Software without specific
    //    prior written permission.
    //
    // THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
    // BUT NOT LIMITED
    // TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN
    // NO EVENT SHALL
    // THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
    // IN AN ACTION OF
    // CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE
    // OR OTHER DEALINGS
    // IN THE SOFTWARE.
    /// <summary>
    /// <para>
    /// Returns byte 0x00 if the point crosses this edge subtree an even number of times. Returns byte
    /// 0x01 if the point crosses this edge subtree an odd number of times. Returns byte 0x02 if the
    /// point is on one of the edges.
    /// </para>
    /// <para>
    /// See <see href="https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html">https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html</see> for more information.
    /// </para>
    /// </summary>
    private byte ContainsPnPoly(double x, double y)
    {
        byte res = FALSE;
        if (y <= this.max)
        {
            if (y == this.y1 && y == this.y2 || (y <= this.y1 && y >= this.y2) != (y >= this.y1 && y <= this.y2))
            {
                if ((x == this.x1 && x == this.x2) || ((x <= this.x1 && x >= this.x2) != (x >= this.x1 && x <= this.x2) && GeoUtils.Orient(this.x1, this.y1, this.x2, this.y2, x, y) == 0))
                {
                    return ON_EDGE;
                }
                else if (this.y1 > y != this.y2 > y)
                {
                    res = x < (this.x2 - this.x1) * (y - this.y1) / (this.y2 - this.y1) + this.x1 ? TRUE : FALSE;
                }
            }

            if (this.left != null)
            {
                res ^= left.ContainsPnPoly(x, y);
                if ((res & 0x02) == 0x02)
                {
                    return ON_EDGE;
                }
            }

            if (this.right != null && y >= this.low)
            {
                res ^= right.ContainsPnPoly(x, y);
                if ((res & 0x02) == 0x02)
                {
                    return ON_EDGE;
                }
            }
        }

        if (Asserts.Enabled && !(res >= FALSE && res <= ON_EDGE))
            throw new InvalidOperationException("res>=FALSE&&res<=ON_EDGE");
        return res;
    }

    /// <summary>
    /// returns true if the provided x, y point lies on the line
    /// </summary>
    internal bool IsPointOnLine(double x, double y)
    {
        if (y <= max)
        {
            double a1x = x1;
            double a1y = y1;
            double b1x = x2;
            double b1y = y2;
            bool outside = (a1y < y && b1y < y) || (a1y > y && b1y > y) || (a1x < x && b1x < x) || (a1x > x && b1x > x);
            if (outside == false && Orient(a1x, a1y, b1x, b1y, x, y) == 0)
            {
                return true;
            }

            if (left != null && left.IsPointOnLine(x, y))
            {
                return true;
            }

            if (right != null && y >= this.low && right.IsPointOnLine(x, y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true if the triangle crosses any edge in this edge subtree
    /// </summary>
    internal bool CrossesTriangle(double minX, double maxX, double minY, double maxY, double ax, double ay, double bx, double by, double cx, double cy, bool includeBoundary)
    {
        if (minY <= max)
        {
            double dy = y1;
            double ey = y2;
            double dx = x1;
            double ex = x2;
            // optimization: see if the rectangle is outside of the "bounding box" of the polyline at all
            // if not, don't waste our time trying more complicated stuff
            bool outside = (dy < minY && ey < minY) || (dy > maxY && ey > maxY) || (dx < minX && ex < minX) || (dx > maxX && ex > maxX);
            if (outside == false)
            {
                if (includeBoundary == true)
                {
                    if (LineCrossesLineWithBoundary(dx, dy, ex, ey, ax, ay, bx, by) || LineCrossesLineWithBoundary(dx, dy, ex, ey, bx, by, cx, cy) || LineCrossesLineWithBoundary(dx, dy, ex, ey, cx, cy, ax, ay))
                    {
                        return true;
                    }
                }
                else
                {
                    if (LineCrossesLine(dx, dy, ex, ey, ax, ay, bx, by) || LineCrossesLine(dx, dy, ex, ey, bx, by, cx, cy) || LineCrossesLine(dx, dy, ex, ey, cx, cy, ax, ay))
                    {
                        return true;
                    }
                }
            }

            if (left != null && left.CrossesTriangle(minX, maxX, minY, maxY, ax, ay, bx, by, cx, cy, includeBoundary))
            {
                return true;
            }

            if (right != null && maxY >= low && right.CrossesTriangle(minX, maxX, minY, maxY, ax, ay, bx, by, cx, cy, includeBoundary))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true if the box crosses any edge in this edge subtree
    /// </summary>
    internal bool CrossesBox(double minX, double maxX, double minY, double maxY, bool includeBoundary)
    {
        // we just have to cross one edge to answer the question, so we descend the tree and return when
        // we do.
        if (minY <= max)
        {
            // we compute line intersections of every polygon edge with every box line.
            // if we find one, return true.
            // for each box line (AB):
            //   for each poly line (CD):
            //     intersects = orient(C,D,A) * orient(C,D,B) <= 0 && orient(A,B,C) * orient(A,B,D) <= 0
            double cy = y1;
            double dy = y2;
            double cx = x1;
            double dx = x2;
            // optimization: see if either end of the line segment is contained by the rectangle
            if (Rectangle.ContainsPoint(cy, cx, minY, maxY, minX, maxX) || Rectangle.ContainsPoint(dy, dx, minY, maxY, minX, maxX))
            {
                return true;
            }

            // optimization: see if the rectangle is outside of the "bounding box" of the polyline at all
            // if not, don't waste our time trying more complicated stuff
            bool outside = (cy < minY && dy < minY) || (cy > maxY && dy > maxY) || (cx < minX && dx < minX) || (cx > maxX && dx > maxX);
            if (outside == false)
            {
                if (includeBoundary == true)
                {
                    if (LineCrossesLineWithBoundary(cx, cy, dx, dy, minX, minY, maxX, minY) || LineCrossesLineWithBoundary(cx, cy, dx, dy, maxX, minY, maxX, maxY) || LineCrossesLineWithBoundary(cx, cy, dx, dy, maxX, maxY, minX, maxY) || LineCrossesLineWithBoundary(cx, cy, dx, dy, minX, maxY, minX, minY))
                    {
                        // include boundaries: ensures box edges that terminate on the polygon are included
                        return true;
                    }
                }
                else
                {
                    if (LineCrossesLine(cx, cy, dx, dy, minX, minY, maxX, minY) || LineCrossesLine(cx, cy, dx, dy, maxX, minY, maxX, maxY) || LineCrossesLine(cx, cy, dx, dy, maxX, maxY, minX, maxY) || LineCrossesLine(cx, cy, dx, dy, minX, maxY, minX, minY))
                    {
                        return true;
                    }
                }
            }

            if (left != null && left.CrossesBox(minX, maxX, minY, maxY, includeBoundary))
            {
                return true;
            }

            if (right != null && maxY >= low && right.CrossesBox(minX, maxX, minY, maxY, includeBoundary))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true if the line crosses any edge in this edge subtree
    /// </summary>
    internal bool CrossesLine(double minX, double maxX, double minY, double maxY, double a2x, double a2y, double b2x, double b2y, bool includeBoundary)
    {
        if (minY <= max)
        {
            double a1x = x1;
            double a1y = y1;
            double b1x = x2;
            double b1y = y2;
            bool outside = (a1y < minY && b1y < minY) || (a1y > maxY && b1y > maxY) || (a1x < minX && b1x < minX) || (a1x > maxX && b1x > maxX);
            if (outside == false)
            {
                if (includeBoundary)
                {
                    if (LineCrossesLineWithBoundary(a1x, a1y, b1x, b1y, a2x, a2y, b2x, b2y))
                    {
                        return true;
                    }
                }
                else
                {
                    if (LineCrossesLine(a1x, a1y, b1x, b1y, a2x, a2y, b2x, b2y))
                    {
                        return true;
                    }
                }
            }

            if (left != null && left.CrossesLine(minX, maxX, minY, maxY, a2x, a2y, b2x, b2y, includeBoundary))
            {
                return true;
            }

            if (right != null && maxY >= low && right.CrossesLine(minX, maxX, minY, maxY, a2x, a2y, b2x, b2y, includeBoundary))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Creates an edge interval tree from a set of geometry vertices.
    /// </summary>
    /// <returns>root node of the tree.</returns>
    internal static EdgeTree CreateTree(double[] x, double[] y)
    {
        EdgeTree[] edges = new EdgeTree[x.Length - 1];
        for (int i = 1; i < x.Length; i++)
        {
            double x1 = x[i - 1];
            double y1 = y[i - 1];
            double x2 = x[i];
            double y2 = y[i];
            edges[i - 1] = new EdgeTree(x1, y1, x2, y2, Math.Min(y1, y2), Math.Max(y1, y2));
        }

        // sort the edges then build a balanced tree from them
        Arrays.Sort(edges, WrapperUtils.Create<EdgeTree>((left, right) =>
        {
            int ret = DoubleUtils.Compare(left.low, right.low);
            if (ret == 0)
            {
                ret = DoubleUtils.Compare(left.max, right.max);
            }

            return ret;
        }));
        return CreateTree(edges, 0, edges.Length - 1);
    }

    /// <summary>
    /// Creates tree from sorted edges (with range low and high inclusive)
    /// </summary>
    private static EdgeTree CreateTree(EdgeTree[] edges, int low, int high)
    {
        if (low > high)
        {
            return null;
        }

        // add midpoint
        int mid = (low + high) >>> 1;
        EdgeTree newNode = edges[mid];
        // add children
        newNode.left = CreateTree(edges, low, mid - 1);
        newNode.right = CreateTree(edges, mid + 1, high);
        // pull up max values to this node
        if (newNode.left != null)
        {
            newNode.max = Math.Max(newNode.max, newNode.left.max);
        }

        if (newNode.right != null)
        {
            newNode.max = Math.Max(newNode.max, newNode.right.max);
        }

        return newNode;
    }
}
