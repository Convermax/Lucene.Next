using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Store;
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
/// <summary>
/// Tests for {@link Sort#getPrimarySortField(LeafReader)}, which returns the effective primary sort
/// field for a segment, skipping fields that are no-ops because they have no values in the segment
/// or have only a single distinct value according to their skip index.
/// </summary>
public class TestGetPrimarySortField : LuceneTestCase
{
    /// <summary>
    /// A reader with no index sort configured always returns null.
    /// </summary>
    public virtual void TestNoIndexSort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field", 42));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        AssertNull(Sort.GetPrimarySortField(leafReader));
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// When the sort field has no DocValues skip index (plain DV field), there is no skipper to detect
    /// a single-value no-op, but the field exists in FieldInfos so it is returned as-is.
    /// </summary>
    public virtual void TestSortFieldWithoutSkipperIsReturned()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField sortField = new SortField("field", SortField.Type.LONG);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(sortField)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("field", i)); // plain DV, no skip index
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        SortField result = Sort.GetPrimarySortField(leafReader);
        AssertNotNull(result);
        AssertEquals("field", result.GetField());
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// A sort field with a skip index and multiple distinct values is returned as-is: it is not a
    /// no-op because the skipper's min and max values differ.
    /// </summary>
    public virtual void TestSortFieldWithMultipleDistinctValuesIsReturned()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField sortField = new SortField("field", SortField.Type.LONG);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(sortField)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("field", i)); // indexed DV, skipper present
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        SortField result = Sort.GetPrimarySortField(leafReader);
        AssertNotNull(result);
        AssertEquals("field", result.GetField());
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// A sort field with a skip index and one distinct value but with documents with no value is
    /// returned as-is: it is not a no-op because documents with no value will group together and form
    /// an implicitly-valued second group.
    /// </summary>
    public virtual void TestSparseSortFieldValuesIsReturned()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField primary = new SortField("field1", SortField.Type.LONG);
        SortField secondary = new SortField("field2", SortField.Type.LONG);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(primary, secondary)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (i != 7)
            {
                doc.Add(NumericDocValuesField.IndexedField("field1", 42)); // constant → no-op
            }

            doc.Add(NumericDocValuesField.IndexedField("field2", i));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        SortField result = Sort.GetPrimarySortField(leafReader);
        AssertNotNull(result);
        AssertEquals("field1", result.GetField());
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// When the primary sort field has no values at all in a segment, its FieldInfo is absent and it
    /// is treated as a no-op. The next sort field becomes the effective primary.
    /// </summary>
    public virtual void TestPrimaryWithNoValuesInSegmentIsSkipped()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField primary = new SortField("field1", SortField.Type.LONG);
        SortField secondary = new SortField("field2", SortField.Type.LONG);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(primary, secondary)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // field1: no doc values → FieldInfos has no entry for "field1" → skipped
            doc.Add(NumericDocValuesField.IndexedField("field2", i));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        SortField result = Sort.GetPrimarySortField(leafReader);
        AssertNotNull(result);
        AssertEquals("field2", result.GetField());
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// When the primary sort field has a skip index with a single distinct value (skipper min == max),
    /// it is a no-op and the next sort field becomes the effective primary.
    /// </summary>
    public virtual void TestSingleValuePrimaryIsSkippedToSecondary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField primary = new SortField("field1", SortField.Type.LONG);
        SortField secondary = new SortField("field2", SortField.Type.LONG);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(primary, secondary)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("field1", 42)); // constant → no-op
            doc.Add(NumericDocValuesField.IndexedField("field2", i)); // multiple distinct values
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        SortField result = Sort.GetPrimarySortField(leafReader);
        AssertNotNull(result);
        AssertEquals("field2", result.GetField());
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// When all sort fields have only a single distinct value in the segment, every field is a no-op
    /// and null is returned.
    /// </summary>
    public virtual void TestAllSingleValueFieldsReturnNull()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField primary = new SortField("field1", SortField.Type.LONG);
        SortField secondary = new SortField("field2", SortField.Type.LONG);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(primary, secondary)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("field1", 42)); // constant
            doc.Add(NumericDocValuesField.IndexedField("field2", 7)); // constant
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        AssertNull(Sort.GetPrimarySortField(leafReader));
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// With NoMergePolicy ensuring a fixed three-segment layout, each leaf independently returns its
    /// own effective primary sort field: segment 0 has a real primary, segment 1 has an absent primary
    /// (no FieldInfo), and segment 2 has a constant primary (single distinct value).
    /// </summary>
    public virtual void TestPerSegmentEffectivePrimaryWithNoMergePolicy()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        iwc.SetIndexSort(new Sort(new SortField("field1", SortField.Type.LONG), /* primary */ new SortField("field2", SortField.Type.LONG))); // secondary
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc);

        // Segment 0: field1 has two distinct values → effective primary is field1
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field1", 1));
        doc.Add(NumericDocValuesField.IndexedField("field2", 10));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field1", 2));
        doc.Add(NumericDocValuesField.IndexedField("field2", 20));
        iw.AddDocument(doc);
        iw.Commit();

        // Segment 1: field1 absent (no FieldInfo) → effective primary is field2
        doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field2", 30));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field2", 31));
        iw.AddDocument(doc);
        iw.Commit();

        // Segment 2: field1 is constant (skipper min == max) → no-op, effective primary is field2
        doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field1", 42));
        doc.Add(NumericDocValuesField.IndexedField("field2", 40));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("field1", 42));
        doc.Add(NumericDocValuesField.IndexedField("field2", 50));
        iw.AddDocument(doc);
        iw.Commit();

        iw.Dispose();

        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(3, reader.Leaves().Count);

        // Segment 0: field1 has multiple distinct values → effective primary is field1
        LeafReader leaf0 = reader.Leaves()[0].Reader();
        SortField sf0 = Sort.GetPrimarySortField(leaf0);
        AssertNotNull(sf0);
        AssertEquals("field1", sf0.GetField());

        // Segment 1: field1 absent → effective primary is field2
        LeafReader leaf1 = reader.Leaves()[1].Reader();
        SortField sf1 = Sort.GetPrimarySortField(leaf1);
        AssertNotNull(sf1);
        AssertEquals("field2", sf1.GetField());

        // Segment 2: field1 constant → no-op, effective primary is field2
        LeafReader leaf2 = reader.Leaves()[2].Reader();
        SortField sf2 = Sort.GetPrimarySortField(leaf2);
        AssertNotNull(sf2);
        AssertEquals("field2", sf2.GetField());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// The reverse attribute of the effective primary sort field is correctly preserved when the
    /// initial primary sort field is skipped as a no-op.
    /// </summary>
    public virtual void TestSecondaryReverseAttributeIsPreserved()
    {
        Lucene.Store.Directory dir = NewDirectory();
        SortField primary = new SortField("field1", SortField.Type.LONG, false); // ascending
        SortField secondary = new SortField("field2", SortField.Type.LONG, true); // descending
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(primary, secondary)));
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("field1", 42)); // constant → no-op
            doc.Add(NumericDocValuesField.IndexedField("field2", i));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        LeafReader leafReader = reader.Leaves()[0].Reader();
        SortField result = Sort.GetPrimarySortField(leafReader);
        AssertNotNull(result);
        AssertEquals("field2", result.GetField());
        AssertTrue("secondary sort field should be reversed", result.GetReverse());
        reader.Dispose();
        dir.Dispose();
    }
}
