using Lucene.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Codecs;
public class TestMergedVectorValues : LuceneTestCase
{
    /// <summary>
    /// Test that skipping vectors in MergedByteVectorValues via nextDoc() and then loading a
    /// subsequent vector via vectorValue() works correctly.
    /// </summary>
    public virtual void TestSkipsInMergedByteVectorValues()
    {
        // Data
        IList<byte[]> vectors = ListUtils.Of(new byte[] { 0 }, new byte[] { 1 });
        // Setup
        KnnVectorsWriter.ByteVectorValuesSub sub = new KnnVectorsWriter.ByteVectorValuesSub(((x) => x), ByteVectorValues.FromBytes(vectors, 1));
        MergeState state = new MergeState(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, false, null);
        // Run the test
        ByteVectorValues values = new KnnVectorsWriter.MergedVectorValues.MergedByteVectorValues(ListUtils.Of(sub), state);
        // Skip doc 0 and load doc 1
        // doc 0
        values.GetEnumerator().NextDoc();
        // doc 1
        values.GetEnumerator().NextDoc();
        // Read vector for doc 1
        AssertArrayEquals(vectors[1], values.VectorValue(1));
    }

    /// <summary>
    /// Test that skipping vectors in MergedFloat32VectorValues via nextDoc() and then loading a
    /// subsequent vector via vectorValue() works correctly.
    /// </summary>
    public virtual void TestSkipsInMergedFloat32VectorValues()
    {
        // Data
        IList<float[]> vectors = ListUtils.Of(new float[] { 0.0F }, new float[] { 1.0F });
        // Setup
        KnnVectorsWriter.FloatVectorValuesSub sub = new KnnVectorsWriter.FloatVectorValuesSub(((x) => x), FloatVectorValues.FromFloats(vectors, 1));
        MergeState state = new MergeState(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, false, null);
        // Run the test
        FloatVectorValues values = new KnnVectorsWriter.MergedVectorValues.MergedFloat32VectorValues(ListUtils.Of(sub), state);
        // Skip doc 0 and load doc 1
        // doc 0
        values.GetEnumerator().NextDoc();
        // doc 1
        values.GetEnumerator().NextDoc();
        // Read vector for doc 1
        AssertArrayEquals(vectors[1], values.VectorValue(1), 0.0F);
    }
}