using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Documents.ShapeField.DecodedTriangle;
using static Lucene.Index.PointValues;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A binary doc values format representation for <see cref="LatLonShape"/> and <see cref="XYShape"/>
/// </para>
/// <para>
/// Note that this class cannot be instantiated directly due to different encodings <c>Lucene.Geo.XYEncodingUtils</c> and <c>Lucene.Geo.GeoEncodingUtils</c>
/// </para>
/// <para>
/// Concrete Implementations include: <see cref="LatLonShapeDocValues"/> and <see cref="XYShapeDocValues"/>
/// </para>
/// <para>
/// ShapeDocValues also does not support Multi Geometries because the area of the original
/// geometries must be included to compute an accurate centroid. To support multi geometries binary
/// doc values will need to be updated to support multi values (see: <c>Lucene.Index.NumericDocValues</c> and <c>Lucene.Index.SortedNumericDocValues</c>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ShapeDocValues
{
    /// <summary>
    /// doc value format version; used to support bwc for any encoding changes
    /// </summary>
    protected static readonly byte VERSION = 0;
    /// <summary>
    /// the binary doc value
    /// </summary>
    private readonly BytesRef data;
    /// <summary>
    /// the geometry comparator used to check relations
    /// </summary>
    internal readonly ShapeComparator shapeComparator;
    /// <summary>
    /// the centroid of the shape docvalue
    /// </summary>
    protected readonly Geometry centroid;
    /// <summary>
    /// the bounding box of the shape docvalue
    /// </summary>
    protected readonly Geometry boundingBox;
    /// <summary>
    /// Creates a <see cref="ShapeDocValues"/> instance from a shape tessellation
    /// </summary>
    /// <param name="tessellation">The tessellation (must not be null)</param>
    internal ShapeDocValues(IList<ShapeField.DecodedTriangle> tessellation)
    {
        this.data = ComputeBinaryValue(tessellation);
        try
        {
            this.shapeComparator = new ShapeComparator(this, this.data);
        }
        catch (IOException e)
        {
            throw new ArgumentException("unable to read binary shape doc value field. ", e);
        }

        this.centroid = ComputeCentroid();
        this.boundingBox = ComputeBoundingBox();
    }

    /// <summary>
    /// Creates a <c>ShapeDocValues</c> instance from a given serialized value
    /// </summary>
    internal ShapeDocValues(BytesRef binaryValue)
    {
        this.data = binaryValue;
        try
        {
            this.shapeComparator = new ShapeComparator(this, this.data);
        }
        catch (IOException e)
        {
            throw new ArgumentException("unable to read binary shape doc value field. ", e);
        }

        this.centroid = ComputeCentroid();
        this.boundingBox = ComputeBoundingBox();
    }

    /// <summary>
    /// returns the encoded doc values field as a <see cref="BytesRef"/>
    /// </summary>
    internal virtual BytesRef BinaryValue()
    {
        return this.data;
    }

    /// <summary>
    /// Returns the number of terms (tessellated triangles) for this shape
    /// </summary>
    public virtual int NumberOfTerms()
    {
        return shapeComparator.NumberOfTerms();
    }

    /// <summary>
    /// returns the min x value for the shape's bounding box
    /// </summary>
    public virtual int GetEncodedMinX()
    {
        return shapeComparator.GetMinX();
    }

    /// <summary>
    /// returns the min y value for the shape's bounding box
    /// </summary>
    public virtual int GetEncodedMinY()
    {
        return shapeComparator.GetMinY();
    }

    /// <summary>
    /// returns the max x value for the shape's bounding box
    /// </summary>
    public virtual int GetEncodedMaxX()
    {
        return shapeComparator.GetMaxX();
    }

    /// <summary>
    /// returns the max y value for the shape's bounding box
    /// </summary>
    public virtual int GetEncodedMaxY()
    {
        return shapeComparator.GetMaxY();
    }

    /// <summary>
    /// Retrieves the encoded x centroid location for the geometry(s)
    /// </summary>
    protected virtual int GetEncodedCentroidX()
    {
        return shapeComparator.GetCentroidX();
    }

    /// <summary>
    /// Retrieves the encoded y centroid location for the geometry(s)
    /// </summary>
    protected virtual int GetEncodedCentroidY()
    {
        return shapeComparator.GetCentroidY();
    }

    /// <summary>
    /// Retrieves the highest dimensional type (POINT, LINE, TRIANGLE) for computing the geometry(s)
    /// centroid
    /// </summary>
    public virtual ShapeField.DecodedTriangle.TYPE GetHighestDimension()
    {
        return shapeComparator.GetHighestDimension();
    }

    private BytesRef ComputeBinaryValue(IList<ShapeField.DecodedTriangle> tessellation)
    {
        try
        {
            // dfs order serialization
            IList<TreeNode> dfsSerialized = new List<TreeNode>(tessellation.Count);
            BuildTree(tessellation, dfsSerialized);
            Writer w = new Writer(this, dfsSerialized);
            return w.GetBytesRef();
        }
        catch (IOException e)
        {
            throw new Exception("Internal error building LatLonShapeDocValues. Got ", e);
        }
    }

    /// <summary>
    /// Creates a geometry query for shape docvalues
    /// </summary>
    public static Query NewGeometryQuery(string field, ShapeField.QueryRelation relation, params object[] geometries)
    {
        return null; // TODO
                     //  return new ShapeDocValuesQuery(field, relation, geometries);
    }

    public virtual PointValues.Relation Relate(IComponent2D component)
    {
        return shapeComparator.Relate(component);
    }

    protected interface IEncoder
    {
        int EncodeX(double x);
        int EncodeY(double y);
        double DecodeX(int encoded);
        double DecodeY(int encoded);
    }

    protected abstract IEncoder GetEncoder();
    protected abstract Geometry ComputeCentroid();
    protected abstract Geometry ComputeBoundingBox();
    public abstract Geometry GetCentroid();
    public abstract Geometry GetBoundingBox();
    /// <summary>
    /// main entry point to build the tessellation tree *
    /// </summary>
    private TreeNode BuildTree(IList<ShapeField.DecodedTriangle> tessellation, IList<TreeNode> dfsSerialized)
    {
        if (tessellation.Count == 1)
        {
            ShapeField.DecodedTriangle t = tessellation[0];
            TreeNode node = new TreeNode(this, t);
            if (t.type == TYPE.LINE)
            {
                if (node.length != 0)
                {
                    node.midX /= node.length;
                    node.midY /= node.length;
                }
            }
            else if (t.type == TYPE.TRIANGLE)
            {
                if (node.signedArea != 0)
                {
                    node.midX /= node.signedArea;
                    node.midY /= node.signedArea;
                }
            }

            node.highestType = t.type;
            dfsSerialized.Add(node);
            return node;
        }

        TreeNode[] triangles = new TreeNode[tessellation.Count];
        int i = 0;
        int minY = int.MaxValue;
        int minX = int.MaxValue;
        int maxY = int.MinValue;
        int maxX = int.MinValue;
        // running stats for computing centroid
        double totalSignedArea = 0;
        double totalLength = 0;
        double numXPnt = 0;
        double numYPnt = 0;
        double numXLin = 0;
        double numYLin = 0;
        double numXPly = 0;
        double numYPly = 0;
        ShapeField.DecodedTriangle.TYPE highestType = TYPE.POINT;
        foreach (ShapeField.DecodedTriangle t in tessellation)
        {
            TreeNode node = new TreeNode(this, t);
            triangles[i++] = node;
            // compute the bbox values up front
            minY = Math.Min(minY, node.minY);
            minX = Math.Min(minX, node.minX);
            maxY = Math.Max(maxY, node.maxY);
            maxX = Math.Max(maxX, node.maxX);
            // compute the running centroid stats
            // non-zero if any components are triangles
            totalSignedArea += node.signedArea;
            // non-zero if any components are line segments
            totalLength += node.length;
            if (t.type == TYPE.POINT)
            {
                numXPnt += node.midX;
                numYPnt += node.midY;
            }
            else if (t.type == TYPE.LINE)
            {
                if (highestType == TYPE.POINT)
                {
                    highestType = TYPE.LINE;
                }

                numXLin += node.midX;
                numYLin += node.midY;
            }
            else
            {
                if (highestType != TYPE.TRIANGLE)
                {
                    highestType = TYPE.TRIANGLE;
                }

                numXPly += node.midX;
                numYPly += node.midY;
            }
        }

        TreeNode root = CreateTree(triangles, 0, triangles.Length - 1, false, null, dfsSerialized);
        // pull up min values for the root node so the bbox is consistent
        root.minY = minY;
        root.minX = minX;
        // set the highest dimensional type
        root.highestType = highestType;
        // compute centroid values for the root node so the centroid is consistent
        if (highestType == TYPE.POINT)
        {
            root.midX = numXPnt / i;
            root.midY = numYPnt / i;
        }
        else if (highestType == TYPE.LINE)
        {
            // numerator is sum of segment midPoints times segment length
            // divide by total length per
            // https://www.ae.msstate.edu/vlsm/shape/centroid_of_a_line/straight.htm
            root.midX = numXLin;
            root.midY = numYLin;
            if (totalLength != 0)
            {
                root.midX /= totalLength;
                root.midY /= totalLength;
            }
        }
        else
        {
            // numerator is sum of triangle centroids times triangle signed area
            // divide by total signed area per http://www.faqs.org/faqs/graphics/algorithms-faq/
            root.midX = numXPly;
            root.midY = numYPly;
            if (totalSignedArea != 0)
            {
                root.midX /= totalSignedArea;
                root.midY /= totalSignedArea;
            }
        }

        return root;
    }

    /// <summary>
    /// creates the tree
    /// </summary>
    private TreeNode CreateTree(TreeNode[] triangles, int low, int high, bool splitX, TreeNode parent, IList<TreeNode> dfsSerialized)
    {
        if (low > high)
        {
            return null;
        }

        // add midpoint
        int mid = (low + high) >>> 1;
        if (low < high)
        {
            IComparer<TreeNode> comparator = splitX ? Comparator.ComparingInt((TreeNode left) => left.minX).ThenComparingInt((TreeNode left) => left.maxX) : Comparator.ComparingInt((TreeNode left) => left.minY).ThenComparingInt((TreeNode left) => left.maxY);
            ArrayUtil.Select(triangles, low, high + 1, mid, comparator);
        }

        TreeNode newNode = triangles[mid];
        dfsSerialized.Add(newNode);
        // set parent
        newNode.parent = parent;
        // add children
        newNode.left = CreateTree(triangles, low, mid - 1, !splitX, newNode, dfsSerialized);
        newNode.right = CreateTree(triangles, mid + 1, high, !splitX, newNode, dfsSerialized);
        // pull up values to this node
        if (newNode.left != null)
        {
            newNode.minX = Math.Min(newNode.minX, newNode.left.minX);
            newNode.minY = Math.Min(newNode.minY, newNode.left.minY);
            newNode.maxX = Math.Max(newNode.maxX, newNode.left.maxX);
            newNode.maxY = Math.Max(newNode.maxY, newNode.left.maxY);
        }

        if (newNode.right != null)
        {
            newNode.minX = Math.Min(newNode.minX, newNode.right.minX);
            newNode.minY = Math.Min(newNode.minY, newNode.right.minY);
            newNode.maxX = Math.Max(newNode.maxX, newNode.right.maxX);
            newNode.maxY = Math.Max(newNode.maxY, newNode.right.maxY);
        }

        // adjust byteSize based on new parent bbox values
        if (newNode.left != null)
        {
            // bounding box size
            newNode.left.byteSize += VLongSize((long)newNode.maxX - newNode.left.minX);
            newNode.left.byteSize += VLongSize((long)newNode.maxY - newNode.left.minY);
            newNode.left.byteSize += VLongSize((long)newNode.maxX - newNode.left.maxX);
            newNode.left.byteSize += VLongSize((long)newNode.maxY - newNode.left.maxY);
            // component size
            newNode.left.byteSize += ComputeComponentSize(newNode.left, newNode.maxX, newNode.maxY);
            // include byte size (if needed to be skipped)
            newNode.byteSize += VIntSize(newNode.left.byteSize) + newNode.left.byteSize;
        }

        if (newNode.right != null)
        {
            // bounding box size
            newNode.right.byteSize += VLongSize((long)newNode.maxX - newNode.right.minX);
            newNode.right.byteSize += VLongSize((long)newNode.maxY - newNode.right.minY);
            newNode.right.byteSize += VLongSize((long)newNode.maxX - newNode.right.maxX);
            newNode.right.byteSize += VLongSize((long)newNode.maxY - newNode.right.maxY);
            // component size
            newNode.right.byteSize += ComputeComponentSize(newNode.right, newNode.maxX, newNode.maxY);
            // include byte size (if needed to be skipped)
            newNode.byteSize += VIntSize(newNode.right.byteSize) + newNode.right.byteSize;
        }

        return newNode;
    }

    private int ComputeComponentSize(TreeNode node, int maxX, int maxY)
    {
        int size = 0;
        ShapeField.DecodedTriangle t = node.triangle;
        size += VLongSize((long)maxX - t.aX);
        size += VLongSize((long)maxY - t.aY);
        if (t.type == TYPE.LINE || t.type == TYPE.TRIANGLE)
        {
            size += VLongSize((long)maxX - t.bX);
            size += VLongSize((long)maxY - t.bY);
        }

        if (t.type == TYPE.TRIANGLE)
        {
            size += VLongSize((long)maxX - t.cX);
            size += VLongSize((long)maxY - t.cY);
        }

        return size;
    }

    /// <summary>
    /// <para>
    /// Builds an in memory binary tree of tessellated triangles. This logic comes from <c>lucene.geo.ComponentTree</c> which originated from <c>lucene.geo.EdgeTree</c>
    /// </para>
    /// <para>
    /// The tree is serialized on disk in a variable format which becomes a compressed
    /// representation of the doc value format for the Geometry Component Tree
    /// </para>
    /// </summary>
    private sealed class TreeNode
    {
        /// <summary>
        /// the triangle for this tree node
        /// </summary>
        internal readonly ShapeField.DecodedTriangle triangle;
        /// <summary>
        /// centroid running stats (in encoded space) for this tree node
        /// </summary>
        internal double midX;
        internal double midY;
        internal readonly double signedArea; // Units are encoded space. This is only used to compute centroid
        // in encoded space. DO NOT USE THIS FOR GEOGRAPHICAL SPATIAL AREA
        // triangles are guaranteed CCW so this will always be positive
        // unless the component is a point or line
        // Units are encoded space. This is only used to compute centroid
        internal readonly double length;
        // in encoded space. DO NOT USE THIS FOR GEOGRAPHICAL DISTANCE
        // this will always be positive unless the component is a
        // point or triangle
        // the highest dimensional type
        internal ShapeField.DecodedTriangle.TYPE highestType;
        /// <summary>
        /// the bounding box for the tree
        /// </summary>
        internal int minX;
        internal int maxX;
        internal int minY;
        internal int maxY;
        // left and right branch
        internal TreeNode left;
        internal TreeNode right;
        internal TreeNode parent;
        // header size is one byte; remaining is accumulated on construction
        internal int byteSize = 1;
        internal TreeNode(ShapeDocValues pclass, ShapeField.DecodedTriangle t)
        {
            this.minX = StrictMath.Min(StrictMath.Min(t.aX, t.bX), t.cX);
            this.minY = StrictMath.Min(StrictMath.Min(t.aY, t.bY), t.cY);
            this.maxX = StrictMath.Max(StrictMath.Max(t.aX, t.bX), t.cX);
            this.maxY = StrictMath.Max(StrictMath.Max(t.aY, t.bY), t.cY);
            this.triangle = t;
            this.left = null;
            this.right = null;
            this.pclass = pclass;
            // compute the component level centroid, encoded area, or length based on type
            IEncoder encoder = this.pclass.GetEncoder();
            double ax = encoder.DecodeX(t.aX);
            double ay = encoder.DecodeY(t.aY);
            if (t.type == TYPE.POINT)
            {
                this.midX = ax;
                this.midY = ay;
                this.signedArea = 0;
                this.length = 0;
            }
            else if (t.type == TYPE.LINE || t.type == TYPE.TRIANGLE)
            {
                double bx = encoder.DecodeX(t.bX);
                double by = encoder.DecodeY(t.bY);
                if (t.type == TYPE.LINE)
                {
                    this.length = MathUtils.Hypot(ax - bx, ay - by);
                    // weight by length
                    this.midX = (0.5D * (ax + bx)) * length;
                    // weight by length
                    this.midY = (0.5D * (ay + by)) * length;
                    this.signedArea = 0;
                }
                else
                {
                    double cx = encoder.DecodeX(t.cX);
                    double cy = encoder.DecodeY(t.cY);
                    this.signedArea = Math.Abs(0.5D * ((bx - ax) * (cy - ay) - (cx - ax) * (by - ay)));
                    // weight by signed area
                    this.midX = ((ax + bx + cx) / 3D) * signedArea;
                    // weight by signed area
                    this.midY = ((ay + by + cy) / 3D) * signedArea;
                    this.length = 0;
                }
            }
            else
            {
                throw new ArgumentException("invalid type [" + t.type + "] found");
            }
        }

        private readonly ShapeDocValues pclass;
    }

    /// <summary>
    /// Writes data from a ShapeDocValues field to a data output array
    /// </summary>
    private sealed class Writer
    {
        private readonly ByteBuffersDataOutput output;
        private BytesRef bytesRef;
        internal Writer(ShapeDocValues pclass, IList<TreeNode> dfsSerialized)
        {
            this.pclass = pclass;
            this.output = new ByteBuffersDataOutput();
            WriteTree(dfsSerialized);
            this.bytesRef = new BytesRef(output.ToArrayCopy(), 0, checked((int)output.Size()));
        }

        internal BytesRef GetBytesRef()
        {
            return bytesRef;
        }

        private void WriteTree(IList<TreeNode> dfsSerialized)
        {
            if (Asserts.Enabled && !(output != null))
                throw new InvalidOperationException("passed null datastream to ShapeDocValuesField tessellation tree");
            // write encoding version
            output.WriteByte(VERSION);
            // write number of terms (triangles)
            output.WriteVInt(dfsSerialized.Count);
            // write root
            TreeNode root = dfsSerialized.Remove(0);
            // write bounding box; convert to variable long by translating
            IEncoder encoder = this.pclass.GetEncoder();
            output.WriteVLong((long)root.minX - int.MinValue);
            output.WriteVLong((long)root.maxX - int.MinValue);
            output.WriteVLong((long)root.minY - int.MinValue);
            output.WriteVLong((long)root.maxY - int.MinValue);
            // write centroid
            output.WriteVLong((long)encoder.EncodeX(root.midX) - int.MinValue);
            output.WriteVLong((long)encoder.EncodeY(root.midY) - int.MinValue);
            // write highest dimensional type
            output.WriteVInt(root.highestType.Ordinal());
            // write header
            WriteHeader(root);
            // write component
            WriteComponent(root, root.maxX, root.maxY);
            foreach (TreeNode t in dfsSerialized)
            {
                // write each node
                WriteNode(t);
            }
        }

        /// <summary>
        /// Serializes a node in the most compact way possible
        /// </summary>
        private void WriteNode(TreeNode node)
        {
            // write subtree total size
            // variable
            output.WriteVInt(node.byteSize);
            // write max bounds
            // variable
            WriteBounds(node);
            // 1 byte
            WriteHeader(node);
            // variable
            WriteComponent(node, node.parent.maxX, node.parent.maxY);
        }

        /// <summary>
        /// Serializes a component (POINT, LINE, or TRIANGLE) in the most compact way possible
        /// </summary>
        private void WriteComponent(TreeNode node, int pMaxX, int pMaxY)
        {
            ShapeField.DecodedTriangle t = node.triangle;
            output.WriteVLong((long)pMaxX - t.aX);
            output.WriteVLong((long)pMaxY - t.aY);
            if (t.type == TYPE.LINE || t.type == TYPE.TRIANGLE)
            {
                output.WriteVLong((long)pMaxX - t.bX);
                output.WriteVLong((long)pMaxY - t.bY);
            }

            if (t.type == TYPE.TRIANGLE)
            {
                output.WriteVLong((long)pMaxX - t.cX);
                output.WriteVLong((long)pMaxY - t.cY);
            }
        }

        /// <summary>
        /// Writes the header metadata in the most compact way possible
        /// </summary>
        private void WriteHeader(TreeNode node)
        {
            int header = 0x00;
            // write left / right subtree
            if (node.right != null)
            {
                header |= 0x01;
            }

            if (node.left != null)
            {
                header |= 0x02;
            }

            // write type
            if (node.triangle.type == TYPE.POINT)
            {
                header |= 0x04;
            }
            else if (node.triangle.type == TYPE.LINE)
            {
                header |= 0x08;
            }

            // write edge member of original shape
            if (node.triangle.ab == true)
            {
                header |= 0x10;
            }

            if (node.triangle.bc == true)
            {
                header |= 0x20;
            }

            if (node.triangle.ca == true)
            {
                header |= 0x40;
            }

            output.WriteVInt(header);
        }

        private void WriteBounds(TreeNode node)
        {
            output.WriteVLong((long)node.parent.maxX - node.minX);
            output.WriteVLong((long)node.parent.maxY - node.minY);
            output.WriteVLong((long)node.parent.maxX - node.maxX);
            output.WriteVLong((long)node.parent.maxY - node.maxY);
        }

        private readonly ShapeDocValues pclass;
    }

    /// <summary>
    /// Reads values from a ShapeDocValues Field
    /// </summary>
    private sealed class Reader : DataInput
    {
        /// <summary>
        /// data input array to read the docvalue data
        /// </summary>
        internal readonly ShapeDocValues pclass;
        /// <summary>
        /// data input array to read the docvalue data
        /// </summary>
        internal readonly ByteArrayDataInput data;
        // scratch classes
        // scratch bbox instance
        private readonly BBox bbox;
        /// <summary>
        /// creates the docvalue reader from the binary value
        /// </summary>
        internal Reader(ShapeDocValues pclass, BytesRef binaryValue)
        {
            this.pclass = pclass;
            this.data = new ByteArrayDataInput(binaryValue.bytes, binaryValue.offset, binaryValue.length);
            // initialize scratch instances
            this.bbox = new BBox(int.MaxValue, -int.MaxValue, int.MaxValue, -int.MaxValue);
        }

        public override DataInput Clone()
        {
            return new Reader(this.pclass, this.pclass.data);
        }

        /// <summary>
        /// rewinds the buffer to the beginning
        /// </summary>
        internal void Rewind()
        {
            this.data.Rewind();
        }

        /// <summary>
        /// reads the component bounding box
        /// </summary>
        internal SpatialQuery.EncodedRectangle ReadBBox()
        {
            return bbox.Reset(checked((int)(data.ReadVLong() + int.MinValue)), checked((int)(data.ReadVLong() + int.MinValue)), checked((int)(data.ReadVLong() + int.MinValue)), checked((int)(data.ReadVLong() + int.MinValue)));
        }

        /// <summary>
        /// resets the scratch bounding box
        /// </summary>
        internal SpatialQuery.EncodedRectangle ResetBBox(int minX, int maxX, int minY, int maxY)
        {
            return bbox.Reset(minX, maxX, minY, maxY);
        }

        public override byte ReadByte()
        {
            return data.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            data.ReadBytes(b, offset, len);
        }

        public override void SkipBytes(long numBytes)
        {
            data.SkipBytes(numBytes);
        }

        internal sealed class Header
        {
            /// <summary>
            /// reads the component type (POINT, LINE, TRIANGLE) such that triangle gives the highest
            /// variable compression
            /// </summary>
            internal static ShapeField.DecodedTriangle.TYPE ReadType(int bits)
            {
                if ((bits & 0x04) == 0x04)
                {
                    // _____1__ : indicates a point type
                    return TYPE.POINT;
                }

                if ((bits & 0x08) == 0x08)
                {
                    // ____1___ : indicates a line type
                    return TYPE.LINE;
                }

                if (Asserts.Enabled && !((bits & 0x0C) == 0x00))
                    throw new InvalidOperationException("invalid component type in ShapeDocValuesField");
                // ________ : indicates a triangle type
                return TYPE.TRIANGLE;
            }

            /// <summary>
            /// reads if the left subtree is null
            /// </summary>
            internal static bool ReadHasLeftSubtree(int bits)
            {
                // ______1_ : indicates left subtree is not null
                return (bits & 0x02) == 0x02;
            }

            /// <summary>
            /// reads if the right subtree is null
            /// </summary>
            internal static bool ReadHasRightSubtree(int bits)
            {
                // _______1 : indicates right subtree is not null
                return (bits & 0x01) == 0x01;
            }
        }

        private sealed class BBox : SpatialQuery.EncodedRectangle
        {
            internal BBox(int minX, int maxX, int minY, int maxY) : base(minX, maxX, minY, maxY, false)
            {
            }

            /// <summary>
            /// resets bounding box values
            /// </summary>
            internal BBox Reset(int minX, int maxX, int minY, int maxY)
            {
                this.minX = minX;
                this.maxX = maxX;
                this.minY = minY;
                this.maxY = maxY;
                this.wrapsCoordinateSystem = false;
                return this;
            }
        }
    }

    /// <summary>
    /// Shape Comparator class provides tree traversal relation methods
    /// </summary>
    internal sealed class ShapeComparator
    {
        private Reader dvReader;
        private readonly IEncoder encoder;
        private readonly byte version;
        private readonly int numberOfTerms;
        private readonly SpatialQuery.EncodedRectangle boundingBox;
        private readonly int centroidX;
        private readonly int centroidY;
        private readonly ShapeField.DecodedTriangle.TYPE highestDimension;
        internal ShapeComparator(ShapeDocValues pclass, BytesRef binaryValue)
        {
            this.pclass = pclass;
            this.dvReader = new Reader(this.pclass, binaryValue);
            this.encoder = this.pclass.GetEncoder();
            this.version = dvReader.ReadByte();
            if (Asserts.Enabled && !(this.version == VERSION))
                throw new InvalidOperationException("this.version==VERSION");
            this.numberOfTerms = checked((int)dvReader.ReadVInt());
            this.boundingBox = dvReader.ReadBBox();
            this.centroidX = checked((int)(dvReader.ReadVLong() + int.MinValue));
            this.centroidY = checked((int)(dvReader.ReadVLong() + int.MinValue));
            this.highestDimension = Enum.GetValues<TYPE>()[dvReader.ReadVInt()];
            this.dvReader.Rewind();
        }

        internal int NumberOfTerms()
        {
            return this.numberOfTerms;
        }

        internal int GetMinX()
        {
            return this.boundingBox.minX;
        }

        internal int GetMinY()
        {
            return this.boundingBox.minY;
        }

        internal int GetMaxX()
        {
            return this.boundingBox.maxX;
        }

        internal int GetMaxY()
        {
            return this.boundingBox.maxY;
        }

        public ShapeField.DecodedTriangle.TYPE GetHighestDimension()
        {
            return this.highestDimension;
        }

        internal int GetCentroidX()
        {
            return this.centroidX;
        }

        internal int GetCentroidY()
        {
            return this.centroidY;
        }

        private void SkipCentroid()
        {
            dvReader.ReadVLong();
            dvReader.ReadVLong();
        }

        private void SkipHighestDimension()
        {
            dvReader.ReadVInt();
        }

        /// <summary>
        /// Computes a query component relation with the doc value shape; main entry point to the root of
        /// the binary tree
        /// </summary>
        public PointValues.Relation Relate(IComponent2D query)
        {
            try
            {
                // skip version
                dvReader.ReadByte();
                // skip number of terms
                dvReader.ReadVInt();
                // read bbox
                SpatialQuery.EncodedRectangle bbox = dvReader.ReadBBox();
                int tMinX = bbox.minX;
                int tMaxX = bbox.maxX;
                int tMaxY = bbox.maxY;
                // relate the query to the shape bounding box
                PointValues.Relation r;
                if ((r = query.Relate(encoder.DecodeX(bbox.minX), encoder.DecodeX(bbox.maxX), encoder.DecodeY(bbox.minY), encoder.DecodeY(bbox.maxY))) != Relation.CELL_CROSSES_QUERY)
                {
                    return r;
                }

                // traverse the tessellation tree
                // skip the centroid & highest dimension
                SkipCentroid();
                SkipHighestDimension();
                // get the header
                int headerBits = checked((int)dvReader.ReadVInt());
                int x = checked((int)(tMaxX - dvReader.ReadVLong()));
                // relate the component
                if (RelateComponent(Reader.Header.ReadType(headerBits), bbox, tMaxX, tMaxY, encoder.DecodeX(x), query) == Relation.CELL_CROSSES_QUERY)
                {
                    return Relation.CELL_CROSSES_QUERY;
                }

                r = Relation.CELL_OUTSIDE_QUERY;
                // recurse the left subtree
                if (Reader.Header.ReadHasLeftSubtree(headerBits))
                {
                    if ((r = Relate(query, false, tMaxX, tMaxY, checked((int)dvReader.ReadVInt()))) == Relation.CELL_CROSSES_QUERY)
                    {
                        return Relation.CELL_CROSSES_QUERY;
                    }
                }

                // recurse the right subtree
                if (Reader.Header.ReadHasRightSubtree(headerBits))
                {
                    if (query.GetMaxX() >= encoder.DecodeX(tMinX))
                    {
                        if ((r = Relate(query, false, tMaxX, tMaxY, checked((int)dvReader.ReadVInt()))) == Relation.CELL_CROSSES_QUERY)
                        {
                            return Relation.CELL_CROSSES_QUERY;
                        }
                    }
                }

                return r;
            }
            finally
            {
                dvReader.Rewind();
            }
        }

        /// <summary>
        /// recursive traversal method recurses through tree nodes to compute relation with the query
        /// component
        /// </summary>
        private PointValues.Relation Relate(IComponent2D queryComponent2D, bool splitX, int pMaxX, int pMaxY, int nodeSize)
        {
            // mark the data position because we need to subtract the maxX, maxY, and header from node
            // bytesize
            int prePos = dvReader.data.GetPosition();
            // read the minX and minY
            int tMinX = checked((int)(pMaxX - dvReader.ReadVLong()));
            int tMinY = checked((int)(pMaxY - dvReader.ReadVLong()));
            // read the maxX and maxY
            int tMaxX = checked((int)(pMaxX - dvReader.ReadVLong()));
            int tMaxY = checked((int)(pMaxY - dvReader.ReadVLong()));
            // read the header
            int headerBits = checked((int)dvReader.ReadVInt());
            // subtract the bbox and header byteSize to get remaining node byteSize
            nodeSize -= dvReader.data.GetPosition() - prePos;
            // base case query is disjoint
            if (queryComponent2D.GetMinX() > encoder.DecodeX(tMaxX) || queryComponent2D.GetMinY() > encoder.DecodeY(tMaxY))
            {
                // now skip the entire subtree
                dvReader.SkipBytes(nodeSize);
                return Relation.CELL_OUTSIDE_QUERY;
            }

            // traverse the tessellation tree
            int x = checked((int)(pMaxX - dvReader.ReadVLong()));
            // minY is set in relate component
            SpatialQuery.EncodedRectangle bbox = dvReader.ResetBBox(tMinX, tMaxX, tMinY, tMaxY);
            // relate the component
            if (RelateComponent(Reader.Header.ReadType(headerBits), bbox, pMaxX, pMaxY, encoder.DecodeX(x), queryComponent2D) == Relation.CELL_CROSSES_QUERY)
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            // traverse left subtree
            if (Reader.Header.ReadHasLeftSubtree(headerBits) == true)
            {
                if (Relate(queryComponent2D, !splitX, tMaxX, tMaxY, checked((int)dvReader.ReadVInt())) == Relation.CELL_CROSSES_QUERY)
                {
                    return Relation.CELL_CROSSES_QUERY;
                }
            }

            // traverse right subtree
            if (Reader.Header.ReadHasRightSubtree(headerBits) == true)
            {
                int size = checked((int)dvReader.ReadVInt());
                if ((splitX == false && queryComponent2D.GetMaxY() >= encoder.DecodeY(tMinY)) || (splitX == true && queryComponent2D.GetMaxX() >= encoder.DecodeX(tMinX)))
                {
                    if (Relate(queryComponent2D, !splitX, tMaxX, tMaxY, size) == Relation.CELL_CROSSES_QUERY)
                    {
                        return Relation.CELL_CROSSES_QUERY;
                    }
                }
                else
                {
                    // skip the subtree if the bbox doesn't match
                    dvReader.SkipBytes(size);
                }
            }

            return Relation.CELL_OUTSIDE_QUERY;
        }

        /// <summary>
        /// relates the component based on type (POINT, LINE, TRIANGLE)
        /// </summary>
        private PointValues.Relation RelateComponent(ShapeField.DecodedTriangle.TYPE type, SpatialQuery.EncodedRectangle bbox, int pMaxX, int pMaxY, double x, IComponent2D queryComponent2D)
        {
            PointValues.Relation r = Relation.CELL_OUTSIDE_QUERY;
            if (type == TYPE.POINT)
            {
                r = RelatePoint(bbox, pMaxY, x, queryComponent2D);
            }
            else if (type == TYPE.LINE)
            {
                r = RelateLine(bbox, pMaxX, pMaxY, x, queryComponent2D);
            }
            else if (type == TYPE.TRIANGLE)
            {
                r = RelateTriangle(bbox, pMaxX, pMaxY, x, queryComponent2D);
            }

            if (r == Relation.CELL_CROSSES_QUERY)
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            return Relation.CELL_OUTSIDE_QUERY;
        }

        private PointValues.Relation RelatePoint(SpatialQuery.EncodedRectangle bbox, int pMaxY, double ax, IComponent2D query)
        {
            int y = checked((int)(pMaxY - dvReader.ReadVLong()));
            if (query.Contains(ax, encoder.DecodeY(y)))
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            return Relation.CELL_OUTSIDE_QUERY;
        }

        private PointValues.Relation RelateLine(SpatialQuery.EncodedRectangle bbox, int pMaxX, int pMaxY, double ax, IComponent2D query)
        {
            int ay = checked((int)(pMaxY - dvReader.ReadVLong()));
            double bx = encoder.DecodeX(checked((int)(pMaxX - dvReader.ReadVLong())));
            int by = checked((int)(pMaxY - dvReader.ReadVLong()));
            if (query.IntersectsLine(ax, encoder.DecodeY(ay), bx, encoder.DecodeY(by)))
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            return Relation.CELL_OUTSIDE_QUERY;
        }

        private PointValues.Relation RelateTriangle(SpatialQuery.EncodedRectangle bbox, int pMaxX, int pMaxY, double ax, IComponent2D queryComponent2D)
        {
            int ay = checked((int)(pMaxY - dvReader.ReadVLong()));
            double bx = encoder.DecodeX(checked((int)(pMaxX - dvReader.ReadVLong())));
            int by = checked((int)(pMaxY - dvReader.ReadVLong()));
            double cx = encoder.DecodeX(checked((int)(pMaxX - dvReader.ReadVLong())));
            int cy = checked((int)(pMaxY - dvReader.ReadVLong()));
            if (queryComponent2D.IntersectsTriangle(ax, encoder.DecodeY(ay), bx, encoder.DecodeY(by), cx, encoder.DecodeY(cy)))
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            return Relation.CELL_OUTSIDE_QUERY;
        }

        private readonly ShapeDocValues pclass;
    }

    /// <summary>
    /// Computes the variable Long size in bytes
    /// </summary>
    internal static int VLongSize(long i)
    {
        int size = 0;
        while ((i & ~0x7FL) != 0L)
        {
            i >>>= 7;
            ++size;
        }

        return ++size;
    }

    /// <summary>
    /// Computes the variable Integer size in bytes
    /// </summary>
    internal static int VIntSize(int i)
    {
        int size = 0;
        while ((i & ~0x7F) != 0)
        {
            i >>>= 7;
            ++size;
        }

        return ++size;
    }
}
