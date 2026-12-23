using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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
public class TestBinarySortField : LuceneTestCase
{
    public virtual void TestEquals()
    {
        SortField sf = new BinarySortField("a", false);
        AssertFalse(sf.Equals(null));
        AssertEquals(sf, sf);
        SortField sf2 = new BinarySortField("a", false);
        AssertEquals(sf, sf2);
        AssertEquals(sf.GetHashCode(), sf2.GetHashCode());
        AssertFalse(sf.Equals(new BinarySortField("a", true)));
        AssertFalse(sf.Equals(new BinarySortField("b", false)));
        AssertFalse(sf.Equals(new BinarySortField("a", false, SortField.STRING_LAST)));
        AssertFalse(sf.Equals("foo"));
    }

    public virtual void TestToString()
    {
        AssertEquals("<binary: \"a\">", new BinarySortField("a", false).ToString());
        AssertEquals("<binary: \"a\">!", new BinarySortField("a", true).ToString());
        AssertTrue(new BinarySortField("a", false, SortField.STRING_LAST).ToString().Contains("missingValue"));
    }

    public virtual void TestIllegalMissingValue()
    {
        ExpectThrows(typeof(ArgumentException), (() => new BinarySortField("a", false, SortField.FIELD_DOC)));
    }

    /// <summary>
    /// Round-trips through the registered {@link SortFieldProvider} (verifies SPI registration).
    /// </summary>
    public virtual void TestSerialization()
    {
        AssertSerializes(new BinarySortField("field", false));
        AssertSerializes(new BinarySortField("field", true));
        AssertSerializes(new BinarySortField("field", false, SortField.STRING_FIRST));
        AssertSerializes(new BinarySortField("field", true, SortField.STRING_LAST));
    }

    private static void AssertSerializes(BinarySortField sf)
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        SortFieldProvider.Write(sf, @out);
        ByteBuffersDataInput @in = @out.ToDataInput();
        SortField read = SortFieldProvider.ForName(BinarySortField.Provider.NAME).ReadSortField(@in);
        AssertEquals(sf, read);
    }

    public virtual void TestEmptyIndex()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", Random().NextBoolean())));
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                w.Commit();
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(0, reader.MaxDoc());
            }
        }
    }

    public virtual void TestSingleDocument()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", Random().NextBoolean())));
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new BinaryDocValuesField("dv", new BytesRef("only")));
                w.AddDocument(doc);
                w.ForceMerge(1);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.MaxDoc());
                BinaryDocValues dv = reader.Leaves()[0].Reader().GetBinaryDocValues("dv");
                AssertTrue(dv.AdvanceExact(0));
                AssertEquals(new BytesRef("only"), dv.BinaryValue());
            }
        }
    }

    /// <summary>
    /// Index sorting on a field that no document has: sort must be a no-op, index stays valid.
    /// </summary>
    public virtual void TestAllMissing()
    {
        bool reverse = Random().NextBoolean();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", reverse, Random().NextBoolean() ? SortField.STRING_FIRST : null)));
            iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 10, 30));
            int numDocs = AtLeast(50);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StoredField("ord", i));
                    w.AddDocument(doc);
                }

                if (Random().NextBoolean())
                {
                    w.ForceMerge(1);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(numDocs, reader.MaxDoc());
            }
        }
    }

    /// <summary>
    /// The index sort is immutable: a binary sort can only be set on a new index, and cannot be added
    /// to, or changed on, an existing one.
    /// </summary>
    public virtual void TestIndexSortOnlyOnNewIndex()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            // a plain (unsorted) index
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new BinaryDocValuesField("dv", new BytesRef("a")));
                w.AddDocument(doc);
                w.Commit();
            }

            // a binary index sort cannot be retrofitted onto the existing unsorted index
            Lucene.Index.IndexWriterConfig sortedConfig = NewIndexWriterConfig().SetIndexSort(new Sort(new BinarySortField("dv", false)));
            ExpectThrows(typeof(ArgumentException), (() => new Lucene.Index.IndexWriter(dir, sortedConfig)));
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            // a new index created with the binary sort
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetIndexSort(new Sort(new BinarySortField("dv", false)))))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new BinaryDocValuesField("dv", new BytesRef("a")));
                w.AddDocument(doc);
                w.Commit();
            }

            // reopening with the same sort is fine
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetIndexSort(new Sort(new BinarySortField("dv", false)))))
            {
                AssertEquals(1, w.GetDocStats().maxDoc);
            }

            // reopening with a different binary sort is rejected
            Lucene.Index.IndexWriterConfig changed = NewIndexWriterConfig().SetIndexSort(new Sort(new BinarySortField("dv", true)));
            ExpectThrows(typeof(ArgumentException), (() => new Lucene.Index.IndexWriter(dir, changed)));
        }
    }

    public virtual void TestSingleSegment()
    {
        AssertIndexSorted(false, false, false);
    }

    public virtual void TestReverse()
    {
        AssertIndexSorted(false, true, false);
    }

    public virtual void TestMultiSegmentMerge()
    {
        AssertIndexSorted(true, false, false);
        AssertIndexSorted(true, true, false);
    }

    public virtual void TestWithMissingValues()
    {
        AssertIndexSorted(false, false, true);
        AssertIndexSorted(true, false, true);
        AssertIndexSorted(true, true, true);
    }

    /// <summary>
    /// Mixes empty (zero-length) values with non-empty ones and missing values.
    /// </summary>
    public virtual void TestEmptyByteValues()
    {
        bool reverse = Random().NextBoolean();
        object missingValue = Random().NextBoolean() ? SortField.STRING_FIRST : SortField.STRING_LAST;
        bool missingLast = missingValue == SortField.STRING_LAST;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", reverse, missingValue)));
            iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 10, 30));
            int numDocs = AtLeast(100);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    int r = Random().NextInt(3);
                    if (r == 0)
                    {
                    }
                    else if (r == 1)
                    {
                        doc.Add(new BinaryDocValuesField("dv", new BytesRef(BytesRef.EMPTY_BYTES)));
                    }
                    else
                    {
                        byte[] b = new byte[TestUtil.NextInt(Random(), 1, 5)];
                        Random().NextBytes(b);
                        doc.Add(new BinaryDocValuesField("dv", new BytesRef(b)));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertLeavesSorted(reader, reverse, missingLast);
            }
        }
    }

    /// <summary>
    /// Index sorting with document blocks (nested documents): the sort value lives on the parent
    /// document, and blocks must stay intact and ordered by their parent's value.
    /// </summary>
    public virtual void TestNestedBlocks()
    {
        bool reverse = Random().NextBoolean();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("sort", reverse)));
            iwc.SetParentField("parent");
            iwc.SetMergePolicy(NewLogMergePolicy());
            int numBlocks = AtLeast(80);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int b = 0; b < numBlocks; b++)
                {
                    IList<Lucene.Document.Document> block = new List<Lucene.Document.Document>();
                    int numChildren = Random().NextInt(3);
                    for (int c = 0; c < numChildren; c++)
                    {
                        Lucene.Document.Document child = new Lucene.Document.Document();
                        child.Add(new StoredField("block", b));
                        child.Add(new StoredField("role", "child"));
                        block.Add(child);
                    }

                    Lucene.Document.Document parent = new Lucene.Document.Document();
                    byte[] val = new byte[TestUtil.NextInt(Random(), 1, 10)];
                    Random().NextBytes(val);
                    parent.Add(new BinaryDocValuesField("sort", new BytesRef(val)));
                    parent.Add(new StoredField("block", b));
                    parent.Add(new StoredField("role", "parent"));
                    block.Add(parent);
                    w.AddDocuments(block);
                    if (Rarely())
                    {
                        w.Commit();
                    }
                }

                if (Random().NextBoolean())
                {
                    w.ForceMerge(1);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    LeafReader leaf = ctx.Reader();
                    NumericDocValues parents = leaf.GetNumericDocValues("parent");
                    BinaryDocValues sort = leaf.GetBinaryDocValues("sort");
                    StoredFields storedFields = leaf.StoredFields();
                    BytesRef previous = null;
                    int previousDoc = -1;
                    int doc;
                    while ((doc = parents.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        AssertTrue("parent must have the sort value", sort.AdvanceExact(doc));
                        BytesRef current = BytesRef.DeepCopyOf(sort.BinaryValue());
                        AssertEquals("parent", storedFields.Document(doc)["role"]);
                        int block = int.Parse(storedFields.Document(doc)["block"]);
                        // every doc preceding this parent (back to the previous parent) is one of its children
                        // and belongs to the same block: the block stayed intact through sort + merge.
                        for (int d = previousDoc + 1; d < doc; d++)
                        {
                            AssertEquals("child", storedFields.Document(d)["role"]);
                            AssertEquals(block, int.Parse(storedFields.Document(d)["block"]));
                        }

                        if (previous != null)
                        {
                            int cmp = previous.CompareTo(current);
                            if (reverse)
                            {
                                cmp = -cmp;
                            }

                            AssertTrue("parent sort values out of order: " + previous + " vs " + current, cmp <= 0);
                        }

                        previous = current;
                        previousDoc = doc;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Deleting documents and then merging must keep the surviving documents sorted.
    /// </summary>
    public virtual void TestDeletes()
    {
        bool reverse = Random().NextBoolean();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", reverse)));
            iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 50));
            int numDocs = AtLeast(200);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
                    byte[] b = new byte[TestUtil.NextInt(Random(), 1, 8)];
                    Random().NextBytes(b);
                    doc.Add(new BinaryDocValuesField("dv", new BytesRef(b)));
                    w.AddDocument(doc);
                }

                for (int i = 0; i < numDocs; i++)
                {
                    if (Random().NextInt(3) == 0)
                    {
                        w.DeleteDocuments(new Term("id", Convert.ToString(i)));
                    }
                }

                w.ForceMerge(1);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertLeavesSorted(reader, reverse, false);
            }
        }
    }

    /// <summary>
    /// Binary sort combined with a numeric sort, as primary and as secondary.
    /// </summary>
    public virtual void TestMultipleSortFields()
    {
        foreach (bool binaryFirst in new bool[]
        {
            true,
            false
        }

        )
        {
            using (Lucene.Store.Directory dir = NewDirectory())
            {
                SortField binary = new BinarySortField("bin", false);
                SortField numeric = new SortField("num", SortField.Type.LONG, false);
                Sort sort = binaryFirst ? new Sort(binary, numeric) : new Sort(numeric, binary);
                Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
                iwc.SetIndexSort(sort);
                iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 50));
                int numDocs = AtLeast(200);
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        // low cardinality on both so ties on the primary are common, exercising the secondary
                        byte[] b = new[]
                        {
                            (byte)(Random().NextInt(4))
                        };
                        doc.Add(new BinaryDocValuesField("bin", new BytesRef(b)));
                        doc.Add(new NumericDocValuesField("num", Random().NextInt(4)));
                        w.AddDocument(doc);
                    }

                    w.ForceMerge(1);
                }

                using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    LeafReader leaf = GetOnlyLeafReader(reader);
                    BinaryDocValues bin = leaf.GetBinaryDocValues("bin");
                    NumericDocValues num = leaf.GetNumericDocValues("num");
                    BytesRef prevBin = null;
                    long prevNum = 0;
                    for (int doc = 0; doc < leaf.MaxDoc(); doc++)
                    {
                        AssertTrue(bin.AdvanceExact(doc));
                        AssertTrue(num.AdvanceExact(doc));
                        BytesRef curBin = BytesRef.DeepCopyOf(bin.BinaryValue());
                        long curNum = num.LongValue();
                        if (doc > 0)
                        {
                            if (binaryFirst)
                            {
                                int c = prevBin.CompareTo(curBin);
                                AssertTrue(c <= 0);
                                if (c == 0)
                                {
                                    AssertTrue(prevNum <= curNum);
                                }
                            }
                            else
                            {
                                AssertTrue(prevNum <= curNum);
                                if (prevNum == curNum)
                                {
                                    AssertTrue(prevBin.CompareTo(curBin) <= 0);
                                }
                            }
                        }

                        prevBin = curBin;
                        prevNum = curNum;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Two binary doc-values fields in the same segment, used together as a two-level index sort.
    /// </summary>
    public virtual void TestMultipleBinaryFields()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("a", false), new BinarySortField("b", false)));
            iwc.SetMaxBufferedDocs(25);
            // keep the flush-sorted segments separate
            iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
            int numDocs = 300;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // low cardinality so ties on 'a' exercise 'b'
                    byte[] a = new[]
                    {
                        (byte)(Random().NextInt(3))
                    };
                    byte[] b = new byte[TestUtil.NextInt(Random(), 1, 6)];
                    Random().NextBytes(b);
                    doc.Add(new BinaryDocValuesField("a", new BytesRef(a)));
                    doc.Add(new BinaryDocValuesField("b", new BytesRef(b)));
                    w.AddDocument(doc);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertTrue("expected multiple flush-sorted segments", reader.Leaves().Count > 1);
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    BinaryDocValues da = ctx.Reader().GetBinaryDocValues("a");
                    BinaryDocValues db = ctx.Reader().GetBinaryDocValues("b");
                    BytesRef prevA = null;
                    BytesRef prevB = null;
                    for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
                    {
                        AssertTrue(da.AdvanceExact(doc));
                        AssertTrue(db.AdvanceExact(doc));
                        BytesRef a = BytesRef.DeepCopyOf(da.BinaryValue());
                        BytesRef b = BytesRef.DeepCopyOf(db.BinaryValue());
                        if (prevA != null)
                        {
                            int c = prevA.CompareTo(a);
                            AssertTrue("primary binary field out of order", c <= 0);
                            if (c == 0)
                            {
                                AssertTrue("secondary binary field out of order", prevB.CompareTo(b) <= 0);
                            }
                        }

                        prevA = a;
                        prevB = b;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Mixes a custom {@link BinarySortField} subclass ({@link FirstValueSortField}, which decodes its
    /// value) with a default binary sort field and a numeric sort field in a single index sort. Also
    /// exercises two binary doc-values fields in the same segment, through flush, merge and reopen.
    /// </summary>
    public virtual void TestMixCustomAndDefaultSortFields()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Sort sort = new Sort(new FirstValueSortField("a", false), new BinarySortField("b", false), new SortField("n", SortField.Type.LONG, false)); // numeric
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(sort);
            iwc.SetMaxBufferedDocs(25);
            iwc.SetMergePolicy(Random().NextBoolean() ? NoMergePolicy.INSTANCE : NewLogMergePolicy());
            int numDocs = AtLeast(300);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    IList<byte[]> aValues = new List<byte[]>();
                    // low-card first value -> ties
                    aValues.Add(new byte[] { (byte)(Random().NextInt(3)) });
                    if (Random().NextBoolean())
                    {
                        byte[] extra = new byte[TestUtil.NextInt(Random(), 1, 4)];
                        Random().NextBytes(extra);
                        aValues.Add(extra);
                    }

                    doc.Add(new BinaryDocValuesField("a", EncodeValues(aValues)));
                    doc.Add(new BinaryDocValuesField("b", new BytesRef(new byte[] { (byte)(Random().NextInt(3)) })));
                    doc.Add(new NumericDocValuesField("n", Random().NextInt(5)));
                    w.AddDocument(doc);
                }

                if (Random().NextBoolean())
                {
                    w.ForceMerge(1);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                // the persisted sort deserializes through three different providers
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    AssertEquals(sort, ctx.Reader().GetMetaData().sort);
                    BinaryDocValues da = ctx.Reader().GetBinaryDocValues("a");
                    BinaryDocValues db = ctx.Reader().GetBinaryDocValues("b");
                    NumericDocValues dn = ctx.Reader().GetNumericDocValues("n");
                    BytesRef prevA = null;
                    BytesRef prevB = null;
                    long prevN = 0;
                    for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
                    {
                        AssertTrue(da.AdvanceExact(doc));
                        AssertTrue(db.AdvanceExact(doc));
                        AssertTrue(dn.AdvanceExact(doc));
                        BytesRef a = BytesRef.DeepCopyOf(da.BinaryValue());
                        BytesRef b = BytesRef.DeepCopyOf(db.BinaryValue());
                        long n = dn.LongValue();
                        if (prevA != null)
                        {
                            int ca = FirstValueSortField.FirstValue(prevA).CompareTo(FirstValueSortField.FirstValue(a)); // decodes the first value
                            AssertTrue("custom primary out of order", ca <= 0);
                            if (ca == 0)
                            {
                                int cb = prevB.CompareTo(b);
                                AssertTrue("default binary secondary out of order", cb <= 0);
                                if (cb == 0)
                                {
                                    AssertTrue("numeric tertiary out of order", prevN <= n);
                                }
                            }
                        }

                        prevA = a;
                        prevB = b;
                        prevN = n;
                    }
                }
            }
        }
    }

    /// <summary>
    /// addIndexes(CodecReader...) merges already-sorted segments into a sorted index.
    /// </summary>
    public virtual void TestAddIndexes()
    {
        bool reverse = Random().NextBoolean();
        Sort sort = new Sort(new BinarySortField("dv", reverse));
        using (Lucene.Store.Directory src1 = NewDirectory())
        using (Lucene.Store.Directory src2 = NewDirectory())
        using (Lucene.Store.Directory dest = NewDirectory())
        {
            IndexRandom(src1, sort, AtLeast(100));
            IndexRandom(src2, sort, AtLeast(100));
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(sort);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dest, iwc))
            using (Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(src1))
            using (Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(src2))
            {
                IList<CodecReader> readers = new List<CodecReader>();
                foreach (LeafReaderContext ctx in r1.Leaves())
                {
                    readers.Add(SlowCodecReaderWrapper.Wrap(ctx.Reader()));
                }

                foreach (LeafReaderContext ctx in r2.Leaves())
                {
                    readers.Add(SlowCodecReaderWrapper.Wrap(ctx.Reader()));
                }

                w.AddIndexes(readers.ToArray());
                w.ForceMerge(1);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dest))
            {
                AssertLeavesSorted(reader, reverse, false);
            }
        }
    }

    /// <summary>
    /// Verifies parity of the produced order with sorting the same values as SortedDocValues.
    /// </summary>
    public virtual void TestParityWithSortedDocValues()
    {
        int numDocs = AtLeast(300);
        bool reverse = Random().NextBoolean();
        IList<byte[]> values = new List<byte[]>();
        for (int i = 0; i < numDocs; i++)
        {
            // low cardinality so SortedDocValues is a fair comparison
            byte[] b = new byte[TestUtil.NextInt(Random(), 1, 6)];
            Random().NextBytes(b);
            values.Add(b);
        }

        int[] binaryOrder = IndexAndReadStoredOrder(values, new BinarySortField("dv", reverse), true);
        int[] sortedOrder = IndexAndReadStoredOrder(values, new SortField("dv", SortField.Type.STRING, reverse), false);
        // Ties between equal byte[] values may be broken differently; compare the sequence of values
        // rather than the original ords.
        for (int i = 0; i < numDocs; i++)
        {
            AssertArrayEquals("mismatch at position " + i, values[binaryOrder[i]], values[sortedOrder[i]]);
        }
    }

    /// <summary>
    /// Uses {@link BinarySortField} to sort search results (the {@code getComparator} path).
    /// </summary>
    public virtual void TestSearchSort()
    {
        bool reverse = Random().NextBoolean();
        object missingValue = Random().NextBoolean() ? SortField.STRING_FIRST : SortField.STRING_LAST;
        bool missingLast = missingValue == SortField.STRING_LAST;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = AtLeast(100);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (Random().NextInt(5) != 0)
                    {
                        byte[] b = new byte[TestUtil.NextInt(Random(), 0, 8)];
                        Random().NextBytes(b);
                        doc.Add(new BinaryDocValuesField("dv", new BytesRef(b)));
                    }

                    w.AddDocument(doc);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                TopFieldDocs td = searcher.Search(MatchAllDocsQuery.INSTANCE, reader.MaxDoc(), new Sort(new BinarySortField("dv", reverse, missingValue)));
                BytesRef previous = null;
                bool previousMissing = false;
                bool first = true;
                foreach (ScoreDoc sd in td.scoreDocs)
                {
                    BytesRef current = (BytesRef)(((FieldDoc)(sd)).fields.GetValue(0));
                    bool missing = current == null;
                    if (first == false)
                    {
                        int cmp = CompareForSort(previous, previousMissing, current, missing, missingLast);
                        if (reverse)
                        {
                            cmp = -cmp;
                        }

                        AssertTrue("search results out of order", cmp <= 0);
                    }

                    previous = current;
                    previousMissing = missing;
                    first = false;
                }
            }
        }
    }

    /// <summary>
    /// End-to-end test of the value-source extension point with a key that must be <em>decoded</em>
    /// from the binary value (the raw bytes are not sortable as-is). {@link FirstValueSortField} sorts
    /// on the first of several length-prefixed values, mirroring how a multi-valued field is encoded.
    /// The sort is persisted, reopened (which deserializes it through the custom {@link
    /// SortFieldProvider} and runs {@code CheckIndex}) and merged, then the stored order is verified
    /// against the decoded key — proving the derived key survives serialization and is used on merge.
    /// </summary>
    public virtual void TestFirstValueSortKeyIndexSort()
    {
        bool reverse = Random().NextBoolean();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new FirstValueSortField("dv", reverse)));
            iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 50));
            iwc.SetMergePolicy(NewLogMergePolicy());
            int numDocs = AtLeast(200);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new BinaryDocValuesField("dv", EncodeValues(RandomValues())));
                    w.AddDocument(doc);
                    if (Random().NextInt(30) == 0)
                    {
                        w.Commit();
                    }
                }

                if (Random().NextBoolean())
                {
                    w.ForceMerge(1);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    // the persisted sort was deserialized through FirstValueSortField.Provider
                    AssertEquals(new Sort(new FirstValueSortField("dv", reverse)), ctx.Reader().GetMetaData().sort);
                    BinaryDocValues dv = ctx.Reader().GetBinaryDocValues("dv");
                    BytesRef previous = null;
                    for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
                    {
                        AssertTrue(dv.AdvanceExact(doc));
                        BytesRef current = BytesRef.DeepCopyOf(dv.BinaryValue());
                        if (previous != null)
                        {
                            int cmp = FirstValueSortField.FirstValue(previous).CompareTo(FirstValueSortField.FirstValue(current));
                            if (reverse)
                            {
                                cmp = -cmp;
                            }

                            AssertTrue("custom order violated", cmp <= 0);
                        }

                        previous = current;
                    }
                }
            }
        }
    }

    private IList<byte[]> RandomValues()
    {
        int count = TestUtil.NextInt(Random(), 1, 3);
        IList<byte[]> values = new List<byte[]>();
        for (int i = 0; i < count; i++)
        {
            byte[] b = new byte[TestUtil.NextInt(Random(), 1, 8)];
            Random().NextBytes(b);
            values.Add(b);
        }

        return values;
    }

    /// <summary>
    /// Encodes values as {@code [vInt length][bytes]} pairs, like a multi-valued binary field.
    /// </summary>
    private static BytesRef EncodeValues(IList<byte[]> values)
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        try
        {
            foreach (byte[] v in values)
            {
                @out.WriteVInt(v.Length);
                @out.WriteBytes(v, 0, v.Length);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new InvalidOperationException(e.Message, e);
        }

        return new BytesRef(@out.ToArrayCopy());
    }

    /// <summary>
    /// Selecting the MIN value of a multi-valued, self-describing binary field ({@link
    /// MinValueSortField}). Forces many small flushed segments (no force-merge) so each is sorted at
    /// flush using the value source, and also covers the merge case; the order is verified against the
    /// per-document minimum value.
    /// </summary>
    public virtual void TestMinValueSortKey()
    {
        bool reverse = Random().NextBoolean();
        bool merge = Random().NextBoolean();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new MinValueSortField("dv", reverse)));
            // force frequent flushes
            iwc.SetMaxBufferedDocs(25);
            iwc.SetMergePolicy(merge ? NewLogMergePolicy() : NoMergePolicy.INSTANCE);
            int numDocs = 400;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    int count = TestUtil.NextInt(Random(), 1, 4);
                    IList<byte[]> values = new List<byte[]>();
                    for (int v = 0; v < count; v++)
                    {
                        byte[] b = new byte[TestUtil.NextInt(Random(), 1, 6)];
                        Random().NextBytes(b);
                        values.Add(b);
                    }

                    doc.Add(new BinaryDocValuesField("dv", EncodeValues(values)));
                    w.AddDocument(doc);
                }

                if (merge && Random().NextBoolean())
                {
                    w.ForceMerge(1);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                if (merge == false)
                {
                    AssertTrue("expected multiple flush-sorted segments", reader.Leaves().Count > 1);
                }

                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    AssertEquals(new Sort(new MinValueSortField("dv", reverse)), ctx.Reader().GetMetaData().sort);
                    BinaryDocValues dv = ctx.Reader().GetBinaryDocValues("dv");
                    BytesRef previous = null;
                    for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
                    {
                        AssertTrue(dv.AdvanceExact(doc));
                        BytesRef key = BytesRef.DeepCopyOf(MinValueSortField.Min(dv.BinaryValue()));
                        if (previous != null)
                        {
                            int cmp = previous.CompareTo(key);
                            if (reverse)
                            {
                                cmp = -cmp;
                            }

                            AssertTrue("min-value order violated", cmp <= 0);
                        }

                        previous = key;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Exercises a non-natural {@link Comparator} through both the flush ({@link
    /// IndexSorter#getDocComparator}) and merge ({@link IndexSorter#getComparableValues}) comparison
    /// paths.
    /// </summary>
    public virtual void TestCustomComparator()
    {
        // order by length first, then by unsigned bytes
        IComparer<BytesRef> cmp = Comparator.ComparingInt(((BytesRef b) => b.length)).ThenComparing(Comparator.NaturalOrder<BytesRef>());
        IndexSorter.BinarySorter sorter = new IndexSorter.BinarySorter("test", false, cmp, ((r) => DocValues.GetBinary(r, "dv")));
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = AtLeast(100);
            // keep segments separate so the merge-path check below sees more than one leaf
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    byte[] b = new byte[TestUtil.NextInt(Random(), 1, 8)];
                    Random().NextBytes(b);
                    doc.Add(new BinaryDocValuesField("dv", new BytesRef(b)));
                    w.AddDocument(doc);
                    if (i == numDocs / 2)
                    {
                        w.Commit();
                    }
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                // flush path: random pairs within a leaf must follow the comparator
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    LeafReader leaf = ctx.Reader();
                    IndexSorter.DocComparator dc = sorter.GetDocComparator(leaf, leaf.MaxDoc());
                    IList<BytesRef> docValues = ReadAll(leaf, "dv");
                    for (int iter = 0; iter < 200; iter++)
                    {
                        int a = Random().NextInt(leaf.MaxDoc());
                        int b = Random().NextInt(leaf.MaxDoc());
                        AssertEquals(Integer.Signum(cmp.Compare(docValues[a], docValues[b])), Integer.Signum(dc(a, b)));
                    }
                }

                // merge path: advancing every segment in lock-step, cross-segment compares must follow the
                // comparator
                if (reader.Leaves().Count >= 2)
                {
                    List<LeafReader> leaves = new List<LeafReader>();
                    foreach (LeafReaderContext ctx in reader.Leaves())
                    {
                        leaves.Add(ctx.Reader());
                    }

                    IndexSorter.ComparableValues cv = sorter.GetComparableValues(leaves);
                    IList<IList<BytesRef>> values = new List<IList<BytesRef>>();
                    foreach (LeafReader leaf in leaves)
                    {
                        values.Add(ReadAll(leaf, "dv"));
                    }

                    int n = leaves.Count;
                    int maxCommon = leaves[0].MaxDoc();
                    foreach (LeafReader leaf in leaves)
                    {
                        maxCommon = Math.Min(maxCommon, leaf.MaxDoc());
                    }

                    for (int doc = 0; doc < maxCommon; doc++)
                    {
                        for (int r = 0; r < n; r++)
                        {
                            cv.SetTopValue(r, doc);
                        }

                        for (int a = 0; a < n; a++)
                        {
                            for (int b = 0; b < n; b++)
                            {
                                AssertEquals(Integer.Signum(cmp.Compare(values[a][doc], values[b][doc])), Integer.Signum(cv.Compare(a, b)));
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Randomized stress test over values, missing, duplicates, commits, deletes and merges.
    /// </summary>
    public virtual void TestRandom()
    {
        bool reverse = Random().NextBoolean();
        object missingValue = Random().NextBoolean() ? null : (Random().NextBoolean() ? SortField.STRING_FIRST : SortField.STRING_LAST);
        bool missingLast = missingValue == SortField.STRING_LAST;
        int cardinality = TestUtil.NextInt(Random(), 1, 1000);
        byte[][] pool = new byte[cardinality][];
        for (int i = 0; i < cardinality; i++)
        {
            byte[] b = new byte[TestUtil.NextInt(Random(), 0, 12)];
            Random().NextBytes(b);
            pool[i] = b;
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", reverse, missingValue)));
            if (Random().NextBoolean())
            {
                iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 80));
            }

            iwc.SetMergePolicy(NewLogMergePolicy());
            int numDocs = AtLeast(500);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
                    if (Random().NextInt(8) != 0)
                    {
                        doc.Add(new BinaryDocValuesField("dv", new BytesRef(pool[Random().NextInt(cardinality)])));
                    }

                    w.AddDocument(doc);
                    if (Random().NextInt(100) == 0)
                    {
                        w.Commit();
                    }

                    if (Random().NextInt(100) == 0)
                    {
                        w.DeleteDocuments(new Term("id", Convert.ToString(Random().NextInt(i + 1))));
                    }
                }

                if (Random().NextBoolean())
                {
                    w.ForceMerge(TestUtil.NextInt(Random(), 1, 3));
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertLeavesSorted(reader, reverse, missingLast);
            }
        }
    }

    private void IndexRandom(Lucene.Store.Directory dir, Sort sort, int numDocs)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexSort(sort);
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 50));
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                byte[] b = new byte[TestUtil.NextInt(Random(), 1, 8)];
                Random().NextBytes(b);
                doc.Add(new BinaryDocValuesField("dv", new BytesRef(b)));
                w.AddDocument(doc);
            }
        }
    }

    private static IList<BytesRef> ReadAll(LeafReader leaf, string field)
    {
        IList<BytesRef> values = new List<BytesRef>();
        BinaryDocValues dv = leaf.GetBinaryDocValues(field);
        for (int doc = 0; doc < leaf.MaxDoc(); doc++)
        {
            AssertTrue("test assumes a value on every document", dv.AdvanceExact(doc));
            values.Add(BytesRef.DeepCopyOf(dv.BinaryValue()));
        }

        return values;
    }

    /// <summary>
    /// Asserts every leaf is sorted by "dv" according to the given reverse / missing policy.
    /// </summary>
    private static void AssertLeavesSorted(Lucene.Index.DirectoryReader reader, bool reverse, bool missingLast)
    {
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            BinaryDocValues dv = ctx.Reader().GetBinaryDocValues("dv");
            BytesRef previous = null;
            bool previousMissing = false;
            bool first = true;
            for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
            {
                bool hasValue = dv != null && dv.AdvanceExact(doc);
                BytesRef current = hasValue ? BytesRef.DeepCopyOf(dv.BinaryValue()) : null;
                if (first == false)
                {
                    int cmp = CompareForSort(previous, previousMissing, current, !hasValue, missingLast);
                    if (reverse)
                    {
                        cmp = -cmp;
                    }

                    AssertTrue("values out of order at doc " + doc + ": prev=" + previous + " cur=" + current, cmp <= 0);
                }

                previous = current;
                previousMissing = !hasValue;
                first = false;
            }
        }
    }

    /// <summary>
    /// Indexes random byte[] values, sorts the index, and verifies the order within each leaf.
    /// </summary>
    private void AssertIndexSorted(bool multiSegment, bool reverse, bool missing)
    {
        int numDocs = AtLeast(200);
        object missingValue = missing ? (Random().NextBoolean() ? SortField.STRING_FIRST : SortField.STRING_LAST) : null;
        bool missingLast = missingValue == SortField.STRING_LAST;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(new BinarySortField("dv", reverse, missingValue)));
            if (multiSegment)
            {
                iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 50));
                iwc.SetMergePolicy(NewLogMergePolicy());
            }

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (missing == false || Random().NextInt(5) != 0)
                    {
                        byte[] b = new byte[TestUtil.NextInt(Random(), 0, 12)];
                        Random().NextBytes(b);
                        doc.Add(new BinaryDocValuesField("dv", new BytesRef(b)));
                    }

                    doc.Add(new StoredField("ord", i));
                    w.AddDocument(doc);
                    if (multiSegment && Random().NextInt(50) == 0)
                    {
                        w.Commit();
                    }
                }

                if (multiSegment && Random().NextBoolean())
                {
                    w.ForceMerge(1);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                // Each segment is independently sorted; segments are not globally ordered relative to one
                // another unless merged, so we verify the order within each leaf.
                AssertLeavesSorted(reader, reverse, missingLast);
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    AssertNotNull("index sort not persisted", ctx.Reader().GetMetaData().sort);
                }
            }
        }
    }

    /// <summary>
    /// Compares two (possibly missing) values the way the index sort would, before applying reverse.
    /// </summary>
    private static int CompareForSort(BytesRef a, bool aMissing, BytesRef b, bool bMissing, bool missingLast)
    {
        if (aMissing || bMissing)
        {
            if (aMissing == bMissing)
            {
                return 0;
            }

            int c = aMissing ? -1 : 1;
            return missingLast ? -c : c;
        }

        return a.CompareTo(b);
    }

    private int[] IndexAndReadStoredOrder(IList<byte[]> values, SortField sortField, bool binary)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetIndexSort(new Sort(sortField));
            iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 20, 60));
            iwc.SetMergePolicy(NewLogMergePolicy());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < values.Count; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    BytesRef v = new BytesRef(values[i]);
                    if (binary)
                    {
                        doc.Add(new BinaryDocValuesField("dv", v));
                    }
                    else
                    {
                        doc.Add(new SortedDocValuesField("dv", v));
                    }

                    doc.Add(new StoredField("ord", i));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            IList<int> order = new List<int>();
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leaf = GetOnlyLeafReader(reader);
                StoredFields storedFields = leaf.StoredFields();
                for (int doc = 0; doc < leaf.MaxDoc(); doc++)
                {
                    order.Add(int.Parse(storedFields.Document(doc)["ord"]));
                }
            }

            return order.ToArray();
        }
    }

    /// <summary>
    /// Example value-source extension: the binary value holds one or more {@code [vInt length][bytes]}
    /// values (so the raw bytes are not sortable as-is); the sort key is the <em>first</em> value,
    /// extracted once per document in {@link #getSortKeyDocValues}. The {@link Provider} reconstructs
    /// the field when the index sort is read back, so the same key is produced on merge. It is
    /// registered via {@code META-INF/services/org.apache.lucene.index.SortFieldProvider} under the
    /// test resources.
    /// </summary>
    public sealed class FirstValueSortField : BinarySortField
    {
        internal static readonly string NAME = "FirstValueSortField";
        public FirstValueSortField(string field, bool reverse) : base(field, reverse, null, NAME)
        {
        }

        protected override BinaryDocValues GetSortKeyDocValues(LeafReader reader)
        {
            BinaryDocValues binary = DocValues.GetBinary(reader, GetField());
            return new AnonymousBinaryDocValues(binary);
        }

        private sealed class AnonymousBinaryDocValues : BinaryDocValues
        {
            public override BytesRef BinaryValue()
            {
                return FirstValue(binary.BinaryValue());
            }

            public override int DocID()
            {
                return binary.DocID();
            }

            public override int NextDoc()
            {
                return binary.NextDoc();
            }

            public override int Advance(int t)
            {
                return binary.Advance(t);
            }

            public override bool AdvanceExact(int t)
            {
                return binary.AdvanceExact(t);
            }

            public override long Cost()
            {
                return binary.Cost();
            }

            private readonly BinaryDocValues binary;
            public AnonymousBinaryDocValues(BinaryDocValues binary)
            {
                this.binary = binary;
            }
        }

        internal static BytesRef FirstValue(BytesRef raw)
        {
            ByteArrayDataInput @in = new ByteArrayDataInput(raw.bytes, raw.offset, raw.length);
            int length = @in.ReadVInt();
            return new BytesRef(raw.bytes, @in.GetPosition(), length);
        }

        /// <summary>
        /// Serializes/deserializes a {@link FirstValueSortField}.
        /// </summary>
        public sealed class Provider : SortFieldProvider
        {
            public Provider() : base(NAME)
            {
            }

            public override SortField ReadSortField(Lucene.Store.DataInput @in)
            {
                return new FirstValueSortField(@in.ReadString(), @in.ReadInt() == 1);
            }

            public override void WriteSortField(SortField sf, Lucene.Store.DataOutput @out)
            {
                @out.WriteString(sf.GetField());
                @out.WriteInt(sf.GetReverse() ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// Example value source that selects the <em>minimum</em> value of a multi-valued binary field.
    /// The value is self-describing — a sequence of {@code [vInt length][bytes]} pairs — so the values
    /// are scanned to the end of the {@link BytesRef} and the smallest is returned as the sort key; no
    /// companion field is needed. The {@link Provider} reconstructs the field when the index sort is
    /// read back, so the same key is produced on merge.
    /// </summary>
    public sealed class MinValueSortField : BinarySortField
    {
        internal static readonly string NAME = "MinValueSortField";
        public MinValueSortField(string field, bool reverse) : base(field, reverse, null, NAME)
        {
        }

        protected override BinaryDocValues GetSortKeyDocValues(LeafReader reader)
        {
            BinaryDocValues binary = DocValues.GetBinary(reader, GetField());
            return new AnonymousBinaryDocValues1(binary);
        }

        private sealed class AnonymousBinaryDocValues1 : BinaryDocValues
        {
            public override BytesRef BinaryValue()
            {
                return Min(binary.BinaryValue());
            }

            public override int DocID()
            {
                return binary.DocID();
            }

            public override int NextDoc()
            {
                return binary.NextDoc();
            }

            public override int Advance(int t)
            {
                return binary.Advance(t);
            }

            public override bool AdvanceExact(int t)
            {
                return binary.AdvanceExact(t);
            }

            public override long Cost()
            {
                return binary.Cost();
            }

            private readonly BinaryDocValues binary;
            public AnonymousBinaryDocValues1(BinaryDocValues binary)
            {
                this.binary = binary;
            }
        }

        /// <summary>
        /// Returns the minimum of the {@code [vInt length][bytes]} values packed in {@code raw}, as a
        /// view into {@code raw} (no copy — the value is only used for comparison, per the contract).
        /// </summary>
        internal static BytesRef Min(BytesRef raw)
        {
            ByteArrayDataInput @in = new ByteArrayDataInput(raw.bytes, raw.offset, raw.length);
            BytesRef best = null;
            while (@in.Eof() == false)
            {
                int length = @in.ReadVInt();
                BytesRef value = new BytesRef(raw.bytes, @in.GetPosition(), length);
                @in.SetPosition(@in.GetPosition() + length);
                if (best == null || value.CompareTo(best) < 0)
                {
                    best = value;
                }
            }

            return best;
        }

        /// <summary>
        /// Serializes/deserializes a {@link MinValueSortField}.
        /// </summary>
        public sealed class Provider : SortFieldProvider
        {
            public Provider() : base(NAME)
            {
            }

            public override SortField ReadSortField(Lucene.Store.DataInput @in)
            {
                return new MinValueSortField(@in.ReadString(), @in.ReadInt() == 1);
            }

            public override void WriteSortField(SortField sf, Lucene.Store.DataOutput @out)
            {
                @out.WriteString(sf.GetField());
                @out.WriteInt(sf.GetReverse() ? 1 : 0);
            }
        }
    }
}