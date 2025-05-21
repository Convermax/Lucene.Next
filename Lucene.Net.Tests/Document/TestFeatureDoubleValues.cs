using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Document;
public class TestFeatureDoubleValues : LuceneTestCase
{
    public virtual void TestFeature()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 30F));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1F));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4F));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, ir.Leaves().Count);
        LeafReaderContext context = ir.Leaves()[0];
        DoubleValuesSource valuesSource = FeatureField.NewDoubleValues("field", "name");
        DoubleValues values = valuesSource.GetValues(context, null);
        AssertTrue(values.AdvanceExact(0));
        AssertEquals(30, values.DoubleValue(), 0F);
        AssertTrue(values.AdvanceExact(1));
        AssertEquals(1, values.DoubleValue(), 0F);
        AssertTrue(values.AdvanceExact(2));
        AssertEquals(4, values.DoubleValue(), 0F);
        AssertFalse(values.AdvanceExact(3));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissing()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1F));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4F));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, ir.Leaves().Count);
        LeafReaderContext context = ir.Leaves()[0];
        DoubleValuesSource valuesSource = FeatureField.NewDoubleValues("field", "name");
        DoubleValues values = valuesSource.GetValues(context, null);
        AssertFalse(values.AdvanceExact(0));
        AssertTrue(values.AdvanceExact(1));
        AssertEquals(1, values.DoubleValue(), 0F);
        AssertTrue(values.AdvanceExact(2));
        AssertEquals(4, values.DoubleValue(), 0F);
        AssertFalse(values.AdvanceExact(3));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissingFieldInSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        writer.Commit();
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, ir.Leaves().Count);
        LeafReaderContext context = ir.Leaves()[0];
        DoubleValuesSource valuesSource = FeatureField.NewDoubleValues("field", "name");
        DoubleValues values = valuesSource.GetValues(context, null);
        AssertFalse(values.AdvanceExact(0));
        AssertFalse(values.AdvanceExact(1));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissingFeatureNameInSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "different_name", 0.5F));
        writer.AddDocument(doc);
        writer.Commit();
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, ir.Leaves().Count);
        LeafReaderContext context = ir.Leaves()[0];
        DoubleValuesSource valuesSource = FeatureField.NewDoubleValues("field", "name");
        DoubleValues values = valuesSource.GetValues(context, null);
        AssertFalse(values.AdvanceExact(0));
        AssertFalse(values.AdvanceExact(1));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMultipleMissing()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 1F));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new FeatureField("field", "name", 4F));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, ir.Leaves().Count);
        LeafReaderContext context = ir.Leaves()[0];
        DoubleValuesSource valuesSource = FeatureField.NewDoubleValues("field", "name");
        DoubleValues values = valuesSource.GetValues(context, null);
        AssertFalse(values.AdvanceExact(0));
        AssertFalse(values.AdvanceExact(1));
        AssertFalse(values.AdvanceExact(2));
        AssertFalse(values.AdvanceExact(3));
        AssertFalse(values.AdvanceExact(4));
        AssertTrue(values.AdvanceExact(5));
        AssertEquals(1, values.DoubleValue(), 0F);
        AssertTrue(values.AdvanceExact(6));
        AssertEquals(4, values.DoubleValue(), 0F);
        AssertFalse(values.AdvanceExact(7));
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestHashCodeAndEquals()
    {
        FeatureDoubleValuesSource valuesSource = new FeatureDoubleValuesSource("test_field", "test_feature");
        FeatureDoubleValuesSource equal = new FeatureDoubleValuesSource("test_field", "test_feature");
        FeatureDoubleValuesSource differentField = new FeatureDoubleValuesSource("other field", "test_feature");
        FeatureDoubleValuesSource differentFeature = new FeatureDoubleValuesSource("test_field", "other_feature");
        DoubleValuesSource otherImpl = new AnonymousDoubleValuesSource();
        AssertTrue(valuesSource.Equals(equal));
        AssertEquals(valuesSource.GetHashCode(), equal.GetHashCode());
        AssertFalse(valuesSource.Equals(null));
        AssertFalse(valuesSource.Equals(otherImpl));
        AssertNotEquals(valuesSource.GetHashCode(), otherImpl.GetHashCode());
        AssertFalse(valuesSource.Equals(differentField));
        AssertNotEquals(valuesSource.GetHashCode(), differentField.GetHashCode());
        AssertFalse(valuesSource.Equals(differentFeature));
        AssertNotEquals(valuesSource.GetHashCode(), differentFeature.GetHashCode());
    }

    private sealed class AnonymousDoubleValuesSource : DoubleValuesSource
    {
        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override string ToString()
        {
            return null;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher reader)
        {
            return null;
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return null;
        }

        public override bool Equals(object obj)
        {
            return false;
        }
    }
}