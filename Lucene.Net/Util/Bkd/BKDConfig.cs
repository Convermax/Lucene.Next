using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Bkd;
public sealed class BKDConfig
{
    /// <summary>
    /// Default maximum number of point in each leaf block
    /// </summary>
    public static readonly int DEFAULT_MAX_POINTS_IN_LEAF_NODE = 512;
    /// <summary>
    /// Maximum number of index dimensions (2 * max index dimensions)
    /// </summary>
    public static readonly int MAX_DIMS = 16;
    /// <summary>
    /// Maximum number of index dimensions
    /// </summary>
    public static readonly int MAX_INDEX_DIMS = 8;
    /// <summary>
    /// How many dimensions we are storing at the leaf (data) nodes
    /// </summary>
    public readonly int numDims;
    /// <summary>
    /// How many dimensions we are indexing in the internal nodes
    /// </summary>
    public readonly int numIndexDims;
    /// <summary>
    /// How many bytes each value in each dimension takes.
    /// </summary>
    public readonly int bytesPerDim;
    /// <summary>
    /// max points allowed on a Leaf block
    /// </summary>
    public readonly int maxPointsInLeafNode;
    /// <summary>
    /// numDataDims * bytesPerDim
    /// </summary>
    public readonly int packedBytesLength;
    /// <summary>
    /// numIndexDims * bytesPerDim
    /// </summary>
    public readonly int packedIndexBytesLength;
    /// <summary>
    /// packedBytesLength plus docID size
    /// </summary>
    public readonly int bytesPerDoc;
    public BKDConfig(int numDims, int numIndexDims, int bytesPerDim, int maxPointsInLeafNode)
    {
        VerifyParams(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
        this.numDims = numDims;
        this.numIndexDims = numIndexDims;
        this.bytesPerDim = bytesPerDim;
        this.maxPointsInLeafNode = maxPointsInLeafNode;
        this.packedIndexBytesLength = numIndexDims * bytesPerDim;
        this.packedBytesLength = numDims * bytesPerDim;
        // dimensional values (numDims * bytesPerDim) + docID (int)
        this.bytesPerDoc = this.packedBytesLength + sizeof(int);
    }

    private static void VerifyParams(int numDims, int numIndexDims, int bytesPerDim, int maxPointsInLeafNode)
    {
        // Check inputs are on bounds
        if (numDims < 1 || numDims > MAX_DIMS)
        {
            throw new ArgumentException("numDims must be 1 .. " + MAX_DIMS + " (got: " + numDims + ")");
        }

        if (numIndexDims < 1 || numIndexDims > MAX_INDEX_DIMS)
        {
            throw new ArgumentException("numIndexDims must be 1 .. " + MAX_INDEX_DIMS + " (got: " + numIndexDims + ")");
        }

        if (numIndexDims > numDims)
        {
            throw new ArgumentException("numIndexDims cannot exceed numDims (" + numDims + ") (got: " + numIndexDims + ")");
        }

        if (bytesPerDim <= 0)
        {
            throw new ArgumentException("bytesPerDim must be > 0; got " + bytesPerDim);
        }

        if (maxPointsInLeafNode <= 0)
        {
            throw new ArgumentException("maxPointsInLeafNode must be > 0; got " + maxPointsInLeafNode);
        }

        if (maxPointsInLeafNode > ArrayUtil.MAX_ARRAY_LENGTH)
        {
            throw new ArgumentException("maxPointsInLeafNode must be <= ArrayUtil.MAX_ARRAY_LENGTH (= " + ArrayUtil.MAX_ARRAY_LENGTH + "); got " + maxPointsInLeafNode);
        }
    }
}