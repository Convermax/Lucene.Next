using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Bkd;
[TimeoutSuite(millis: int.MaxValue)]
[Monster("takes at least 4 hours and consumes many GB of temp disk space")]
public class Test4BBKDPoints : LuceneTestCase
{
    public virtual void Test1D()
    {
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir("4BBKDPoints1D"));
        int numDocs = (int.MaxValue / 13) + 100;
        BKDWriter w = new BKDWriter(numDocs, dir, "_0", new BKDConfig(1, 1, sizeof(long) , BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE), BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, 26L * numDocs);
        int counter = 0;
        byte[] packedBytes = new byte[sizeof(long) ];
        for (int docID = 0; docID < numDocs; docID++)
        {
            for (int j = 0; j < 26; j++)
            {
                // first a random int:
                NumericUtils.IntToSortableBytes(Random().NextInt(), packedBytes, 0);
                // then our counter, which will overflow a bit in the end:
                NumericUtils.IntToSortableBytes(counter, packedBytes, sizeof(int));
                w.Add(packedBytes, docID);
                counter++;
            }

            if (VERBOSE && docID % 100000 == 0)
            {
                System.@out.Println(docID + " of " + numDocs + "...");
            }
        }

        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("1d.bkd", IOContext.DEFAULT);
        IORunnable finalizer = w.Finish(@out, @out, @out);
        long indexFP = @out.GetFilePointer();
        finalizer.Run();
        @out.Dispose();
        IndexInput @in = dir.OpenInput("1d.bkd", IOContext.DEFAULT);
        @in.Seek(indexFP);
        PointValues r = new BKDReader(@in, @in, @in);
        CheckIndex.VerifyPointsVisitor visitor = new CheckIndex.VerifyPointsVisitor("1d", numDocs, r);
        r.Intersect(visitor);
        AssertEquals(r.Count, visitor.GetPointCountSeen());
        AssertEquals(r.GetDocCount(), visitor.GetDocCountSeen());
        @in.Dispose();
        dir.Dispose();
    }

    public virtual void Test2D()
    {
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir("4BBKDPoints2D"));
        int numDocs = (int.MaxValue / 13) + 100;
        BKDWriter w = new BKDWriter(numDocs, dir, "_0", new BKDConfig(2, 2, sizeof(long) , BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE), BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, 26L * numDocs);
        int counter = 0;
        byte[] packedBytes = new byte[2 * sizeof(long) ];
        for (int docID = 0; docID < numDocs; docID++)
        {
            for (int j = 0; j < 26; j++)
            {
                // first a random int:
                NumericUtils.IntToSortableBytes(Random().NextInt(), packedBytes, 0);
                // then our counter, which will overflow a bit in the end:
                NumericUtils.IntToSortableBytes(counter, packedBytes, sizeof(int));
                // then two random ints for the 2nd dimension:
                NumericUtils.IntToSortableBytes(Random().NextInt(), packedBytes, sizeof(long) );
                NumericUtils.IntToSortableBytes(Random().NextInt(), packedBytes, sizeof(long)  + sizeof(int));
                w.Add(packedBytes, docID);
                counter++;
            }

            if (VERBOSE && docID % 100000 == 0)
            {
                System.@out.Println(docID + " of " + numDocs + "...");
            }
        }

        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("2d.bkd", IOContext.DEFAULT);
        IORunnable finalizer = w.Finish(@out, @out, @out);
        long indexFP = @out.GetFilePointer();
        finalizer.Run();
        @out.Dispose();
        IndexInput @in = dir.OpenInput("2d.bkd", IOContext.DEFAULT);
        @in.Seek(indexFP);
        PointValues r = new BKDReader(@in, @in, @in);
        CheckIndex.VerifyPointsVisitor visitor = new CheckIndex.VerifyPointsVisitor("2d", numDocs, r);
        r.Intersect(visitor);
        AssertEquals(r.Count, visitor.GetPointCountSeen());
        AssertEquals(r.GetDocCount(), visitor.GetDocCountSeen());
        @in.Dispose();
        dir.Dispose();
    }
}