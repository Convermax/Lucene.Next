using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestSortingCodecReader : LuceneTestCase
{
    public virtual void TestSortOnAddIndicesOrd()
    {
        Org.Apache.Lucene.Store.Directory tmpDir = NewDirectory();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(tmpDir, iwc);
        Org.Apache.Lucene.Document.Document doc;
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("b")));
        w.AddDocument(doc);
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("a")));
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("b")));
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("b")));
        w.AddDocument(doc);
        w.Commit();
        Sort indexSort = new Sort(new SortedSetSortField("foo", false, SortedSetSelector.Type.MIN));
        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(tmpDir))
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
        Org.Apache.Lucene.Store.Directory tmpDir = NewDirectory();
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(tmpDir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 18));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", -1));
        w.AddDocument(doc);
        w.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 7));
        w.AddDocument(doc);
        w.Commit();
        w.Dispose();
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetIndexSort(indexSort);
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(tmpDir))
        {
            IList<CodecReader> readers = new List();
            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                CodecReader wrap = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(ctx.Reader()), indexSort);
                AssertTrue(wrap.ToString(), wrap.ToString().StartsWith("SortingCodecReader("));
                readers.Add(wrap);
            }

            w.AddIndexes(readers.ToArray(new CodecReader[0]));
        }

        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals(-1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(7, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(18, values.LongValue());
        AssertNotNull(leaf.GetMetaData().Sort());
        IOUtils.Dispose(r, w, dir, tmpDir);
    }

    public virtual void TestSortOnAddIndicesRandom()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = AtLeast(200);
            int actualNumDocs;
            IList<int> docIds = new List(numDocs);
            for (int i = 0; i < numDocs; i++)
            {
                docIds.Add(i);
            }

            Collections.Shuffle(docIds, Random());
            using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    int docId = docIds[i];
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("string_id", Convert.ToString(docId), Field.Store.YES));
                    doc.Add(new LongPoint("point_id", docId));
                    string s = RandomStrings.RandomRealisticUnicodeOfLength(Random(), 25);
                    doc.Add(new TextField("text_field", s, Field.Store.YES));
                    doc.Add(new BinaryDocValuesField("text_field", new BytesRef(s)));
                    doc.Add(new TextField("another_text_field", s, Field.Store.YES));
                    doc.Add(new BinaryDocValuesField("another_text_field", new BytesRef(s)));
                    doc.Add(new SortedNumericDocValuesField("sorted_numeric_dv", docId));
                    doc.Add(new SortedDocValuesField("binary_sorted_dv", new BytesRef(Convert.ToString(docId))));
                    doc.Add(new BinaryDocValuesField("binary_dv", new BytesRef(Convert.ToString(docId))));
                    doc.Add(new SortedSetDocValuesField("sorted_set_dv", new BytesRef(Convert.ToString(docId))));
                    doc.Add(new KnnFloatVectorField("vector", new float[] { (float)(docId) }));
                    doc.Add(new NumericDocValuesField("foo", Random().NextInt(20)));
                    FieldType ft = new FieldType(StringField.TYPE_NOT_STORED);
                    ft.SetStoreTermVectors(true);
                    doc.Add(new Org.Apache.Lucene.Document.Field("term_vectors", "test" + docId, ft));
                    if (Rarely() == false)
                    {
                        doc.Add(new NumericDocValuesField("id", docId));
                        doc.Add(new SortedSetDocValuesField("sorted_set_sort_field", new BytesRef(String.Format(Locale.ROOT, "%06d", docId))));
                        doc.Add(new SortedDocValuesField("sorted_binary_sort_field", new BytesRef(String.Format(Locale.ROOT, "%06d", docId))));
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
            using (Org.Apache.Lucene.Store.Directory sortDir = NewDirectory())
            {
                using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(sortDir, NewIndexWriterConfig().SetIndexSort(indexSort)))
                {
                    using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                    {
                        IList<CodecReader> readers = new List();
                        foreach (LeafReaderContext ctx in reader.Leaves())
                        {
                            CodecReader wrap = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(ctx.Reader()), indexSort);
                            readers.Add(wrap);
                            TermVectorsReader termVectorsReader = wrap.GetTermVectorsReader();
                            TermVectorsReader clone = termVectorsReader.Clone();
                            AssertNotSame(termVectorsReader, clone);
                            clone.Dispose();
                        }

                        writer.AddIndexes(readers.ToArray(new CodecReader[0]));
                    }

                    AssumeTrue("must have at least one doc", actualNumDocs > 0);
                    using (Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer))
                    {
                        LeafReader leaf = GetOnlyLeafReader(r);
                        AssertEquals(actualNumDocs, leaf.MaxDoc());
                        BinaryDocValues binary_dv = leaf.GetBinaryDocValues("binary_dv");
                        SortedNumericDocValues sorted_numeric_dv = leaf.GetSortedNumericDocValues("sorted_numeric_dv");
                        SortedSetDocValues sorted_set_dv = leaf.GetSortedSetDocValues("sorted_set_dv");
                        SortedDocValues binary_sorted_dv = leaf.GetSortedDocValues("binary_sorted_dv");
                        FloatVectorValues vectorValues = leaf.GetFloatVectorValues("vector");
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
                            AssertEquals(idNext, valuesIterator.Advance(idNext));
                            AssertEquals(new BytesRef(ids.LongValue() + ""), binary_dv.BinaryValue());
                            AssertEquals(new BytesRef(ids.LongValue() + ""), binary_sorted_dv.LookupOrd(binary_sorted_dv.OrdValue()));
                            AssertEquals(new BytesRef(ids.LongValue() + ""), sorted_set_dv.LookupOrd(sorted_set_dv.NextOrd()));
                            AssertEquals(1, sorted_set_dv.DocValueCount());
                            AssertEquals(1, sorted_numeric_dv.DocValueCount());
                            AssertEquals(ids.LongValue(), sorted_numeric_dv.NextValue());
                            float[] vectorValue = vectorValues.VectorValue(valuesIterator.Index());
                            AssertEquals(1, vectorValue.Length);
                            AssertEquals((float)(ids.LongValue()), vectorValue[0], 0.001F);
                            Fields termVectors = leaf.TermVectors()[idNext];
                            AssertTrue(termVectors.Terms("term_vectors").GetEnumerator().SeekExact(new BytesRef("test" + ids.LongValue())));
                            AssertEquals(Convert.ToString(ids.LongValue()), leaf.StoredFields().Document(idNext)["string_id"]);
                            IndexSearcher searcher = new IndexSearcher(r);
                            TopDocs result = searcher.Search(LongPoint.NewExactQuery("point_id", ids.LongValue()), 1);
                            AssertEquals(1, result.totalHits.Value());
                            AssertEquals(idNext, result.scoreDocs[0].doc);
                            result = searcher.Search(new TermQuery(new Term("string_id", "" + ids.LongValue())), 1);
                            AssertEquals(1, result.totalHits.Value());
                            AssertEquals(idNext, result.scoreDocs[0].doc);
                        }

                        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ids.NextDoc());
                    }
                }
            }
        }
    }
}