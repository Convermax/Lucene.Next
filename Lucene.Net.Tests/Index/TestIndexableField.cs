using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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
public class TestIndexableField : LuceneTestCase
{
    private class MyField : IndexableField
    {
        private readonly int counter;
        private readonly IndexableFieldType fieldType = new AnonymousIndexableFieldType(this);
        private sealed class AnonymousIndexableFieldType : IndexableFieldType
        {
            public bool Stored()
            {
                return (this.pclass.counter & 1) == 0 || (this.pclass.counter % 10) == 3;
            }

            public bool Tokenized()
            {
                return true;
            }

            public bool StoreTermVectors()
            {
                return IndexOptions() != IndexOptions.NONE && this.pclass.counter % 2 == 1 && this.pclass.counter % 10 != 9;
            }

            public bool StoreTermVectorOffsets()
            {
                return StoreTermVectors() && this.pclass.counter % 10 != 9;
            }

            public bool StoreTermVectorPositions()
            {
                return StoreTermVectors() && this.pclass.counter % 10 != 9;
            }

            public bool StoreTermVectorPayloads()
            {
                return StoreTermVectors() && this.pclass.counter % 10 != 9;
            }

            public bool OmitNorms()
            {
                return false;
            }

            public IndexOptions IndexOptions()
            {
                return this.pclass.counter % 10 == 3 ? IndexOptions.NONE : IndexOptions.DOCS_AND_FREQS_AND_POSITIONS;
            }

            public DocValuesType DocValuesType()
            {
                return DocValuesType.NONE;
            }

            public DocValuesSkipIndexType DocValuesSkipIndexType()
            {
                return DocValuesSkipIndexType.NONE;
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
                return VectorEncoding.FLOAT32;
            }

            public VectorSimilarityFunction VectorSimilarityFunction()
            {
                return VectorSimilarityFunction.EUCLIDEAN;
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

        public virtual InvertableType InvertableType()
        {
            return InvertableType.TOKEN_STREAM;
        }
    }

    // Silly test showing how to index documents w/o using Lucene's core
    // Document nor Field class
    public virtual void TestArbitraryFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int NUM_DOCS = AtLeast(27);
        if (VERBOSE)
        {
            System.@out.Println("TEST: " + NUM_DOCS + " docs");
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
                System.@out.Println("TEST: " + fieldCount + " fields in doc " + docCount);
            }

            int finalBaseCount = baseCount;
            baseCount += fieldCount - 1;
            IEnumerable<IndexableField> d = new AnonymousIEnumerable();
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
                System.@out.Println("TEST: verify doc id=" + id + " (" + fieldsPerDoc[id] + " fields) counter=" + counter);
            }

            TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1);
            AssertEquals(1, hits.totalHits.Value());
            int docID = hits.scoreDocs[0].doc;
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(docID);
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
                        if (!(stringValue != null))
                            Debug.Fail("stringValue!=null");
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
                        Org.Apache.Lucene.Index.TermsEnum termsEnum = tfv.GetEnumerator();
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
                    AssertEquals(1, hits2.totalHits.Value());
                    AssertEquals(docID, hits2.scoreDocs[0].doc);
                    bq = new BooleanQuery.Builder();
                    bq.Add(new TermQuery(new Term("id", "" + id)), BooleanClause.Occur.MUST);
                    bq.Add(new TermQuery(new Term(name, "" + counter)), BooleanClause.Occur.MUST);
                    TopDocs hits3 = s.Search(bq.Build(), 1);
                    AssertEquals(1, hits3.totalHits.Value());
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
        public bool HasNext()
        {
            return fieldUpto < fieldCount;
        }

        public IndexableField Next()
        {
            if (!(fieldUpto < fieldCount))
                Debug.Fail("fieldUpto<fieldCount");
            if (fieldUpto == 0)
            {
                fieldUpto = 1;
                return NewStringField("id", "" + finalDocCount, Field.Store.YES);
            }
            else
            {
                return new MyField(finalBaseCount + (fieldUpto++ - 1));
            }
        }

        public void Remove()
        {
            throw new NotSupportedException();
        }

        Org.Apache.Lucene.Index.IndexableField System.Collections.Generic.IEnumerator<Org.Apache.Lucene.Index.IndexableField>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    private sealed class AnonymousIEnumerable : IEnumerable<IndexableField>
    {
        public IEnumerator<IndexableField> GetEnumerator()
        {
            return new AnonymousIEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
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

        public virtual InvertableType InvertableType()
        {
            return InvertableType.TOKEN_STREAM;
        }
    }

    // LUCENE-5611
    public virtual void TestNotIndexedTermVectors()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(Collections.SingletonList(new CustomField()))));
        w.Dispose();
        dir.Dispose();
    }
}