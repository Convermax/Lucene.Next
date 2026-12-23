using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Index;
public class TestSortingCodecReader : LuceneTestCase
{
    public virtual void TestSortOnAddIndicesOrd()
    {
        Lucene.Store.Directory tmpDir = NewDirectory();
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(tmpDir, iwc);
        Lucene.Document.Document doc;
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("b")));
        w.AddDocument(doc);
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("a")));
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("b")));
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("b")));
        w.AddDocument(doc);
        w.Commit();
        Sort indexSort = new Sort(new SortedSetSortField("foo", false, SortedSetSelector.Type.MIN));
        using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(tmpDir))
        {
            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                CodecReader wrap = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(ctx.Reader()), indexSort);
                AssertTrue(wrap.ToString(), wrap.ToString().StartsWith("SortingCodecReader("));
                SortingCodecReader sortingCodecReader = (SortingCodecReader)(wrap);
                SortedSetDocValues sortedSetDocValues = sortingCodecReader.GetDocValuesReader().GetSortedSet(ctx.Reader().GetFieldInfos().FieldInfo("foo"));
                sortedSetDocValues.NextDoc();
                AssertEquals(sortedSetDocValues.DocValueCount(), 2);
                sortedSetDocValues.NextDoc();
                AssertEquals(sortedSetDocValues.DocValueCount(), 1);
                AssertEquals(sortedSetDocValues.NextDoc(), DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        IOUtils.Dispose(w, dir, tmpDir);
    }

    public virtual void TestSortOnAddIndicesInt()
    {
        Lucene.Store.Directory tmpDir = NewDirectory();
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(tmpDir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 18));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", -1));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 7));
        w.AddDocument(doc);
        w.Commit();
        w.Dispose();
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
        iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetIndexSort(indexSort);
        w = new Lucene.Index.IndexWriter(dir, iwc);
        using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(tmpDir))
        {
            IList<CodecReader> readers = new List<CodecReader>();
            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                CodecReader wrap = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(ctx.Reader()), indexSort);
                AssertTrue(wrap.ToString(), wrap.ToString().StartsWith("SortingCodecReader("));
                readers.Add(wrap);
            }

            w.AddIndexes(readers.ToArray());
        }

        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals(-1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(7, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(18, values.LongValue());
        AssertNotNull(leaf.GetMetaData().sort);
        IOUtils.Dispose(r, w, dir, tmpDir);
    }

    // merge workers read a sorted segment's vectors in parallel, each through its own copy, while the
    // merging thread reads the original
    public virtual void TestVectorValuesCopiesReadInParallel()
    {
        int numDocs = AtLeast(1000);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec())))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("foo", Random().NextInt()));
                    doc.Add(new KnnFloatVectorField("float", new float[] { i, 1 }));
                    doc.Add(new KnnByteVectorField("byte", new byte[] { (byte)i, (byte)(i >> 8) }));
                    short[] float16 = new short[] { FloatUtils.FloatToFloat16(i), FloatUtils.FloatToFloat16(1) };
                    doc.Add(new KnnFloat16VectorField("float16", float16, VectorSimilarityFunction.EUCLIDEAN));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            ExecutorService executor = Executors.NewFixedThreadPool(4, new NamedThreadFactory("copy"));
            try
            {
                using (DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    CodecReader sorted = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(GetOnlyLeafReader(reader)), new Sort(new SortField("foo", SortField.Type.INT)));
                    KnnVectorsReader vectors = sorted.GetVectorReader();
                    foreach (KnnVectorValues values in ListUtils.Of<KnnVectorValues>(vectors.GetFloatVectorValues("float"), vectors.GetByteVectorValues("byte"), vectors.GetFloat16VectorValues("float16")))
                    {
                        object[] expected = ReadAll(values);
                        IList<Future<object[]>> workers = new List<Future<object[]>>();
                        for (int t = 0; t < 4; t++)
                        {
                            KnnVectorValues copy = values.Copy();
                            workers.Add(executor.Submit(() => ReadAll(copy)));
                        }

                        AssertArrayEquals(expected, ReadAll(values));
                        foreach (Future<object[]> worker in workers)
                        {
                            AssertArrayEquals(expected, worker.Get());
                        }
                    }
                }
            }
            finally
            {
                executor.Shutdown();
                AssertTrue(executor.AwaitTermination(1, TimeUnit.MINUTES));
            }
        }
    }

    /// <summary>
    /// The vectors in doc order.
    /// </summary>
    private static object[] ReadAll(KnnVectorValues values)
    {
        object[] vectors = new object[values.Size()];
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            vectors[doc] = values switch
            {
                FloatVectorValues f => f.VectorValue(it.Index()).Clone(),
                ByteVectorValues b => b.VectorValue(it.Index()).Clone(),
                Float16VectorValues h => h.VectorValue(it.Index()).Clone(),
                _ => throw new InvalidOperationException("" + values)
            };
        }

        return vectors;
    }

    public virtual void TestSortOnAddIndicesRandom()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = AtLeast(200);
            int actualNumDocs;
            IList<int> docIds = new List<int>(numDocs);
            for (int i = 0; i < numDocs; i++)
            {
                docIds.Add(i);
            }

            Collections.Shuffle(docIds, Random());
            // If true, index a vector and points for every doc
            bool dense = Random().NextBoolean();
            using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    int docId = docIds[i];
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("string_id", Convert.ToString(docId), Field.Store.YES));
                    if (dense || docId % 3 == 0)
                    {
                        doc.Add(new LongPoint("point_id", docId));
                    }

                    string s = RandomStrings.RandomRealisticUnicodeOfLength(Random(), 25);
                    doc.Add(new TextField("text_field", s, Field.Store.YES));
                    doc.Add(new BinaryDocValuesField("text_field", new BytesRef(s)));
                    doc.Add(new TextField("another_text_field", s, Field.Store.YES));
                    doc.Add(new BinaryDocValuesField("another_text_field", new BytesRef(s)));
                    doc.Add(new SortedNumericDocValuesField("sorted_numeric_dv", docId));
                    doc.Add(new SortedDocValuesField("binary_sorted_dv", new BytesRef(Convert.ToString(docId))));
                    doc.Add(new BinaryDocValuesField("binary_dv", new BytesRef(Convert.ToString(docId))));
                    doc.Add(new SortedSetDocValuesField("sorted_set_dv", new BytesRef(Convert.ToString(docId))));
                    if (dense || docId % 2 == 0)
                    {
                        doc.Add(new KnnFloatVectorField("vector", new float[] { (float)(docId) }));
                    }

                    doc.Add(new NumericDocValuesField("foo", Random().NextInt(20)));
                    FieldType ft = new FieldType(StringField.TYPE_NOT_STORED);
                    ft.SetStoreTermVectors(true);
                    doc.Add(new Lucene.Document.Field("term_vectors", "test" + docId, ft));
                    if (Rarely() == false)
                    {
                        doc.Add(new NumericDocValuesField("id", docId));
                        doc.Add(new SortedSetDocValuesField("sorted_set_sort_field", new BytesRef(String.Format(Locale.ROOT, "{0:D6}", docId))));
                        doc.Add(new SortedDocValuesField("sorted_binary_sort_field", new BytesRef(String.Format(Locale.ROOT, "{0:D6}", docId))));
                        doc.Add(new SortedNumericDocValuesField("sorted_numeric_sort_field", docId));
                    }
                    else
                    {
                        doc.Add(new NumericDocValuesField("alt_id", docId));
                    }

                    iw.AddDocument(doc);
                    if (i > 0 && Random().NextInt(5) == 0)
                    {
                        int id = RandomPicks.RandomFrom(Random(), docIds.SubList(0, i));
                        iw.DeleteDocuments(new Term("string_id", Convert.ToString(id)));
                    }
                }

                iw.Commit();
                actualNumDocs = iw.GetDocStats().numDocs;
            }

            Sort indexSort = RandomPicks.RandomFrom(Random(), DummyArrays.AsList(new Sort(new SortField("id", SortField.Type.INT), new SortField("alt_id", SortField.Type.INT)), new Sort(new SortedSetSortField("sorted_set_sort_field", false), new SortField("alt_id", SortField.Type.INT)), new Sort(new SortedNumericSortField("sorted_numeric_sort_field", SortField.Type.INT), new SortField("alt_id", SortField.Type.INT)), new Sort(new SortField("sorted_binary_sort_field", SortField.Type.STRING, false), new SortField("alt_id", SortField.Type.INT))));
            using (Lucene.Store.Directory sortDir = NewDirectory())
            {
                using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(sortDir, NewIndexWriterConfig().SetIndexSort(indexSort)))
                {
                    using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                    {
                        IList<CodecReader> readers = new List<CodecReader>();
                        foreach (LeafReaderContext ctx in reader.Leaves())
                        {
                            CodecReader wrap = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(ctx.Reader()), indexSort);
                            readers.Add(wrap);
                            TermVectorsReader termVectorsReader = wrap.GetTermVectorsReader();
                            TermVectorsReader clone = termVectorsReader.Clone();
                            AssertNotSame(termVectorsReader, clone);
                            clone.Dispose();
                        }

                        writer.AddIndexes(readers.ToArray());
                    }

                    AssumeTrue("must have at least one doc", actualNumDocs > 0);
                    using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer))
                    {
                        LeafReader leaf = GetOnlyLeafReader(r);
                        AssertEquals(actualNumDocs, leaf.MaxDoc());
                        BinaryDocValues binary_dv = leaf.GetBinaryDocValues("binary_dv");
                        SortedNumericDocValues sorted_numeric_dv = leaf.GetSortedNumericDocValues("sorted_numeric_dv");
                        SortedSetDocValues sorted_set_dv = leaf.GetSortedSetDocValues("sorted_set_dv");
                        SortedDocValues binary_sorted_dv = leaf.GetSortedDocValues("binary_sorted_dv");
                        FloatVectorValues vectorValues = leaf.GetFloatVectorValues("vector");
                        KnnVectorsReader vectorsReader = ((CodecReader)(leaf)).GetVectorReader();
                        HnswGraph graph;
                        if (vectorsReader is HnswGraphProvider hnswGraphProvider)
                        {
                            graph = hnswGraphProvider.GetGraph("vector");
                        }
                        else
                        {
                            graph = null;
                        }

                        NumericDocValues ids = leaf.GetNumericDocValues("id");
                        long prevValue = -1;
                        bool usingAltIds = false;
                        KnnVectorValues.DocIndexIterator valuesIterator = vectorValues.GetEnumerator();
                        for (int i = 0; i < actualNumDocs; i++)
                        {
                            int idNext = ids.NextDoc();
                            if (idNext == DocIdSetIterator.NO_MORE_DOCS)
                            {
                                AssertFalse(usingAltIds);
                                usingAltIds = true;
                                ids = leaf.GetNumericDocValues("alt_id");
                                idNext = ids.NextDoc();
                                binary_dv = leaf.GetBinaryDocValues("binary_dv");
                                sorted_numeric_dv = leaf.GetSortedNumericDocValues("sorted_numeric_dv");
                                sorted_set_dv = leaf.GetSortedSetDocValues("sorted_set_dv");
                                binary_sorted_dv = leaf.GetSortedDocValues("binary_sorted_dv");
                                vectorValues = leaf.GetFloatVectorValues("vector");
                                valuesIterator = vectorValues.GetEnumerator();
                                prevValue = -1;
                            }

                            AssertTrue(prevValue + " < " + ids.LongValue(), prevValue < ids.LongValue());
                            prevValue = ids.LongValue();
                            AssertTrue(binary_dv.AdvanceExact(idNext));
                            AssertTrue(sorted_numeric_dv.AdvanceExact(idNext));
                            AssertTrue(sorted_set_dv.AdvanceExact(idNext));
                            AssertTrue(binary_sorted_dv.AdvanceExact(idNext));
                            if (dense || prevValue % 2 == 0)
                            {
                                AssertEquals(idNext, valuesIterator.Advance(idNext));
                                if (graph != null && graph.Size() > 0)
                                {
                                    graph.Seek(0, valuesIterator.Index());
                                    AssertNotEquals(DocIdSetIterator.NO_MORE_DOCS, graph.NextNeighbor());
                                }
                            }

                            AssertEquals(new BytesRef(ids.LongValue() + ""), binary_dv.BinaryValue());
                            AssertEquals(new BytesRef(ids.LongValue() + ""), binary_sorted_dv.LookupOrd(binary_sorted_dv.OrdValue()));
                            AssertEquals(new BytesRef(ids.LongValue() + ""), sorted_set_dv.LookupOrd(sorted_set_dv.NextOrd()));
                            AssertEquals(1, sorted_set_dv.DocValueCount());
                            AssertEquals(1, sorted_numeric_dv.DocValueCount());
                            AssertEquals(ids.LongValue(), sorted_numeric_dv.NextValue());
                            if (dense || prevValue % 2 == 0)
                            {
                                float[] vectorValue = vectorValues.VectorValue(valuesIterator.Index());
                                AssertEquals(1, vectorValue.Length);
                                AssertEquals((float)(ids.LongValue()), vectorValue[0], 0.001F);
                            }

                            Fields termVectors = leaf.TermVectors()[idNext];
                            AssertTrue(termVectors.Terms("term_vectors").GetEnumerator().SeekExact(new BytesRef("test" + ids.LongValue())));
                            AssertEquals(Convert.ToString(ids.LongValue()), leaf.StoredFields().Document(idNext)["string_id"]);
                            IndexSearcher searcher = new IndexSearcher(r);
                            TopDocs result = searcher.Search(LongPoint.NewExactQuery("point_id", ids.LongValue()), 10);
                            if (dense || ids.LongValue() % 3 == 0)
                            {
                                AssertEquals(1, result.totalHits.value);
                                AssertEquals(idNext, result.scoreDocs[0].doc);
                            }
                            else
                            {
                                AssertEquals(0, result.totalHits.value);
                            }

                            result = searcher.Search(new TermQuery(new Term("string_id", "" + ids.LongValue())), 1);
                            AssertEquals(1, result.totalHits.value);
                            AssertEquals(idNext, result.scoreDocs[0].doc);
                        }

                        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ids.NextDoc());
                    }
                }
            }
        }
    }
}
