using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestSegmentCacheables : LuceneTestCase
{
    private static bool IsCacheable(LeafReaderContext ctx, params SegmentCacheable[] ss)
    {
        foreach (SegmentCacheable s in ss)
        {
            if (s.IsCacheable(ctx) == false)
                return false;
        }

        return true;
    }

    public virtual void TestMultipleDocValuesDelegates()
    {
        SegmentCacheable seg = ((ctx) => true);
        SegmentCacheable non = ((ctx) => false);
        SegmentCacheable dv1 = ((ctx) => DocValues.IsCacheable(ctx, "field1"));
        SegmentCacheable dv2 = ((ctx) => DocValues.IsCacheable(ctx, "field2"));
        SegmentCacheable dv3 = ((ctx) => DocValues.IsCacheable(ctx, "field3"));
        SegmentCacheable dv34 = ((ctx) => DocValues.IsCacheable(ctx, "field3", "field4"));
        SegmentCacheable dv12 = ((ctx) => DocValues.IsCacheable(ctx, "field1", "field2"));
        SegmentCacheable seg_dv1 = ((ctx) => IsCacheable(ctx, seg, dv1));
        SegmentCacheable dv2_dv34 = ((ctx) => IsCacheable(ctx, dv2, dv34));
        SegmentCacheable dv2_non = ((ctx) => IsCacheable(ctx, dv2, non));
        SegmentCacheable seg_dv1_dv2_dv34 = ((ctx) => IsCacheable(ctx, seg_dv1, dv2_dv34));
        SegmentCacheable dv1_dv3 = ((ctx) => IsCacheable(ctx, dv1, dv3));
        SegmentCacheable dv12_dv1_dv3 = ((ctx) => IsCacheable(ctx, dv12, dv1_dv3));
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("field3", 1));
        doc.Add(NewTextField("text", "text", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        LeafReaderContext ctx = reader.Leaves()[0];
        AssertTrue(seg_dv1.IsCacheable(ctx));
        AssertTrue(dv2_dv34.IsCacheable(ctx));
        AssertTrue(seg_dv1_dv2_dv34.IsCacheable(ctx));
        AssertFalse(dv2_non.IsCacheable(ctx));
        w.UpdateNumericDocValue(new Term("text", "text"), "field3", 2L);
        w.Commit();
        reader.Dispose();
        reader = DirectoryReader.Open(dir);
        ctx = reader.Leaves()[0];
        AssertTrue(seg_dv1.IsCacheable(ctx));
        AssertFalse(dv34.IsCacheable(ctx));
        AssertFalse(dv2_dv34.IsCacheable(ctx));
        AssertFalse(dv1_dv3.IsCacheable(ctx));
        AssertFalse(seg_dv1_dv2_dv34.IsCacheable(ctx));
        AssertFalse(dv12_dv1_dv3.IsCacheable(ctx));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}