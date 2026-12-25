using System.Text;
using Lucene.Util;
using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Geo.GeoUtils;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Computes a triangular mesh tessellation for a given polygon.
/// </para>
/// <para>
/// This is inspired by mapbox's earcut algorithm (https://github.com/mapbox/earcut) which is a
/// modification to FIST (https://www.cosy.sbg.ac.at/~held/projects/triang/triang.html) written by
/// Martin Held, and ear clipping
/// (https://www.geometrictools.com/Documentation/TriangulationByEarClipping.pdf) written by David
/// Eberly.
/// </para>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>Requires valid polygons:
///       <list type="bullet">
/// <item><description>No self intersections</description></item>
/// <item><description>Holes must be inside the polygon</description></item>
/// <item><description>Holes may only touch at one vertex</description></item>
/// <item><description>Polygon must have an area (e.g., no "line" boxes)</description></item>
/// <item><description>sensitive to overflow (e.g, subatomic values such as E-200 can cause unexpected
///             behavior)</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list>
///
/// <para>
/// The code is a modified version of the javascript implementation provided by MapBox under the
/// following license:
/// </para>
/// <para>
/// ISC License
/// </para>
/// <para>
/// Copyright (c) 2016, Mapbox
/// </para>
/// <para>
/// Permission to use, copy, modify, and/or distribute this software for any purpose with or
/// without fee is hereby granted, provided that the above copyright notice and this permission
/// notice appear in all copies.
/// </para>
/// <para>
/// THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH' REGARD TO THIS
/// SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE
/// AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
/// WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT,
/// NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE
/// OF THIS SOFTWARE.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class Tessellator
{
    // this is a dumb heuristic to control whether we cut over to sorted morton values
    private static readonly int VERTEX_THRESHOLD = 80;
    /// <summary>
    /// state of the tessellated split - avoids recursion
    /// </summary>
    private enum State
    {
        INIT,
        CURE,
        SPLIT
    }

    // No Instance:
    private Tessellator()
    {
    }

    public static IList<Triangle> Tessellate(Polygon polygon, bool checkSelfIntersections)
    {
        return Tessellate(polygon, checkSelfIntersections, null);
    }

    public static IList<Triangle> Tessellate(Polygon polygon, bool checkSelfIntersections, IMonitor monitor)
    {
        // Attempt to establish a doubly-linked list of the provided shell points (should be CCW, but
        // this will correct);
        // then filter instances of intersections.
        Node outerNode = CreateDoublyLinkedList(polygon.GetPolyLons(), polygon.GetPolyLats(), polygon.GetWindingOrder(), true, 0, WindingOrder.CW);
        // If an outer node hasn't been detected, the shape is malformed. (must comply with OGC SFA
        // specification)
        if (outerNode == null)
        {
            throw new ArgumentException("Malformed shape detected in Tessellator!");
        }

        if (outerNode == outerNode.next || outerNode == outerNode.next.next)
        {
            throw new ArgumentException("at least three non-collinear points required");
        }

        // Determine if the specified list of points contains holes
        if (polygon.NumHoles() > 0)
        {
            // Eliminate the hole triangulation.
            outerNode = EliminateHoles(polygon, outerNode);
        }

        // If the shape crosses VERTEX_THRESHOLD, use z-order curve hashing:
        bool mortonOptimized;
        {
            int threshold = VERTEX_THRESHOLD - polygon.NumPoints();
            for (int i = 0; threshold >= 0 && i < polygon.NumHoles(); ++i)
            {
                threshold -= polygon.GetHole(i).NumPoints();
            }

            // Link polygon nodes in Z-Order
            mortonOptimized = threshold < 0;
            if (mortonOptimized == true)
            {
                SortByMorton(outerNode);
            }
        }

        if (checkSelfIntersections)
        {
            CheckIntersection(outerNode, mortonOptimized);
        }

        // Calculate the tessellation using the doubly LinkedList.
        IList<Triangle> result = EarcutLinkedList(polygon, outerNode, new List<Triangle>(), State.INIT, mortonOptimized, monitor, 0);
        if (result.Count == 0)
        {
            NotifyMonitor(IMonitor.FAILED, monitor, null, result);
            throw new ArgumentException("Unable to Tessellate shape. Possible malformed shape detected.");
        }

        NotifyMonitor(IMonitor.COMPLETED, monitor, null, result);
        return result;
    }

    public static IList<Triangle> Tessellate(XYPolygon polygon, bool checkSelfIntersections)
    {
        return Tessellate(polygon, checkSelfIntersections, null);
    }

    public static IList<Triangle> Tessellate(XYPolygon polygon, bool checkSelfIntersections, IMonitor monitor)
    {
        // Attempt to establish a doubly-linked list of the provided shell points (should be CCW, but
        // this will correct);
        // then filter instances of intersections.0
        Node outerNode = CreateDoublyLinkedList(XYEncodingUtils.FloatArrayToDoubleArray(polygon.GetPolyX()), XYEncodingUtils.FloatArrayToDoubleArray(polygon.GetPolyY()), polygon.GetWindingOrder(), false, 0, WindingOrder.CW);
        // If an outer node hasn't been detected, the shape is malformed. (must comply with OGC SFA
        // specification)
        if (outerNode == null)
        {
            throw new ArgumentException("Malformed shape detected in Tessellator!");
        }

        if (outerNode == outerNode.next || outerNode == outerNode.next.next)
        {
            throw new ArgumentException("at least three non-collinear points required");
        }

        // Determine if the specified list of points contains holes
        if (polygon.NumHoles() > 0)
        {
            // Eliminate the hole triangulation.
            outerNode = EliminateHoles(polygon, outerNode);
        }

        // If the shape crosses VERTEX_THRESHOLD, use z-order curve hashing:
        bool mortonOptimized;
        {
            int threshold = VERTEX_THRESHOLD - polygon.NumPoints();
            for (int i = 0; threshold >= 0 && i < polygon.NumHoles(); ++i)
            {
                threshold -= polygon.GetHole(i).NumPoints();
            }

            // Link polygon nodes in Z-Order
            mortonOptimized = threshold < 0;
            if (mortonOptimized == true)
            {
                SortByMorton(outerNode);
            }
        }

        if (checkSelfIntersections == true)
        {
            CheckIntersection(outerNode, mortonOptimized);
        }

        // Calculate the tessellation using the doubly LinkedList.
        IList<Triangle> result = EarcutLinkedList(polygon, outerNode, new List<Triangle>(), State.INIT, mortonOptimized, monitor, 0);
        if (result.Count == 0)
        {
            NotifyMonitor(IMonitor.FAILED, monitor, null, result);
            throw new ArgumentException("Unable to Tessellate shape. Possible malformed shape detected.");
        }

        NotifyMonitor(IMonitor.COMPLETED, monitor, null, result);
        return result;
    }

    /// <summary>
    /// Creates a circular doubly linked list using polygon points. The order is governed by the
    /// specified winding order
    /// </summary>
    private static Node CreateDoublyLinkedList(double[] x, double[] y, GeoUtils.WindingOrder polyWindingOrder, bool isGeo, int startIndex, GeoUtils.WindingOrder windingOrder)
    {
        Node lastNode = null;
        // Link points into the circular doubly-linked list in the specified winding order
        if (windingOrder == polyWindingOrder)
        {
            for (int i = 0; i < x.Length; ++i)
            {
                lastNode = InsertNode(x, y, startIndex++, i, lastNode, isGeo);
            }
        }
        else
        {
            for (int i = x.Length - 1; i >= 0; --i)
            {
                lastNode = InsertNode(x, y, startIndex++, i, lastNode, isGeo);
            }
        }

        // if first and last node are the same then remove the end node and set lastNode to the start
        if (lastNode != null && IsVertexEquals(lastNode, lastNode.next))
        {
            RemoveNode(lastNode, true);
            lastNode = lastNode.next;
        }

        // Return the last node in the Doubly-Linked List
        return FilterPoints(lastNode, null);
    }

    private static Node EliminateHoles(XYPolygon polygon, Node outerNode)
    {
        // Define a list to hole a reference to each filtered hole list.
        IList<Node> holeList = new List<Node>();
        // keep a reference to the hole
        Dictionary<Node, XYPolygon> holeListPolygons = new Dictionary<Node, XYPolygon>();
        // Iterate through each array of hole vertices.
        XYPolygon[] holes = polygon.GetHoles();
        int nodeIndex = polygon.NumPoints();
        for (int i = 0; i < polygon.NumHoles(); ++i)
        {
            // create the doubly-linked hole list
            Node list = CreateDoublyLinkedList(XYEncodingUtils.FloatArrayToDoubleArray(holes[i].GetPolyX()), XYEncodingUtils.FloatArrayToDoubleArray(holes[i].GetPolyY()), holes[i].GetWindingOrder(), false, nodeIndex, WindingOrder.CCW);
            // Determine if the resulting hole polygon was successful.
            if (list != null)
            {
                // Add the leftmost vertex of the hole.
                Node leftMost = FetchLeftmost(list);
                holeList.Add(leftMost);
                holeListPolygons.Put(leftMost, holes[i]);
            }

            nodeIndex += holes[i].NumPoints();
        }

        return EliminateHoles(holeList, holeListPolygons, outerNode);
    }

    /// <summary>
    /// Links every hole into the outer loop, producing a single-ring polygon without holes.
    /// </summary>
    private static Node EliminateHoles(Polygon polygon, Node outerNode)
    {
        // Define a list to hole a reference to each filtered hole list.
        IList<Node> holeList = new List<Node>();
        // keep a reference to the hole
        Dictionary<Node, Polygon> holeListPolygons = new Dictionary<Node, Polygon>();
        // Iterate through each array of hole vertices.
        Polygon[] holes = polygon.GetHoles();
        int nodeIndex = polygon.NumPoints();
        for (int i = 0; i < polygon.NumHoles(); ++i)
        {
            // create the doubly-linked hole list
            Node list = CreateDoublyLinkedList(holes[i].GetPolyLons(), holes[i].GetPolyLats(), holes[i].GetWindingOrder(), true, nodeIndex, WindingOrder.CCW);
            if (list == list.next)
            {
                throw new ArgumentException("Points are all coplanar in hole: " + holes[i]);
            }

            // Add the leftmost vertex of the hole.
            Node leftMost = FetchLeftmost(list);
            holeList.Add(leftMost);
            holeListPolygons.Put(leftMost, holes[i]);
            nodeIndex += holes[i].NumPoints();
        }

        return EliminateHoles(holeList, holeListPolygons, outerNode);
    }

    private static Node EliminateHoles<T>(IList<Node> holeList, Dictionary<Node, T> holeListPolygons, Node outerNode)
    {
        // Sort the hole vertices by x coordinate
        holeList.Sort(WrapperUtils.Create<Node>((Node pNodeA, Node pNodeB) =>
        {
            double diff = pNodeA.GetX() - pNodeB.GetX();
            if (diff == 0)
            {
                diff = pNodeA.GetY() - pNodeB.GetY();
                if (diff == 0)
                {
                    // same hole node
                    double a = Math.Min(pNodeA.previous.GetY(), pNodeA.next.GetY());
                    double b = Math.Min(pNodeB.previous.GetY(), pNodeB.next.GetY());
                    diff = a - b;
                }
            }

            return diff < 0 ? -1 : diff > 0 ? 1 : 0;
        }));
        // Process holes from left to right.
        for (int i = 0; i < holeList.Count; ++i)
        {
            // Eliminate hole triangles from the result set
            Node holeNode = holeList[i];
            double holeMinX, holeMaxX, holeMinY, holeMaxY;
            object h = holeListPolygons[holeNode];
            if (h is Polygon holePoly)
            {
                holeMinX = holePoly.minLon;
                holeMaxX = holePoly.maxLon;
                holeMinY = holePoly.minLat;
                holeMaxY = holePoly.maxLat;
            }
            else
            {
                XYPolygon xyholePoly = (XYPolygon)h;
                holeMinX = xyholePoly.minX;
                holeMaxX = xyholePoly.maxX;
                holeMinY = xyholePoly.minY;
                holeMaxY = xyholePoly.maxY;
            }

            Node result = EliminateHole(holeNode, outerNode, holeMinX, holeMaxX, holeMinY, holeMaxY);
            if (result != null)
            {
                // Filter the new polygon. The result node determines outerNode's position:
                // for leftmost shared vertex merges, it's at the bridge; otherwise at the original.
                outerNode = FilterPoints(result, result.next);
            }
            else
            {
                // we couldn't find a point to the left of the hole's leftmost point, the point
                // is not inside the polygon.
                string polygon;
                if (h is Polygon altholePoly)
                {
                    polygon = Polygon.VerticesToGeoJSON(altholePoly.GetPolyLats(), altholePoly.GetPolyLons());
                }
                else
                {
                    XYPolygon xyholePoly = (XYPolygon)h;
                    polygon = XYPolygon.VerticesToGeoJSON(xyholePoly.GetPolyX(), xyholePoly.GetPolyY());
                }

                if (polygon.Length > 100)
                {
                    polygon = polygon.Substring(0, 100) + "...";
                }

                throw new ArgumentException("Illegal hole detected: " + polygon);
            }
        }

        // Filter co-planar nodes and return a pointer to the list.
        return FilterPoints(outerNode, null);
    }

    /// <summary>
    /// Finds a bridge between vertices that connects a hole with an outer ring, links it, and returns
    /// a node to use as the new outerNode position, or null if no bridge was found.
    /// </summary>
    private static Node EliminateHole(Node holeNode, Node outerNode, double holeMinX, double holeMaxX, double holeMinY, double holeMaxY)
    {
        // Attempt to merge the hole using a common point between if it exists.
        Node mergeResult = MaybeMergeHoleWithSharedVertices(holeNode, outerNode, holeMinX, holeMaxX, holeMinY, holeMaxY);
        if (mergeResult != null)
        {
            return mergeResult;
        }

        // Attempt to find a logical bridge between the HoleNode and OuterNode.
        Node bridge = FetchHoleBridge(holeNode, outerNode);
        // Determine whether a hole bridge could be fetched.
        if (bridge != null)
        {
            // compute if the bridge overlaps with a polygon edge.
            bool fromPolygon = IsPointInLine(bridge, bridge.next, holeNode) || IsPointInLine(bridge, bridge.previous, holeNode) || IsPointInLine(holeNode, holeNode.next, bridge) || IsPointInLine(holeNode, holeNode.previous, bridge);
            // Split the resulting polygon.
            SplitPolygon(bridge, holeNode, fromPolygon);
            return outerNode;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Choose a common vertex between the polygon and the hole if it exists and merge them. Returns
    /// the bridge node for leftmost shared vertex merges (so the caller can update outerNode to the
    /// bridge position), outerNode for non-leftmost merges, or null if no shared vertex was found.
    /// </summary>
    private static Node MaybeMergeHoleWithSharedVertices(Node holeNode, Node outerNode, double holeMinX, double holeMaxX, double holeMinY, double holeMaxY)
    {
        // Attempt to find a common point between the HoleNode and OuterNode.
        Node sharedVertex = null;
        Node sharedVertexConnection = null;
        // Track the leftmost vertex match (holeNode is the leftmost vertex of the hole).
        // Use first-match in ring order for the leftmost case (matching earcut.js). When previous
        // bridge operations created multiple copies of a vertex, the first copy from outerNode
        // is the correct connection point for chained shared-vertex holes.
        Node leftmostSharedVertexConnection = null;
        Node next = outerNode;
        do
        {
            if (Rectangle.ContainsPoint(next.GetY(), next.GetX(), holeMinY, holeMaxY, holeMinX, holeMaxX))
            {
                Node newSharedVertex = GetSharedVertex(holeNode, next);
                if (newSharedVertex != null)
                {
                    // Check if this shared vertex is the leftmost point of the hole (holeNode)
                    if (IsVertexEquals(newSharedVertex, holeNode))
                    {
                        if (leftmostSharedVertexConnection == null)
                        {
                            leftmostSharedVertexConnection = next;
                        } // For leftmost, take first match only — don't use getSharedInsideVertex.
                    }

                    if (sharedVertex == null)
                    {
                        sharedVertex = newSharedVertex;
                        sharedVertexConnection = next;
                    }
                    else if (newSharedVertex.Equals(sharedVertex))
                    {
                        // Same vertex found again via different connection.
                        sharedVertexConnection = GetSharedInsideVertex(sharedVertex, sharedVertexConnection, next);
                    }
                }
            }

            next = next.next;
        }
        while (next != outerNode);
        // The leftmost vertex of the hole is a shared vertex. Prefer this connection point if it is
        // from a hole that was already merged (higher idx), as this maintains proper connectivity
        // for chained holes.
        if (leftmostSharedVertexConnection != null && leftmostSharedVertexConnection.idx >= sharedVertexConnection.idx)
        {
            SplitPolygon(leftmostSharedVertexConnection, holeNode, true);
            // When multiple copies of the shared vertex exist (from previous splitPolygon calls),
            // return the bridge node so the caller updates outerNode to the bridge position.
            // This ensures subsequent holes sharing the same vertex find the right copy.
            if (leftmostSharedVertexConnection != sharedVertexConnection)
            {
                return leftmostSharedVertexConnection;
            }

            return outerNode;
        }

        if (sharedVertex != null)
        {
            // Split the resulting polygon.
            SplitPolygon(sharedVertexConnection, sharedVertex, true);
            return outerNode;
        }

        return null;
    }

    /// <summary>
    /// Check if the provided vertex is in the polygon and return it
    /// </summary>
    private static Node GetSharedVertex(Node polygon, Node vertex)
    {
        Node next = polygon;
        do
        {
            if (IsVertexEquals(next, vertex))
            {
                return next;
            }

            next = next.next;
        }
        while (next != polygon);
        return null;
    }

    /// <summary>
    /// Choose the vertex that has a smaller angle with the hole vertex
    /// </summary>
    internal static Node GetSharedInsideVertex(Node holeVertex, Node candidateA, Node candidateB)
    {
        if (Asserts.Enabled && !(IsVertexEquals(holeVertex, candidateA) && IsVertexEquals(holeVertex, candidateB)))
            throw new InvalidOperationException("IsVertexEquals(holeVertex,candidateA)&&IsVertexEquals(holeVertex,candidateB)");
        // we are joining candidate.prevNode -> holeVertex.node -> holeVertex.nextNode.
        // A negative area means a convex angle. if both are convex/reflex choose the point of
        // minimum angle
        double a1 = Area(candidateA.previous.GetX(), candidateA.previous.GetY(), holeVertex.GetX(), holeVertex.GetY(), holeVertex.next.GetX(), holeVertex.next.GetY());
        double a2 = Area(candidateB.previous.GetX(), candidateB.previous.GetY(), holeVertex.GetX(), holeVertex.GetY(), holeVertex.next.GetX(), holeVertex.next.GetY());
        if (a1 < 0 != a2 < 0)
        {
            // one is convex, the other reflex, get the convex one
            return a1 < a2 ? candidateA : candidateB;
        }
        else
        {
            // both are convex / reflex, choose the smallest angle
            double angle1 = Angle(candidateA.previous, candidateA, holeVertex.next);
            double angle2 = Angle(candidateB.previous, candidateB, holeVertex.next);
            return angle1 < angle2 ? candidateA : candidateB;
        }
    }

    private static double Angle(Node a, Node b, Node c)
    {
        double ax = a.GetX() - b.GetX();
        double ay = a.GetY() - b.GetY();
        double cx = c.GetX() - b.GetX();
        double cy = c.GetY() - b.GetY();
        double dotProduct = ax * cx + ay * cy;
        double aLength = Math.Sqrt(ax * ax + ay * ay);
        double bLength = Math.Sqrt(cx * cx + cy * cy);
        return Math.Acos(dotProduct / (aLength * bLength));
    }

    /// <summary>
    /// <para>
    /// David Eberly's algorithm for finding a bridge between a hole and outer polygon
    /// </para>
    /// <para>
    /// see: http://www.geometrictools.com/Documentation/TriangulationByEarClipping.pdf
    /// </para>
    /// </summary>
    private static Node FetchHoleBridge(Node holeNode, Node outerNode)
    {
        Node p = outerNode;
        double qx = double.NegativeInfinity;
        double hx = holeNode.GetX();
        double hy = holeNode.GetY();
        Node connection = null;
        // 1. find a segment intersected by a ray from the hole's leftmost point to the left;
        // segment's endpoint with lesser x will be potential connection point
        {
            do
            {
                if (hy <= p.GetY() && hy >= p.next.GetY() && p.next.GetY() != p.GetY())
                {
                    double x = p.GetX() + (hy - p.GetY()) * (p.next.GetX() - p.GetX()) / (p.next.GetY() - p.GetY());
                    if (x <= hx && x > qx)
                    {
                        qx = x;
                        if (x == hx)
                        {
                            if (hy == p.GetY())
                                return p;
                            if (hy == p.next.GetY())
                                return p.next;
                        }

                        connection = p.GetX() < p.next.GetX() ? p : p.next;
                    }
                }

                p = p.next;
            }
            while (p != outerNode);
        }

        if (connection == null)
        {
            return null;
        }
        else if (hx == qx)
        {
            // hole touches outer segment; pick leftmost endpoint
            return connection;
        }

        // 2. look for points inside the triangle of hole point, segment intersection, and endpoint
        // its a valid connection iff there are no points found;
        // otherwise choose the point of the minimum angle with the ray as the connection point
        Node stop = connection;
        double mx = connection.GetX();
        double my = connection.GetY();
        double tanMin = double.PositiveInfinity;
        double tan;
        p = connection;
        do
        {
            if (hx >= p.GetX() && p.GetX() >= mx && hx != p.GetX() && PointInEar(p.GetX(), p.GetY(), hy < my ? hx : qx, hy, mx, my, hy < my ? qx : hx, hy))
            {
                // tangential
                tan = Math.Abs(hy - p.GetY()) / (hx - p.GetX());
                if ((tan < tanMin || (tan == tanMin && p.GetX() > connection.GetX())) && IsLocallyInside(p, holeNode))
                {
                    connection = p;
                    tanMin = tan;
                }
            }

            p = p.next;
        }
        while (p != stop);
        return connection;
    }

    /// <summary>
    /// Finds the left-most hole of a polygon ring. *
    /// </summary>
    private static Node FetchLeftmost(Node start)
    {
        Node node = start;
        Node leftMost = start;
        do
        {
            // Determine if the current node possesses a lesser X position.
            if (node.GetX() < leftMost.GetX() || (node.GetX() == leftMost.GetX() && node.GetY() < leftMost.GetY()))
            {
                // Maintain a reference to this Node.
                leftMost = node;
            }

            // Progress the search to the next node in the doubly-linked list.
            node = node.next;
        }
        while (node != start);
        // Return the node with the smallest X value.
        return leftMost;
    }

    /// <summary>
    /// Main ear slicing loop which triangulates the vertices of a polygon, provided as a doubly-linked
    /// list. *
    /// </summary>
    private static IList<Triangle> EarcutLinkedList(object polygon, Node currEar, IList<Triangle> tessellation, State state, bool mortonOptimized, IMonitor monitor, int depth)
    {
        do
        {
            if (currEar == null || currEar.previous == currEar.next)
            {
                return tessellation;
            }

            Node stop = currEar;
            Node prevNode;
            Node nextNode;
            // Iteratively slice ears
            do
            {
                NotifyMonitor(state, depth, monitor, currEar, tessellation);
                prevNode = currEar.previous;
                nextNode = currEar.next;
                // Determine whether the current triangle must be cut off.
                bool isReflex = Area(prevNode.GetX(), prevNode.GetY(), currEar.GetX(), currEar.GetY(), nextNode.GetX(), nextNode.GetY()) >= 0;
                if (isReflex == false && IsEar(currEar, mortonOptimized) == true)
                {
                    // Compute if edges belong to the polygon
                    bool abFromPolygon = prevNode.isNextEdgeFromPolygon;
                    bool bcFromPolygon = currEar.isNextEdgeFromPolygon;
                    bool caFromPolygon = IsEdgeFromPolygon(prevNode, nextNode, mortonOptimized);
                    // Return the triangulated data
                    tessellation.Add(new Triangle(prevNode, abFromPolygon, currEar, bcFromPolygon, nextNode, caFromPolygon));
                    // Remove the ear node.
                    RemoveNode(currEar, caFromPolygon);
                    // Skipping to the next node leaves fewer slither triangles.
                    currEar = nextNode.next;
                    stop = nextNode.next;
                    continue;
                }

                currEar = nextNode;
                // If the whole polygon has been iterated over and no more ears can be found.
                if (currEar == stop)
                {
                    switch (state)
                    {
                        case State.INIT:
                            // try filtering points and slicing again
                            currEar = FilterPoints(currEar, null);
                            state = State.CURE;
                            goto continueEarcut;
                        case State.CURE:
                            // if this didn't work, try curing all small self-intersections locally
                            currEar = CureLocalIntersections(currEar, tessellation, mortonOptimized);
                            state = State.SPLIT;
                            goto continueEarcut;
                        case State.SPLIT:
                            // as a last resort, try splitting the remaining polygon into two
                            if (SplitEarcut(polygon, currEar, tessellation, mortonOptimized, monitor, depth + 1) == false)
                            {
                                // we could not process all points. Tessellation failed
                                NotifyMonitor(state.Name() + "[FAILED]", monitor, currEar, tessellation);
                                throw new ArgumentException("Unable to Tessellate shape. Possible malformed shape detected.");
                            }

                            break;
                    }

                    break;
                }
            }
            while (currEar.previous != currEar.next);
            break;
        continueEarcut:;
        }
        while (true);
        // Return the calculated tessellation
        return tessellation;
    }

    /// <summary>
    /// Determines whether a polygon node forms a valid ear with adjacent nodes. *
    /// </summary>
    private static bool IsEar(Node ear, bool mortonOptimized)
    {
        if (mortonOptimized == true)
        {
            return MortonIsEar(ear);
        }

        // make sure there aren't other points inside the potential ear
        Node node = ear.next.next;
        while (node != ear.previous)
        {
            if (PointInEar(node.GetX(), node.GetY(), ear.previous.GetX(), ear.previous.GetY(), ear.GetX(), ear.GetY(), ear.next.GetX(), ear.next.GetY()) && Area(node.previous.GetX(), node.previous.GetY(), node.GetX(), node.GetY(), node.next.GetX(), node.next.GetY()) >= 0)
            {
                return false;
            }

            node = node.next;
        }

        return true;
    }

    /// <summary>
    /// Uses morton code for speed to determine whether or a polygon node forms a valid ear w/ adjacent
    /// nodes
    /// </summary>
    private static bool MortonIsEar(Node ear)
    {
        // triangle bbox (flip the bits so negative encoded values are < positive encoded values)
        int minTX = (int)(StrictMath.Min(StrictMath.Min(ear.previous.x, ear.x), ear.next.x) ^ 0x80000000);
        int minTY = (int)(StrictMath.Min(StrictMath.Min(ear.previous.y, ear.y), ear.next.y) ^ 0x80000000);
        int maxTX = (int)(StrictMath.Max(StrictMath.Max(ear.previous.x, ear.x), ear.next.x) ^ 0x80000000);
        int maxTY = (int)(StrictMath.Max(StrictMath.Max(ear.previous.y, ear.y), ear.next.y) ^ 0x80000000);
        // z-order range for the current triangle bbox;
        long minZ = BitUtil.Interleave(minTX, minTY);
        long maxZ = BitUtil.Interleave(maxTX, maxTY);
        // now make sure we don't have other points inside the potential ear;
        // look for points inside the triangle in both directions
        Node p = ear.previousZ;
        Node n = ear.nextZ;
        while (p != null && LongUtils.CompareUnsigned(p.morton, minZ) >= 0 && n != null && LongUtils.CompareUnsigned(n.morton, maxZ) <= 0)
        {
            if (p.idx != ear.previous.idx && p.idx != ear.next.idx && PointInEar(p.GetX(), p.GetY(), ear.previous.GetX(), ear.previous.GetY(), ear.GetX(), ear.GetY(), ear.next.GetX(), ear.next.GetY()) && Area(p.previous.GetX(), p.previous.GetY(), p.GetX(), p.GetY(), p.next.GetX(), p.next.GetY()) >= 0)
                return false;
            p = p.previousZ;
            if (n.idx != ear.previous.idx && n.idx != ear.next.idx && PointInEar(n.GetX(), n.GetY(), ear.previous.GetX(), ear.previous.GetY(), ear.GetX(), ear.GetY(), ear.next.GetX(), ear.next.GetY()) && Area(n.previous.GetX(), n.previous.GetY(), n.GetX(), n.GetY(), n.next.GetX(), n.next.GetY()) >= 0)
                return false;
            n = n.nextZ;
        }

        // first look for points inside the triangle in decreasing z-order
        while (p != null && LongUtils.CompareUnsigned(p.morton, minZ) >= 0)
        {
            if (p.idx != ear.previous.idx && p.idx != ear.next.idx && PointInEar(p.GetX(), p.GetY(), ear.previous.GetX(), ear.previous.GetY(), ear.GetX(), ear.GetY(), ear.next.GetX(), ear.next.GetY()) && Area(p.previous.GetX(), p.previous.GetY(), p.GetX(), p.GetY(), p.next.GetX(), p.next.GetY()) >= 0)
            {
                return false;
            }

            p = p.previousZ;
        }

        // then look for points in increasing z-order
        while (n != null && LongUtils.CompareUnsigned(n.morton, maxZ) <= 0)
        {
            if (n.idx != ear.previous.idx && n.idx != ear.next.idx && PointInEar(n.GetX(), n.GetY(), ear.previous.GetX(), ear.previous.GetY(), ear.GetX(), ear.GetY(), ear.next.GetX(), ear.next.GetY()) && Area(n.previous.GetX(), n.previous.GetY(), n.GetX(), n.GetY(), n.next.GetX(), n.next.GetY()) >= 0)
            {
                return false;
            }

            n = n.nextZ;
        }

        return true;
    }

    /// <summary>
    /// Iterate through all polygon nodes and remove small local self-intersections *
    /// </summary>
    private static Node CureLocalIntersections(Node startNode, IList<Triangle> tessellation, bool mortonOptimized)
    {
        Node node = startNode;
        Node nextNode;
        do
        {
            nextNode = node.next;
            Node a = node.previous;
            Node b = nextNode.next;
            // a self-intersection where edge (v[i-1],v[i]) intersects (v[i+1],v[i+2])
            if (IsVertexEquals(a, b) == false && LinesIntersect(a.GetX(), a.GetY(), node.GetX(), node.GetY(), nextNode.GetX(), nextNode.GetY(), b.GetX(), b.GetY()) && IsLocallyInside(a, b) && IsLocallyInside(b, a) && IsIntersectingPolygon(a, a.GetX(), a.GetY(), b.GetX(), b.GetY()) == false)
            {
                // compute edges from polygon
                bool abFromPolygon = (a.next == node) ? a.isNextEdgeFromPolygon : IsEdgeFromPolygon(a, node, mortonOptimized);
                bool bcFromPolygon = (node.next == b) ? node.isNextEdgeFromPolygon : IsEdgeFromPolygon(node, b, mortonOptimized);
                bool caFromPolygon = (b.next == a) ? b.isNextEdgeFromPolygon : IsEdgeFromPolygon(a, b, mortonOptimized);
                tessellation.Add(new Triangle(a, abFromPolygon, node, bcFromPolygon, b, caFromPolygon));
                // Return the triangulated vertices to the tessellation
                tessellation.Add(new Triangle(a, abFromPolygon, node, bcFromPolygon, b, caFromPolygon));
                // remove two nodes involved
                RemoveNode(node, caFromPolygon);
                RemoveNode(node.next, caFromPolygon);
                node = startNode = b;
            }

            node = node.next;
        }
        while (node != startNode);
        return node;
    }

    /// <summary>
    /// Attempt to split a polygon and independently triangulate each side. Return true if the polygon
    /// was split *
    /// </summary>
    private static bool SplitEarcut(object polygon, Node start, IList<Triangle> tessellation, bool mortonOptimized, IMonitor monitor, int depth)
    {
        // Search for a valid diagonal that divides the polygon into two.
        Node searchNode = start;
        do
        {
            Node nextNode = searchNode.next;
            Node diagonal = nextNode.next;
            while (diagonal != searchNode.previous)
            {
                if (searchNode.idx != diagonal.idx && IsValidDiagonal(searchNode, diagonal))
                {
                    // Split the polygon into two at the point of the diagonal
                    Node splitNode = SplitPolygon(searchNode, diagonal, IsEdgeFromPolygon(searchNode, diagonal, mortonOptimized));
                    // Filter the resulting polygon.
                    searchNode = FilterPoints(searchNode, searchNode.next);
                    splitNode = FilterPoints(splitNode, splitNode.next);
                    // Attempt to earcut both of the resulting polygons
                    if (mortonOptimized)
                    {
                        SortByMortonWithReset(searchNode);
                        SortByMortonWithReset(splitNode);
                    }

                    NotifyMonitorSplit(depth, monitor, searchNode, splitNode);
                    EarcutLinkedList(polygon, searchNode, tessellation, State.INIT, mortonOptimized, monitor, depth);
                    EarcutLinkedList(polygon, splitNode, tessellation, State.INIT, mortonOptimized, monitor, depth);
                    NotifyMonitorSplitEnd(depth, monitor);
                    // Finish the iterative search
                    return true;
                }

                diagonal = diagonal.next;
            }

            searchNode = searchNode.next;
        }
        while (searchNode != start);
        // if there is some area left, we failed
        return SignedArea(start, start) == 0;
    }

    /// <summary>
    /// Computes if edge defined by a and b overlaps with a polygon edge *
    /// </summary>
    private static void CheckIntersection(Node a, bool isMorton)
    {
        Node next = a.next;
        do
        {
            Node innerNext = next.next;
            if (isMorton)
            {
                MortonCheckIntersection(next, innerNext);
            }
            else
            {
                do
                {
                    CheckIntersectionPoint(next, innerNext);
                    innerNext = innerNext.next;
                }
                while (innerNext != next.previous);
            }

            next = next.next;
        }
        while (next != a.previous);
    }

    /// <summary>
    /// Uses morton code for speed to determine whether or not and edge defined by a and b overlaps
    /// with a polygon edge
    /// </summary>
    private static void MortonCheckIntersection(Node a, Node b)
    {
        // edge bbox (flip the bits so negative encoded values are < positive encoded values)
        int minTX = (int)(StrictMath.Min(a.x, a.next.x) ^ 0x80000000);
        int minTY = (int)(StrictMath.Min(a.y, a.next.y) ^ 0x80000000);
        int maxTX = (int)(StrictMath.Max(a.x, a.next.x) ^ 0x80000000);
        int maxTY = (int)(StrictMath.Max(a.y, a.next.y) ^ 0x80000000);
        // z-order range for the current edge;
        long minZ = BitUtil.Interleave(minTX, minTY);
        long maxZ = BitUtil.Interleave(maxTX, maxTY);
        // now make sure we don't have other points inside the potential ear;
        // look for points inside edge in both directions
        Node p = b.previousZ;
        Node n = b.nextZ;
        while (p != null && LongUtils.CompareUnsigned(p.morton, minZ) >= 0 && n != null && LongUtils.CompareUnsigned(n.morton, maxZ) <= 0)
        {
            CheckIntersectionPoint(p, a);
            p = p.previousZ;
            CheckIntersectionPoint(n, a);
            n = n.nextZ;
        }

        // first look for points inside the edge in decreasing z-order
        while (p != null && LongUtils.CompareUnsigned(p.morton, minZ) >= 0)
        {
            CheckIntersectionPoint(p, a);
            p = p.previousZ;
        }

        // then look for points in increasing z-order
        while (n != null && LongUtils.CompareUnsigned(n.morton, maxZ) <= 0)
        {
            CheckIntersectionPoint(n, a);
            n = n.nextZ;
        }
    }

    private static void CheckIntersectionPoint(Node a, Node b)
    {
        if (a == b)
        {
            return;
        }

        if (Math.Max(a.GetY(), a.next.GetY()) <= Math.Min(b.GetY(), b.next.GetY()) || Math.Min(a.GetY(), a.next.GetY()) >= Math.Max(b.GetY(), b.next.GetY()) || Math.Max(a.GetX(), a.next.GetX()) <= Math.Min(b.GetX(), b.next.GetX()) || Math.Min(a.GetX(), a.next.GetX()) >= Math.Max(b.GetX(), b.next.GetX()))
        {
            return;
        }

        if (LineCrossesLine(a.GetX(), a.GetY(), a.next.GetX(), a.next.GetY(), b.GetX(), b.GetY(), b.next.GetX(), b.next.GetY()))
        {
            // Line AB represented as a1x + b1y = c1
            double a1 = a.next.GetY() - a.GetY();
            double b1 = a.GetX() - a.next.GetX();
            double c1 = a1 * a.GetX() + b1 * a.GetY();
            // Line CD represented as a2x + b2y = c2
            double a2 = b.next.GetY() - b.GetY();
            double b2 = b.GetX() - b.next.GetX();
            double c2 = a2 * b.GetX() + b2 * b.GetY();
            double determinant = a1 * b2 - a2 * b1;
            if (Asserts.Enabled && !(determinant != 0))
                throw new InvalidOperationException("determinant!=0");
            double x = (b2 * c1 - b1 * c2) / determinant;
            double y = (a1 * c2 - a2 * c1) / determinant;
            throw new ArgumentException("Polygon self-intersection at lat=" + y + " lon=" + x);
        }

        if (a.isNextEdgeFromPolygon && b.isNextEdgeFromPolygon && LineOverlapLine(a.GetX(), a.GetY(), a.next.GetX(), a.next.GetY(), b.GetX(), b.GetY(), b.next.GetX(), b.next.GetY()))
        {
            throw new ArgumentException("Polygon ring self-intersection at lat=" + a.GetY() + " lon=" + a.GetX());
        }
    }

    /// <summary>
    /// Computes if edge defined by a and b overlaps with a polygon edge *
    /// </summary>
    private static bool IsEdgeFromPolygon(Node a, Node b, bool isMorton)
    {
        if (isMorton)
        {
            return IsMortonEdgeFromPolygon(a, b);
        }

        Node next = a;
        do
        {
            if (IsPointInLine(next, next.next, a) && IsPointInLine(next, next.next, b))
            {
                return next.isNextEdgeFromPolygon;
            }

            if (IsPointInLine(next, next.previous, a) && IsPointInLine(next, next.previous, b))
            {
                return next.previous.isNextEdgeFromPolygon;
            }

            next = next.next;
        }
        while (next != a);
        return false;
    }

    /// <summary>
    /// Uses morton code for speed to determine whether or not and edge defined by a and b overlaps
    /// with a polygon edge
    /// </summary>
    private static bool IsMortonEdgeFromPolygon(Node a, Node b)
    {
        // edge bbox (flip the bits so negative encoded values are < positive encoded values)
        int minTX = (int)(StrictMath.Min(a.x, b.x) ^ 0x80000000);
        int minTY = (int)(StrictMath.Min(a.y, b.y) ^ 0x80000000);
        int maxTX = (int)(StrictMath.Max(a.x, b.x) ^ 0x80000000);
        int maxTY = (int)(StrictMath.Max(a.y, b.y) ^ 0x80000000);
        // z-order range for the current edge;
        long minZ = BitUtil.Interleave(minTX, minTY);
        long maxZ = BitUtil.Interleave(maxTX, maxTY);
        // now make sure we don't have other points inside the potential ear;
        // look for points inside edge in both directions
        Node p = a.previousZ;
        Node n = a.nextZ;
        while (p != null && LongUtils.CompareUnsigned(p.morton, minZ) >= 0 && n != null && LongUtils.CompareUnsigned(n.morton, maxZ) <= 0)
        {
            if (IsPointInLine(p, p.next, a) && IsPointInLine(p, p.next, b))
            {
                return p.isNextEdgeFromPolygon;
            }

            if (IsPointInLine(p, p.previous, a) && IsPointInLine(p, p.previous, b))
            {
                return p.previous.isNextEdgeFromPolygon;
            }

            p = p.previousZ;
            if (IsPointInLine(n, n.next, a) && IsPointInLine(n, n.next, b))
            {
                return n.isNextEdgeFromPolygon;
            }

            if (IsPointInLine(n, n.previous, a) && IsPointInLine(n, n.previous, b))
            {
                return n.previous.isNextEdgeFromPolygon;
            }

            n = n.nextZ;
        }

        // first look for points inside the edge in decreasing z-order
        while (p != null && LongUtils.CompareUnsigned(p.morton, minZ) >= 0)
        {
            if (IsPointInLine(p, p.next, a) && IsPointInLine(p, p.next, b))
            {
                return p.isNextEdgeFromPolygon;
            }

            if (IsPointInLine(p, p.previous, a) && IsPointInLine(p, p.previous, b))
            {
                return p.previous.isNextEdgeFromPolygon;
            }

            p = p.previousZ;
        }

        // then look for points in increasing z-order
        while (n != null && LongUtils.CompareUnsigned(n.morton, maxZ) <= 0)
        {
            if (IsPointInLine(n, n.next, a) && IsPointInLine(n, n.next, b))
            {
                return n.isNextEdgeFromPolygon;
            }

            if (IsPointInLine(n, n.previous, a) && IsPointInLine(n, n.previous, b))
            {
                return n.previous.isNextEdgeFromPolygon;
            }

            n = n.nextZ;
        }

        return false;
    }

    private static bool IsPointInLine(Node a, Node b, Node point)
    {
        return IsPointInLine(a, b, point.GetX(), point.GetY());
    }

    /// <summary>
    /// returns true if the lon, lat point is collinear w/ the provided a and b point
    /// </summary>
    private static bool IsPointInLine(Node a, Node b, double lon, double lat)
    {
        double dxc = lon - a.GetX();
        double dyc = lat - a.GetY();
        double dxl = b.GetX() - a.GetX();
        double dyl = b.GetY() - a.GetY();
        if (dxc * dyl - dyc * dxl == 0)
        {
            if (Math.Abs(dxl) >= Math.Abs(dyl))
            {
                return dxl > 0 ? a.GetX() <= lon && lon <= b.GetX() : b.GetX() <= lon && lon <= a.GetX();
            }
            else
            {
                return dyl > 0 ? a.GetY() <= lat && lat <= b.GetY() : b.GetY() <= lat && lat <= a.GetY();
            }
        }

        return false;
    }

    /// <summary>
    /// Links two polygon vertices using a bridge. *
    /// </summary>
    private static Node SplitPolygon(Node a, Node b, bool edgeFromPolygon)
    {
        Node a2 = new Node(a);
        Node b2 = new Node(b);
        Node an = a.next;
        Node bp = b.previous;
        a.next = b;
        a.isNextEdgeFromPolygon = edgeFromPolygon;
        a.nextZ = b;
        b.previous = a;
        b.previousZ = a;
        a2.next = an;
        a2.nextZ = an;
        an.previous = a2;
        an.previousZ = a2;
        b2.next = a2;
        b2.isNextEdgeFromPolygon = edgeFromPolygon;
        b2.nextZ = a2;
        a2.previous = b2;
        a2.previousZ = b2;
        bp.next = b2;
        bp.nextZ = b2;
        return b2;
    }

    /// <summary>
    /// Determines whether a diagonal between two polygon nodes lies within a polygon interior. (This
    /// determines the validity of the ray.) *
    /// </summary>
    private static bool IsValidDiagonal(Node a, Node b)
    {
        if (a.next.idx == b.idx || a.previous.idx == b.idx || IsLocallyInside(a.previous, b) == false || IsLocallyInside(b.next, a) == false || IsCWPolygon(a, b) == false || IsCWPolygon(b, a) == false)
        {
            return false;
        }

        if (IsVertexEquals(a, b))
        {
            return true;
        }

        return IsLocallyInside(a, b) && IsLocallyInside(b, a) && MiddleInsert(a, a.GetX(), a.GetY(), b.GetX(), b.GetY()) && Area(a.previous.GetX(), a.previous.GetY(), a.GetX(), a.GetY(), b.GetX(), b.GetY()) != 0 && Area(a.GetX(), a.GetY(), b.GetX(), b.GetY(), b.next.GetX(), b.next.GetY()) != 0 && Area(a.next.GetX(), a.next.GetY(), a.GetX(), a.GetY(), b.GetX(), b.GetY()) != 0 && Area(a.GetX(), a.GetY(), b.GetX(), b.GetY(), b.previous.GetX(), b.previous.GetY()) != 0 && IsIntersectingPolygon(a, a.GetX(), a.GetY(), b.GetX(), b.GetY()) == false;
    }

    /// <summary>
    /// Determine whether the polygon defined between node start and node end is CW
    /// </summary>
    private static bool IsCWPolygon(Node start, Node end)
    {
        // The polygon must be CW
        return SignedArea(start, end) < 0;
    }

    /// <summary>
    /// Determine the signed area between node start and node end
    /// </summary>
    private static double SignedArea(Node start, Node end)
    {
        Node next = start;
        double windingSum = 0;
        do
        {
            // compute signed area
            windingSum += Area(next.GetX(), next.GetY(), next.next.GetX(), next.next.GetY(), end.GetX(), end.GetY());
            next = next.next;
        }
        while (next.next != end);
        return windingSum;
    }

    private static bool IsLocallyInside(Node a, Node b)
    {
        double area = Area(a.previous.GetX(), a.previous.GetY(), a.GetX(), a.GetY(), a.next.GetX(), a.next.GetY());
        if (area == 0)
        {
            // parallel
            return false;
        }
        else if (area < 0)
        {
            // if a is cw
            return Area(a.GetX(), a.GetY(), b.GetX(), b.GetY(), a.next.GetX(), a.next.GetY()) >= 0 && Area(a.GetX(), a.GetY(), a.previous.GetX(), a.previous.GetY(), b.GetX(), b.GetY()) >= 0;
        }
        else
        {
            // ccw
            return Area(a.GetX(), a.GetY(), b.GetX(), b.GetY(), a.previous.GetX(), a.previous.GetY()) <= 0 || Area(a.GetX(), a.GetY(), a.next.GetX(), a.next.GetY(), b.GetX(), b.GetY()) <= 0;
        }
    }

    /// <summary>
    /// Determine whether the middle point of a polygon diagonal is contained within the polygon
    /// </summary>
    private static bool MiddleInsert(Node start, double x0, double y0, double x1, double y1)
    {
        Node node = start;
        Node nextNode;
        bool lIsInside = false;
        double lDx = (x0 + x1) / 2.0F;
        double lDy = (y0 + y1) / 2.0F;
        do
        {
            nextNode = node.next;
            if (node.GetY() > lDy != nextNode.GetY() > lDy && lDx < (nextNode.GetX() - node.GetX()) * (lDy - node.GetY()) / (nextNode.GetY() - node.GetY()) + node.GetX())
            {
                lIsInside = !lIsInside;
            }

            node = node.next;
        }
        while (node != start);
        return lIsInside;
    }

    /// <summary>
    /// Determines if the diagonal of a polygon is intersecting with any polygon elements. *
    /// </summary>
    private static bool IsIntersectingPolygon(Node start, double x0, double y0, double x1, double y1)
    {
        Node node = start;
        Node nextNode;
        do
        {
            nextNode = node.next;
            if (IsVertexEquals(node, x0, y0) == false && IsVertexEquals(node, x1, y1) == false)
            {
                if (LinesIntersect(node.GetX(), node.GetY(), nextNode.GetX(), nextNode.GetY(), x0, y0, x1, y1))
                {
                    return true;
                }
            }

            node = nextNode;
        }
        while (node != start);
        return false;
    }

    /// <summary>
    /// Determines whether two line segments intersect. *
    /// </summary>
    public static bool LinesIntersect(double aX0, double aY0, double aX1, double aY1, double bX0, double bY0, double bX1, double bY1)
    {
        return (Area(aX0, aY0, aX1, aY1, bX0, bY0) > 0) != (Area(aX0, aY0, aX1, aY1, bX1, bY1) > 0) && (Area(bX0, bY0, bX1, bY1, aX0, aY0) > 0) != (Area(bX0, bY0, bX1, bY1, aX1, aY1) > 0);
    }

    /// <summary>
    /// Interlinks polygon nodes in Z-Order. It reset the values on the z values*
    /// </summary>
    private static void SortByMortonWithReset(Node start)
    {
        Node next = start;
        do
        {
            next.previousZ = next.previous;
            next.nextZ = next.next;
            next = next.next;
        }
        while (next != start);
        SortByMorton(start);
    }

    /// <summary>
    /// Interlinks polygon nodes in Z-Order. *
    /// </summary>
    private static void SortByMorton(Node start)
    {
        start.previousZ.nextZ = null;
        start.previousZ = null;
        // Sort the generated ring using Z ordering.
        TathamSort(start);
    }

    /// <summary>
    /// Simon Tatham's doubly-linked list O(n log n) mergesort see:
    /// http://www.chiark.greenend.org.uk/~sgtatham/algorithms/listsort.html
    /// </summary>
    private static void TathamSort(Node list)
    {
        Node p, q, e, tail;
        int i, numMerges, pSize, qSize;
        int inSize = 1;
        if (list == null)
        {
            return;
        }

        do
        {
            p = list;
            list = null;
            tail = null;
            // count number of merges in this pass
            numMerges = 0;
            while (p != null)
            {
                ++numMerges;
                // step 'insize' places along from p
                q = p;
                for (i = 0, pSize = 0; i < inSize && q != null; ++i, ++pSize, q = q.nextZ)
                {
                }

                // if q hasn't fallen off end, we have two lists to merge
                qSize = inSize;
                // now we have two lists; merge
                while (pSize > 0 || (qSize > 0 && q != null))
                {
                    if (pSize != 0 && (qSize == 0 || q == null || LongUtils.CompareUnsigned(p.morton, q.morton) <= 0))
                    {
                        e = p;
                        p = p.nextZ;
                        --pSize;
                    }
                    else
                    {
                        e = q;
                        q = q.nextZ;
                        --qSize;
                    }

                    if (tail != null)
                    {
                        tail.nextZ = e;
                    }
                    else
                    {
                        list = e;
                    }

                    // maintain reverse pointers
                    e.previousZ = tail;
                    tail = e;
                }

                // now p has stepped 'insize' places along, and q has too
                p = q;
            }

            tail.nextZ = null;
            inSize *= 2;
        }
        while (numMerges > 1);
    }

    /// <summary>
    /// Eliminate colinear/duplicate points from the doubly linked list
    /// </summary>
    private static Node FilterPoints(Node start, Node end)
    {
        if (start == null)
        {
            return start;
        }

        if (end == null)
        {
            end = start;
        }

        Node node = start;
        Node nextNode;
        Node prevNode;
        bool continueIteration;
        do
        {
            continueIteration = false;
            nextNode = node.next;
            prevNode = node.previous;
            // we can filter points when:
            // 1. they are the same
            // 2.- each one starts and ends in each other
            // 3.- they are collinear and both edges have the same value in .isNextEdgeFromPolygon
            // 4.-  they are collinear and second edge returns over the first edge
            if (IsVertexEquals(node, nextNode) || IsVertexEquals(prevNode, nextNode) || ((prevNode.isNextEdgeFromPolygon == node.isNextEdgeFromPolygon || IsPointInLine(prevNode, node, nextNode.GetX(), nextNode.GetY())) && Area(prevNode.GetX(), prevNode.GetY(), node.GetX(), node.GetY(), nextNode.GetX(), nextNode.GetY()) == 0))
            {
                // Remove the node
                RemoveNode(node, prevNode.isNextEdgeFromPolygon);
                node = end = prevNode;
                if (node == nextNode)
                {
                    break;
                }

                continueIteration = true;
            }
            else
            {
                node = nextNode;
            }
        }
        while (continueIteration || node != end);
        return end;
    }

    /// <summary>
    /// Creates a node and optionally links it with a previous node in a circular doubly-linked list
    /// </summary>
    private static Node InsertNode(double[] x, double[] y, int index, int vertexIndex, Node lastNode, bool isGeo)
    {
        Node node = new Node(x, y, index, vertexIndex, isGeo);
        if (lastNode == null)
        {
            node.previous = node;
            node.previousZ = node;
            node.next = node;
            node.nextZ = node;
        }
        else
        {
            node.next = lastNode.next;
            node.nextZ = lastNode.next;
            node.previous = lastNode;
            node.previousZ = lastNode;
            lastNode.next.previous = node;
            lastNode.nextZ.previousZ = node;
            lastNode.next = node;
            lastNode.nextZ = node;
        }

        return node;
    }

    /// <summary>
    /// Removes a node from the doubly linked list
    /// </summary>
    private static void RemoveNode(Node node, bool edgeFromPolygon)
    {
        node.next.previous = node.previous;
        node.previous.next = node.next;
        node.previous.isNextEdgeFromPolygon = edgeFromPolygon;
        if (node.previousZ != null)
        {
            node.previousZ.nextZ = node.nextZ;
        }

        if (node.nextZ != null)
        {
            node.nextZ.previousZ = node.previousZ;
        }
    }

    /// <summary>
    /// Determines if two point vertices are equal. *
    /// </summary>
    private static bool IsVertexEquals(Node a, Node b)
    {
        return IsVertexEquals(a, b.GetX(), b.GetY());
    }

    /// <summary>
    /// Determines if two point vertices are equal. *
    /// </summary>
    private static bool IsVertexEquals(Node a, double x, double y)
    {
        return a.GetX() == x && a.GetY() == y;
    }

    /// <summary>
    /// Compute signed area of triangle, negative means convex angle and positive reflex angle.
    /// </summary>
    private static double Area(double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return (bY - aY) * (cX - bX) - (bX - aX) * (cY - bY);
    }

    /// <summary>
    /// Compute whether point is in a candidate ear
    /// </summary>
    private static bool PointInEar(double x, double y, double ax, double ay, double bx, double by, double cx, double cy)
    {
        return (cx - x) * (ay - y) - (ax - x) * (cy - y) >= 0 && (ax - x) * (by - y) - (bx - x) * (ay - y) >= 0 && (bx - x) * (cy - y) - (cx - x) * (by - y) >= 0;
    }

    /// <summary>
    /// Implementation of this interface will receive calls with internal data at each step of the
    /// triangulation algorithm. This is of use for debugging complex cases, as well as gaining insight
    /// into the way the algorithm works. Data provided includes a status string containing the current
    /// mode, list of points representing the current linked-list of internal nodes used for
    /// triangulation, and a list of triangles so far created by the algorithm.
    /// </summary>
    public interface IMonitor
    {
        internal static string FAILED = "FAILED";
        internal static string COMPLETED = "COMPLETED";
        /// <summary>
        /// Each loop of the main earclip algorithm will call this with the current state
        /// </summary>
        void CurrentState(string status, IList<Point> points, IList<Triangle> tessellation);
        /// <summary>
        /// When a new polygon split is entered for mode=SPLIT, this is called.
        /// </summary>
        void StartSplit(string status, IList<Point> leftPolygon, IList<Point> rightPolygon);
        /// <summary>
        /// When a polygon split is completed, this is called.
        /// </summary>
        void EndSplit(string status);
    }

    private static IList<Point> GetPoints(Node start)
    {
        Node node = start;
        List<Point> points = new List<Point>();
        do
        {
            points.Add(new Point(node.GetY(), node.GetX()));
            node = node.next;
        }
        while (node != start);
        return points;
    }

    private static void NotifyMonitorSplit(int depth, IMonitor monitor, Node searchNode, Node diagonalNode)
    {
        if (monitor != null)
        {
            if (searchNode == null || diagonalNode == null)
                throw new InvalidOperationException("Invalid split provided to monitor");
            monitor.StartSplit("SPLIT[" + depth + "]", GetPoints(searchNode), GetPoints(diagonalNode));
        }
    }

    private static void NotifyMonitorSplitEnd(int depth, IMonitor monitor)
    {
        if (monitor != null)
        {
            monitor.EndSplit("SPLIT[" + depth + "]");
        }
    }

    private static void NotifyMonitor(State state, int depth, IMonitor monitor, Node start, IList<Triangle> tessellation)
    {
        if (monitor != null)
        {
            NotifyMonitor(state.Name() + (depth == 0 ? "" : "[" + depth + "]"), monitor, start, tessellation);
        }
    }

    private static void NotifyMonitor(string status, IMonitor monitor, Node start, IList<Triangle> tessellation)
    {
        if (monitor != null)
        {
            if (start == null)
            {
                monitor.CurrentState(status, null, tessellation);
            }
            else
            {
                monitor.CurrentState(status, GetPoints(start), tessellation);
            }
        }
    }

    /// <summary>
    /// Circular Doubly-linked list used for polygon coordinates
    /// </summary>
    internal class Node
    {
        // node index in the linked list
        internal readonly int idx;
        // vertex index in the polygon
        private readonly int vrtxIdx;
        // reference to the polygon for lat/lon values;
        private readonly double[] polyX;
        private readonly double[] polyY;
        // encoded x value
        internal readonly int x;
        // encoded y value
        internal readonly int y;
        // morton code for sorting
        internal readonly long morton;
        // previous node
        internal Node previous;
        // next node
        internal Node next;
        // previous z node
        internal Node previousZ;
        // next z node
        internal Node nextZ;
        // if the edge from this node to the next node is part of the polygon edges
        internal bool isNextEdgeFromPolygon;
        internal Node(double[] x, double[] y, int index, int vertexIndex, bool isGeo)
        {
            this.idx = index;
            this.vrtxIdx = vertexIndex;
            this.polyX = x;
            this.polyY = y;
            // casting to float is safe as original values for non-geo are represented as floats
            this.y = isGeo ? EncodeLatitude(polyY[vrtxIdx]) : XYEncodingUtils.Encode((float)polyY[vrtxIdx]);
            this.x = isGeo ? EncodeLongitude(polyX[vrtxIdx]) : XYEncodingUtils.Encode((float)polyX[vrtxIdx]);
            this.morton = BitUtil.Interleave((int)(this.x ^ 0x80000000), (int)(this.y ^ 0x80000000));
            this.previous = null;
            this.next = null;
            this.previousZ = null;
            this.nextZ = null;
            this.isNextEdgeFromPolygon = true;
        }

        /// <summary>
        /// simple deep copy constructor
        /// </summary>
        internal Node(Node other)
        {
            this.idx = other.idx;
            this.vrtxIdx = other.vrtxIdx;
            this.polyX = other.polyX;
            this.polyY = other.polyY;
            this.morton = other.morton;
            this.x = other.x;
            this.y = other.y;
            this.previous = other.previous;
            this.next = other.next;
            this.previousZ = other.previousZ;
            this.nextZ = other.nextZ;
            this.isNextEdgeFromPolygon = other.isNextEdgeFromPolygon;
        }

        /// <summary>
        /// get the x value
        /// </summary>
        public virtual double GetX()
        {
            return polyX[vrtxIdx];
        }

        /// <summary>
        /// get the y value
        /// </summary>
        public virtual double GetY()
        {
            return polyY[vrtxIdx];
        }

        public override string ToString()
        {
            StringBuilder builder = new StringBuilder();
            if (this.previous == null)
                builder.Append("||-");
            else
                builder.Append(this.previous.idx).Append(" <- ");
            builder.Append(this.idx);
            if (this.next == null)
                builder.Append(" -||");
            else
                builder.Append(" -> ").Append(this.next.idx);
            return builder.ToString();
        }
    }

    /// <summary>
    /// Triangle in the tessellated mesh
    /// </summary>
    public sealed class Triangle
    {
        internal Node[] vertex;
        internal bool[] edgeFromPolygon;
        internal Triangle(Node a, bool isABfromPolygon, Node b, bool isBCfromPolygon, Node c, bool isCAfromPolygon)
        {
            this.vertex = new Node[]
            {
                a,
                b,
                c
            };
            this.edgeFromPolygon = new bool[]
            {
                isABfromPolygon,
                isBCfromPolygon,
                isCAfromPolygon
            };
        }

        /// <summary>
        /// get quantized x value for the given vertex
        /// </summary>
        public int GetEncodedX(int vertex)
        {
            return this.vertex[vertex].x;
        }

        /// <summary>
        /// get quantized y value for the given vertex
        /// </summary>
        public int GetEncodedY(int vertex)
        {
            return this.vertex[vertex].y;
        }

        /// <summary>
        /// get y value for the given vertex
        /// </summary>
        public double GetY(int vertex)
        {
            return this.vertex[vertex].GetY();
        }

        /// <summary>
        /// get x value for the given vertex
        /// </summary>
        public double GetX(int vertex)
        {
            return this.vertex[vertex].GetX();
        }

        /// <summary>
        /// get if edge is shared with the polygon for the given edge
        /// </summary>
        public bool IsEdgefromPolygon(int startVertex)
        {
            return edgeFromPolygon[startVertex];
        }

        /// <summary>
        /// pretty print the triangle vertices
        /// </summary>
        public override string ToString()
        {
            string result = vertex[0].x + ", " + vertex[0].y + " [" + JavaText.Format(edgeFromPolygon[0]) + "] " + vertex[1].x + ", " + vertex[1].y + " [" + JavaText.Format(edgeFromPolygon[1]) + "] " + vertex[2].x + ", " + vertex[2].y + " [" + JavaText.Format(edgeFromPolygon[2]) + "]";
            return result;
        }
    }
}
