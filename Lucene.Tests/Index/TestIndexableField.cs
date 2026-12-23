using Lucene.Analysis;
using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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
using Number = System.DummyNumber;

namespace Lucene.Index;
public class TestIndexableField : LuceneTestCase
{
    private class MyField : IndexableField
    {
        private readonly int counter;
        private readonly IndexableFieldType fieldType;
        private sealed class AnonymousIndexableFieldType : IndexableFieldType
        {
            public bool IsStored => (this.pclass.counter & 1) == 0 || (this.pclass.counter % 10) == 3;

            public bool IsTokenized => true;

            public bool StoreTermVectors => IndexOptions != Index.IndexOptions.NONE && this.pclass.counter % 2 == 1 && this.pclass.counter % 10 != 9;

            public bool StoreTermVectorOffsets()
            {
                return StoreTermVectors && this.pclass.counter % 10 != 9;
            }

            public bool StoreTermVectorPositions => StoreTermVectors && this.pclass.counter % 10 != 9;

            public bool StoreTermVectorPayloads()
            {
                return StoreTermVectors && this.pclass.counter % 10 != 9;
            }

            public bool OmitNorms => false;

            public IndexOptions IndexOptions => this.pclass.counter % 10 == 3 ? Index.IndexOptions.NONE : Index.IndexOptions.DOCS_AND_FREQS_AND_POSITIONS;

            public DocValuesType DocValuesType()
            {
                return Index.DocValuesType.NONE;
            }

            public DocValuesSkipIndexType DocValuesSkipIndexType()
            {
                return Index.DocValuesSkipIndexType.NONE;
            }

            public int PointDimensionCount()
            {
                return 0;
            }

            public int PointIndexDimensionCount()
            {
                return 0;
            }

            public int PointNumBytes()
            {
                return 0;
            }

            public int VectorDimension()
            {
                return 0;
            }

            public VectorEncoding VectorEncoding()
            {
                return Index.VectorEncoding.FLOAT32;
            }

            public VectorSimilarityFunction VectorSimilarityFunction()
            {
                return Index.VectorSimilarityFunction.EUCLIDEAN;
            }

            public Dictionary<string, string> GetAttributes()
            {
                return null;
            }

            private readonly MyField pclass;
            public AnonymousIndexableFieldType(MyField pclass)
            {
                this.pclass = pclass;
            }
        }

        public MyField(int counter)
        {
            this.counter = counter;
            fieldType = new AnonymousIndexableFieldType(this);
        }

        public virtual string Name()
        {
            return "f" + counter;
        }

        public virtual BytesRef BinaryValue()
        {
            if ((counter % 10) == 3)
            {
                byte[] bytes = new byte[10];
                for (int idx = 0; idx < bytes.Length; idx++)
                {
                    bytes[idx] = (byte)((counter + idx));
                }

                return NewBytesRef(bytes, 0, bytes.Length);
            }
            else
            {
                return null;
            }
        }

        public virtual string StringValue()
        {
            int fieldID = counter % 10;
            if (fieldID != 3 && fieldID != 7)
            {
                return "text " + counter;
            }
            else
            {
                return null;
            }
        }

        public virtual System.IO.TextReader ReaderValue()
        {
            if (counter % 10 == 7)
            {
                return new System.IO.StringReader("text " + counter);
            }
            else
            {
                return null;
            }
        }

        public virtual Number NumericValue()
        {
            return null;
        }

        public virtual IndexableFieldType FieldType()
        {
            return fieldType;
        }

        public virtual TokenStream TokenStream(Analyzer analyzer, TokenStream previous)
        {
            return ReaderValue() != null ? analyzer.TokenStream(Name(), ReaderValue()) : analyzer.TokenStream(Name(), new System.IO.StringReader(StringValue()));
        }

        public virtual StoredValue StoredValue()
        {
            if (StringValue() != null)
            {
                return new StoredValue(StringValue());
            }
            else if (BinaryValue() != null)
            {
                return new StoredValue(BinaryValue());
            }
            else
            {
                return null;
            }
        }

        public virtual InvertableType? InvertableType()
        {
            return Document.InvertableType.TOKEN_STREAM;
        }
    }

    // Silly test showing how to index documents w/o using Lucene's core
    // Document nor Field class
    public virtual void TestArbitraryFields()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int NUM_DOCS = AtLeast(27);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: " + NUM_DOCS + " docs");
        }

        int[] fieldsPerDoc = new int[NUM_DOCS];
        int baseCount = 0;
        for (int docCount = 0; docCount < NUM_DOCS; docCount++)
        {
            int fieldCount = TestUtil.NextInt(Random(), 1, 17);
            fieldsPerDoc[docCount] = fieldCount - 1;
            int finalDocCount = docCount;
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: " + fieldCount + " fields in doc " + docCount);
            }

            int finalBaseCount = baseCount;
            baseCount += fieldCount - 1;
            IEnumerable<IndexableField> d = new AnonymousIEnumerable(fieldCount, finalDocCount, finalBaseCount);
            w.AddDocument(d);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        StoredFields storedFields = s.StoredFields();
        TermVectors termVectors = r.TermVectors();
        int counter = 0;
        for (int id = 0; id < NUM_DOCS; id++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: verify doc id=" + id + " (" + fieldsPerDoc[id] + " fields) counter=" + counter);
            }

            TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1);
            AssertEquals(1, hits.totalHits.value);
            int docID = hits.scoreDocs[0].doc;
            Lucene.Document.Document doc = storedFields.Document(docID);
            int endCounter = counter + fieldsPerDoc[id];
            while (counter < endCounter)
            {
                string name = "f" + counter;
                int fieldID = counter % 10;
                bool stored = (counter & 1) == 0 || fieldID == 3;
                bool binary = fieldID == 3;
                bool indexed = fieldID != 3;
                string stringValue;
                if (fieldID != 3 && fieldID != 9)
                {
                    stringValue = "text " + counter;
                }
                else
                {
                    stringValue = null;
                }

                // stored:
                if (stored)
                {
                    IndexableField f = doc.GetField(name);
                    AssertNotNull("doc " + id + " doesn't have field f" + counter, f);
                    if (binary)
                    {
                        AssertNotNull("doc " + id + " doesn't have field f" + counter, f);
                        BytesRef b = f.BinaryValue();
                        AssertNotNull(b);
                        AssertEquals(10, b.length);
                        for (int idx = 0; idx < 10; idx++)
                        {
                            AssertEquals((byte)((idx + counter)), b.bytes[b.offset + idx]);
                        }
                    }
                    else
                    {
                        if (Asserts.Enabled && !(stringValue != null))
                            throw new InvalidOperationException("stringValue!=null");
                        AssertEquals(stringValue, f.StringValue());
                    }
                }

                if (indexed)
                {
                    bool tv = counter % 2 == 1 && fieldID != 9;
                    if (tv)
                    {
                        Terms tfv = termVectors[docID].Terms(name);
                        AssertNotNull(tfv);
                        Lucene.Index.TermsEnum termsEnum = tfv.GetEnumerator();
                        AssertEquals(NewBytesRef("" + counter), termsEnum.Next());
                        AssertEquals(1, termsEnum.TotalTermFreq());
                        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
                        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                        AssertEquals(1, dpEnum.Freq());
                        AssertEquals(1, dpEnum.NextPosition());
                        AssertEquals(NewBytesRef("text"), termsEnum.Next());
                        AssertEquals(1, termsEnum.TotalTermFreq());
                        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
                        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                        AssertEquals(1, dpEnum.Freq());
                        AssertEquals(0, dpEnum.NextPosition());
                        AssertNull(termsEnum.Next()); // TODO: offsets
                    }
                    else
                    {
                        Fields vectors = termVectors[docID];
                        AssertTrue(vectors == null || vectors.Terms(name) == null);
                    }

                    BooleanQuery.Builder bq = new BooleanQuery.Builder();
                    bq.Add(new TermQuery(new Term("id", "" + id)), BooleanClause.Occur.MUST);
                    bq.Add(new TermQuery(new Term(name, "text")), BooleanClause.Occur.MUST);
                    TopDocs hits2 = s.Search(bq.Build(), 1);
                    AssertEquals(1, hits2.totalHits.value);
                    AssertEquals(docID, hits2.scoreDocs[0].doc);
                    bq = new BooleanQuery.Builder();
                    bq.Add(new TermQuery(new Term("id", "" + id)), BooleanClause.Occur.MUST);
                    bq.Add(new TermQuery(new Term(name, "" + counter)), BooleanClause.Occur.MUST);
                    TopDocs hits3 = s.Search(bq.Build(), 1);
                    AssertEquals(1, hits3.totalHits.value);
                    AssertEquals(docID, hits3.scoreDocs[0].doc);
                }

                counter++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIEnumerator : IEnumerator<IndexableField>
    {
        internal int fieldUpto;
        private int fieldCount;
        private int finalDocCount;
        private int finalBaseCount;
        private IndexableField current;

        public AnonymousIEnumerator(int fieldCount, int finalDocCount, int finalBaseCount)
        {
            this.fieldCount = fieldCount;
            this.finalDocCount = finalDocCount;
            this.finalBaseCount = finalBaseCount;
        }

        public IndexableField Current => current;
        object System.Collections.IEnumerator.Current => current;

        public bool MoveNext()
        {
            if (fieldUpto >= fieldCount)
                return false;
            if (fieldUpto == 0)
            {
                fieldUpto = 1;
                current = NewStringField("id", "" + finalDocCount, Field.Store.YES);
            }
            else
            {
                current = new MyField(finalBaseCount + (fieldUpto++ - 1));
            }
            return true;
        }

        public void Reset() => fieldUpto = 0;
        public void Dispose() { }
    }

    private sealed class AnonymousIEnumerable : IEnumerable<IndexableField>
    {
        private readonly int fieldCount;
        private readonly int finalDocCount;
        private readonly int finalBaseCount;

        public AnonymousIEnumerable(int fieldCount, int finalDocCount, int finalBaseCount)
        {
            this.fieldCount = fieldCount;
            this.finalDocCount = finalDocCount;
            this.finalBaseCount = finalBaseCount;
        }

        public IEnumerator<IndexableField> GetEnumerator()
        {
            return new AnonymousIEnumerator(fieldCount, finalDocCount, finalBaseCount);
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private class CustomField : IndexableField
    {
        public virtual BytesRef BinaryValue()
        {
            return null;
        }

        public virtual string StringValue()
        {
            return "foobar";
        }

        public virtual System.IO.TextReader ReaderValue()
        {
            return null;
        }

        public virtual Number NumericValue()
        {
            return null;
        }

        public virtual string Name()
        {
            return "field";
        }

        public virtual TokenStream TokenStream(Analyzer a, TokenStream reuse)
        {
            return null;
        }

        public virtual IndexableFieldType FieldType()
        {
            FieldType ft = new FieldType(StoredField.TYPE);
            ft.SetStoreTermVectors(true);
            ft.Freeze();
            return ft;
        }

        public virtual StoredValue StoredValue()
        {
            return null;
        }

        public virtual InvertableType? InvertableType()
        {
            return Document.InvertableType.TOKEN_STREAM;
        }
    }

    // LUCENE-5611
    public virtual void TestNotIndexedTermVectors()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(Collections.SingletonList(new CustomField()))));
        w.Dispose();
        dir.Dispose();
    }
}