using System.Collections;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestIndexableField : LuceneTestCase
{
    private class MyField : IIndexableField
    {
        private readonly int counter;
        private readonly IIndexableFieldType fieldType;
        private sealed class AnonymousIndexableFieldType : IIndexableFieldType
        {
            public bool IsStored => (this.pclass.counter & 1) == 0 || (this.pclass.counter % 10) == 3;

            public bool IsTokenized => true;

            public bool StoreTermVectors => IndexOptions != IndexOptions.None && this.pclass.counter % 2 == 1 && this.pclass.counter % 10 != 9;

            public bool StoreTermVectorOffsets => StoreTermVectors && this.pclass.counter % 10 != 9;

            public bool StoreTermVectorPositions => StoreTermVectors && this.pclass.counter % 10 != 9;

            public bool StoreTermVectorPayloads => StoreTermVectors && this.pclass.counter % 10 != 9;

            public bool OmitNorms => false;

            public IndexOptions IndexOptions => this.pclass.counter % 10 == 3 ? IndexOptions.None : IndexOptions.DocsAndFreqsAndPositions;

            public DocValuesType DocValuesType => Index.DocValuesType.None;

            public DocValuesSkipIndexType DocValuesSkipIndexType => Index.DocValuesSkipIndexType.None;

            public int PointDimensionCount => 0;

            public int PointIndexDimensionCount => 0;

            public int PointNumBytes => 0;

            public int VectorDimension => 0;

            public VectorEncoding VectorEncoding => Index.VectorEncoding.Float32;

            public VectorSimilarityFunction VectorSimilarityFunction => Index.VectorSimilarityFunction.Euclidean;

            public Dictionary<string, string> Attributes => null;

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

        public virtual string Name => "f" + counter;

        public virtual BytesRef BinaryValue
        {
            get
            {
                if ((counter % 10) == 3)
                {
                    byte[] bytes = new byte[10];
                    for (int idx = 0; idx < bytes.Length; idx++)
                    {
                        bytes[idx] = (byte)(counter + idx);
                    }

                    return NewBytesRef(bytes, 0, bytes.Length);
                }
                else
                {
                    return null;
                }
            }
        }

        public virtual string StringValue
        {
            get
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
        }

        public virtual TextReader ReaderValue
        {
            get
            {
                if (counter % 10 == 7)
                {
                    return new StringReader("text " + counter);
                }
                else
                {
                    return null;
                }
            }
        }

        public virtual Number NumericValue => null;

        public virtual IIndexableFieldType FieldType => fieldType;

        public virtual TokenStream GetTokenStream(Analyzer analyzer, TokenStream previous)
        {
            return ReaderValue != null ? analyzer.GetTokenStream(Name, ReaderValue) : analyzer.GetTokenStream(Name, new StringReader(StringValue));
        }

        public virtual StoredValue StoredValue
        {
            get
            {
                if (StringValue != null)
                {
                    return new StoredValue(StringValue);
                }
                else if (BinaryValue != null)
                {
                    return new StoredValue(BinaryValue);
                }
                else
                {
                    return null;
                }
            }
        }

        public virtual InvertableType? InvertableType => Documents.InvertableType.TokenStream;
    }

    // Silly test showing how to index documents w/o using Lucene's core
    // Document nor Field class
    public virtual void TestArbitraryFields()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int NUM_DOCS = AtLeast(27);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: " + NUM_DOCS + " docs");
        }

        int[] fieldsPerDoc = new int[NUM_DOCS];
        int baseCount = 0;
        for (int docCount = 0; docCount < NUM_DOCS; docCount++)
        {
            int fieldCount = TestUtil.NextInt(Random(), 1, 17);
            fieldsPerDoc[docCount] = fieldCount - 1;
            int finalDocCount = docCount;
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: " + fieldCount + " fields in doc " + docCount);
            }

            int finalBaseCount = baseCount;
            baseCount += fieldCount - 1;
            IEnumerable<IIndexableField> d = new AnonymousIEnumerable(fieldCount, finalDocCount, finalBaseCount);
            w.AddDocument(d);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        StoredFields storedFields = s.GetStoredFields();
        TermVectors termVectors = r.GetTermVectors();
        int counter = 0;
        for (int id = 0; id < NUM_DOCS; id++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: verify doc id=" + id + " (" + fieldsPerDoc[id] + " fields) counter=" + counter);
            }

            TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1);
            AssertEquals(1, hits.TotalHits.Value);
            int docID = hits.ScoreDocs[0].Doc;
            Document doc = storedFields.GetDocument(docID);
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
                    IIndexableField f = doc.GetField(name);
                    AssertNotNull("doc " + id + " doesn't have field f" + counter, f);
                    if (binary)
                    {
                        AssertNotNull("doc " + id + " doesn't have field f" + counter, f);
                        BytesRef b = f.BinaryValue;
                        AssertNotNull(b);
                        AssertEquals(10, b.Length);
                        for (int idx = 0; idx < 10; idx++)
                        {
                            AssertEquals((byte)(idx + counter), b.Bytes[b.Offset + idx]);
                        }
                    }
                    else
                    {
                        if (Asserts.Enabled && !(stringValue != null))
                            throw new InvalidOperationException("stringValue!=null");
                        AssertEquals(stringValue, f.StringValue);
                    }
                }

                if (indexed)
                {
                    bool tv = counter % 2 == 1 && fieldID != 9;
                    if (tv)
                    {
                        Terms tfv = termVectors[docID].GetTerms(name);
                        AssertNotNull(tfv);
                        TermsEnum termsEnum = tfv.GetIterator();
                        AssertEquals(NewBytesRef("" + counter), termsEnum.Next());
                        AssertEquals(1, termsEnum.TotalTermFreq);
                        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
                        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
                        AssertEquals(1, dpEnum.Freq);
                        AssertEquals(1, dpEnum.NextPosition());
                        AssertEquals(NewBytesRef("text"), termsEnum.Next());
                        AssertEquals(1, termsEnum.TotalTermFreq);
                        dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.All);
                        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
                        AssertEquals(1, dpEnum.Freq);
                        AssertEquals(0, dpEnum.NextPosition());
                        AssertNull(termsEnum.Next()); // TODO: offsets
                    }
                    else
                    {
                        Fields vectors = termVectors[docID];
                        AssertTrue(vectors == null || vectors.GetTerms(name) == null);
                    }

                    BooleanQuery.Builder bq = new BooleanQuery.Builder();
                    bq.Add(new TermQuery(new Term("id", "" + id)), Occur.Must);
                    bq.Add(new TermQuery(new Term(name, "text")), Occur.Must);
                    TopDocs hits2 = s.Search(bq.Build(), 1);
                    AssertEquals(1, hits2.TotalHits.Value);
                    AssertEquals(docID, hits2.ScoreDocs[0].Doc);
                    bq = new BooleanQuery.Builder();
                    bq.Add(new TermQuery(new Term("id", "" + id)), Occur.Must);
                    bq.Add(new TermQuery(new Term(name, "" + counter)), Occur.Must);
                    TopDocs hits3 = s.Search(bq.Build(), 1);
                    AssertEquals(1, hits3.TotalHits.Value);
                    AssertEquals(docID, hits3.ScoreDocs[0].Doc);
                }

                counter++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIEnumerator : IEnumerator<IIndexableField>
    {
        internal int fieldUpto;
        private int fieldCount;
        private int finalDocCount;
        private int finalBaseCount;
        private IIndexableField current;

        public AnonymousIEnumerator(int fieldCount, int finalDocCount, int finalBaseCount)
        {
            this.fieldCount = fieldCount;
            this.finalDocCount = finalDocCount;
            this.finalBaseCount = finalBaseCount;
        }

        public IIndexableField Current => current;
        object IEnumerator.Current => current;

        public bool MoveNext()
        {
            if (fieldUpto >= fieldCount)
                return false;
            if (fieldUpto == 0)
            {
                fieldUpto = 1;
                current = NewStringField("id", "" + finalDocCount, Field.Store.Yes);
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

    private sealed class AnonymousIEnumerable : IEnumerable<IIndexableField>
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

        public IEnumerator<IIndexableField> GetEnumerator()
        {
            return new AnonymousIEnumerator(fieldCount, finalDocCount, finalBaseCount);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private class CustomField : IIndexableField
    {
        public virtual BytesRef BinaryValue => null;

        public virtual string StringValue => "foobar";

        public virtual TextReader ReaderValue => null;

        public virtual Number NumericValue => null;

        public virtual string Name => "field";

        public virtual TokenStream GetTokenStream(Analyzer a, TokenStream reuse)
        {
            return null;
        }

        public virtual IIndexableFieldType FieldType
        {
            get
            {
                FieldType ft = new FieldType(StoredField.Type);
                ft.SetStoreTermVectors(true);
                ft.Freeze();
                return ft;
            }
        }

        public virtual StoredValue StoredValue => null;

        public virtual InvertableType? InvertableType => Documents.InvertableType.TokenStream;
    }

    // LUCENE-5611
    public virtual void TestNotIndexedTermVectors()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddDocument(Collections.SingletonList(new CustomField())));
        w.Dispose();
        dir.Dispose();
    }
}
