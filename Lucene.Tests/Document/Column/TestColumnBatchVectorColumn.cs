using static Lucene.Document.Column.ColumnBatchTestUtil;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene99;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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

namespace Lucene.Document.Column;
public class TestColumnBatchVectorColumn : LuceneTestCase
{
    public virtual void TestDenseFloatVectorColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(3, VectorSimilarityFunction.EUCLIDEAN);
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F,
                3F
            },
            new[]
            {
                4F,
                5F,
                6F
            },
            new[]
            {
                7F,
                8F,
                9F
            }
        };
        w.AddBatch(SimpleBatch(3, new ArrayDenseFloatVectorColumn("v", vectorType, vectors)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        FloatVectorValues values = leaf.GetFloatVectorValues("v");
        AssertNotNull(values);
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        for (int i = 0; i < vectors.Length; i++)
        {
            AssertEquals(i, it.NextDoc());
            AssertArrayEquals(vectors[i], values.VectorValue(it.Index()), 0F);
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseByteVectorColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = ByteVectorType(4, VectorSimilarityFunction.EUCLIDEAN);
        byte[][] vectors = new byte[][]
        {
            new byte[]
            {
                1,
                2,
                3,
                4
            },
            new byte[]
            {
                5,
                6,
                7,
                8
            },
            new byte[]
            {
                9,
                10,
                11,
                12
            }
        };
        w.AddBatch(SimpleBatch(3, new ArrayDenseByteVectorColumn("v", vectorType, vectors)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        ByteVectorValues values = leaf.GetByteVectorValues("v");
        AssertNotNull(values);
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        for (int i = 0; i < vectors.Length; i++)
        {
            AssertEquals(i, it.NextDoc());
            AssertArrayEquals(vectors[i], values.VectorValue(it.Index()));
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseFloatVectorColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] docIds = new[]
        {
            0,
            2,
            5,
            9
        };
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                1F
            },
            new[]
            {
                2F,
                2F
            },
            new[]
            {
                3F,
                3F
            },
            new[]
            {
                4F,
                4F
            }
        };
        // pair with a sparse long column so the batch has a defined doc count > vector count
        int[] anchorIds = new[]
        {
            0,
            9
        };
        long[] anchorVals = new[]
        {
            0L,
            9L
        };
        w.AddBatch(SimpleBatch(10, new ArrayFloatVectorColumn("v", vectorType, docIds, vectors), new ArrayLongColumn("anchor", NumericDocValuesField.TYPE, anchorIds, anchorVals)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        FloatVectorValues values = leaf.GetFloatVectorValues("v");
        AssertNotNull(values);
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        for (int i = 0; i < docIds.Length; i++)
        {
            AssertEquals(docIds[i], it.NextDoc());
            AssertArrayEquals(vectors[i], values.VectorValue(it.Index()), 0F);
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseByteVectorColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = ByteVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] docIds = new[]
        {
            1,
            4
        };
        byte[][] vectors = new byte[][]
        {
            new byte[]
            {
                1,
                2
            },
            new byte[]
            {
                3,
                4
            }
        };
        int[] anchorIds = new[]
        {
            0,
            5
        };
        long[] anchorVals = new[]
        {
            0L,
            5L
        };
        w.AddBatch(SimpleBatch(6, new ArrayByteVectorColumn("v", vectorType, docIds, vectors), new ArrayLongColumn("anchor", NumericDocValuesField.TYPE, anchorIds, anchorVals)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        ByteVectorValues values = leaf.GetByteVectorValues("v");
        AssertNotNull(values);
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        for (int i = 0; i < docIds.Length; i++)
        {
            AssertEquals(docIds[i], it.NextDoc());
            AssertArrayEquals(vectors[i], values.VectorValue(it.Index()));
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloatVectorEncodingMismatchFails()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // FieldType says FLOAT32 but column carries byte[] vectors.
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        byte[][] vectors = new byte[][]
        {
            new byte[]
            {
                1,
                2
            },
            new byte[]
            {
                3,
                4
            }
        };
        // ClassCastException when the writer reads vectors with next(); ArrayStoreException when it
        // fills its own float[] arrays from the column's byte[] data
        Exception e = ExpectThrows<Exception>(typeof(Exception), () => w.AddBatch(SimpleBatch(2, new ArrayDenseByteVectorColumn("v", vectorType, vectors))));
        AssertTrue(e.ToString(), e is InvalidCastException || e is ArrayTypeMismatchException);
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestWrongDimensionFails()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(3, VectorSimilarityFunction.EUCLIDEAN);
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F,
                3F
            },
            new[]
            {
                4F,
                5F
            }
        };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(2, new ArrayDenseFloatVectorColumn("v", vectorType, vectors)))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("expected dimension 3"));

        // dense values cursor declaring the wrong dimension is rejected once per batch
        float[][] shortVectors = new float[][] { new float[] { 1F, 2F }, new float[] { 3F, 4F } };
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(2, new AnonymousArrayDenseFloatVectorColumn(vectorType, shortVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("expected dimension 3 but values cursor has dimension 2"));
        w.Rollback();
        dir.Dispose();
    }

    private sealed class AnonymousArrayDenseFloatVectorColumn(FieldType vectorType, float[][] shortVectors) : ArrayDenseFloatVectorColumn("v", vectorType, shortVectors)
    {
        public override VectorValuesCursor<float[]> Values()
        {
            return ColumnBatchTestUtil.VectorValuesCursor(shortVectors, 2, Random().NextBoolean());
        }
    }

    public virtual void TestFloatVectorValueValidation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType euclidean = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        FieldType cosine = FloatVectorType(2, VectorSimilarityFunction.COSINE);

        // non-finite, dense
        float bad = Random().NextBoolean() ? float.NaN : float.PositiveInfinity;
        float[][] denseVectors = new float[][] { new float[] { 1F, 2F }, new float[] { 3F, bad } };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(2, new ArrayDenseFloatVectorColumn("euc", euclidean, denseVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("non-finite value at vector[1]"));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("at batch doc 1"));

        // non-finite, sparse
        int[] docIds = new int[] { 0, 2 };
        float[][] sparseVectors = new float[][] { new float[] { 1F, 2F }, new float[] { float.NegativeInfinity, 4F } };
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(3, new ArrayFloatVectorColumn("euc", euclidean, docIds, sparseVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("non-finite value at vector[0]"));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("at batch doc 2"));

        // zero vector with COSINE
        float[][] zeroVectors = new float[][] { new float[] { 1F, 2F }, new float[] { 0F, 0F } };
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(2, new ArrayDenseFloatVectorColumn("cos", cosine, zeroVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("zero vector at batch doc 1"));

        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestFloat16VectorValueValidation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType euclidean = Float16VectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        FieldType cosine = Float16VectorType(2, VectorSimilarityFunction.COSINE);

        // non-finite
        short bad = FloatUtils.FloatToFloat16(Random().NextBoolean() ? float.NaN : float.NegativeInfinity);
        short[][] nonFiniteVectors = new short[][] { new short[] { FloatUtils.FloatToFloat16(1F), bad } };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(1, new ArrayDenseFloat16VectorColumn("euc", euclidean, nonFiniteVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("non-finite float16 value at vector[1]"));

        // zero vector with COSINE
        short[][] zeroVectors = new short[][] { new short[] { FloatUtils.FloatToFloat16(1F), FloatUtils.FloatToFloat16(2F) }, new short[] { FloatUtils.FloatToFloat16(0F), FloatUtils.FloatToFloat16(-0F) } };
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(2, new ArrayDenseFloat16VectorColumn("cos", cosine, zeroVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("zero vector at batch doc 1"));

        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestByteVectorValueValidation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType cosine = ByteVectorType(2, VectorSimilarityFunction.COSINE);

        // zero vector with COSINE
        byte[][] zeroVectors = new byte[][] { new byte[] { 0, 0 }, new byte[] { 1, 2 } };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(2, new ArrayDenseByteVectorColumn("cos", cosine, zeroVectors))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("zero vector at batch doc 0"));

        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestZeroDimensionFieldTypeFails()
    {
        FieldType bad = new FieldType();
        // No vector attributes set -> vectorDimension() == 0
        bad.SetDocValuesType(DocValuesType.NUMERIC);
        bad.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new ArrayDenseFloatVectorColumn("v", bad, new float[][] { new[] { 1F, 2F } })));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("vectorDimension() > 0"));
    }

    public virtual void TestVectorWithDocValuesRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType bad = new FieldType();
        bad.SetVectorAttributes(2, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN);
        bad.SetDocValuesType(DocValuesType.NUMERIC);
        bad.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayDenseFloatVectorColumn("v", bad, new float[][] { new[] { 1F, 2F } })))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("must be vector-only"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestVectorWithStoredRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType bad = new FieldType();
        bad.SetVectorAttributes(2, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN);
        bad.SetStored(true);
        bad.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayDenseFloatVectorColumn("v", bad, new float[][] { new[] { 1F, 2F } })))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("must be vector-only"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestVectorWithIndexOptionsRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType bad = new FieldType();
        bad.SetVectorAttributes(2, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN);
        bad.SetIndexOptions(IndexOptions.DOCS);
        bad.SetTokenized(false);
        bad.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayDenseFloatVectorColumn("v", bad, new float[][] { new[] { 1F, 2F } })))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("must be vector-only"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestVectorWithPointsRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType bad = new FieldType();
        bad.SetVectorAttributes(2, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN);
        bad.SetDimensions(1, sizeof(int));
        bad.Freeze();
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayDenseFloatVectorColumn("v", bad, new float[][] { new[] { 1F, 2F } })))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("must be vector-only"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestDuplicateDocIDFails()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] docIds = new[]
        {
            0,
            0
        };
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F
            },
            new[]
            {
                3F,
                4F
            }
        };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(2, new ArrayFloatVectorColumn("v", vectorType, docIds, vectors)))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("strictly increasing"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestDecreasingDocIDFails()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] docIds = new[]
        {
            3,
            1
        };
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F
            },
            new[]
            {
                3F,
                4F
            }
        };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(4, new ArrayFloatVectorColumn("v", vectorType, docIds, vectors)))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("strictly increasing"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestVectorOutOfRangeDocIDFails()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] docIds = new[]
        {
            0,
            5
        };
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F
            },
            new[]
            {
                3F,
                4F
            }
        };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayFloatVectorColumn("v", vectorType, docIds, vectors)))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("out of range"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestDenseVectorColumnTooFewValuesFails()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        // 2 values declared DENSE but the batch has 3 docs.
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F
            },
            new[]
            {
                3F,
                4F
            }
        };
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayDenseFloatVectorColumn("v", vectorType, vectors)))));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("Dense column"));
        w.Rollback();
        dir.Dispose();
    }

    public virtual void TestVectorColumnSchemaConsistencyAcrossBatches()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType float32Type = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        w.AddBatch(SimpleBatch(1, new ArrayDenseFloatVectorColumn("v", float32Type, new float[][] { new[] { 1F, 2F } })));
        FieldType byteType = ByteVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayDenseByteVectorColumn("v", byteType, new byte[][] { new byte[] { 1, 2 } })))));
        w.Rollback();
        dir.Dispose();
    }

    /// <summary>
    /// Vectors added via addBatch can be deleted via {@code deleteDocuments(Term)} when an indexed
    /// column is added alongside, and live-doc filtering hides the deleted vectors from search.
    /// </summary>
    public virtual void TestVectorWithDeletes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        FieldType idType = new FieldType(StringField.TYPE_NOT_STORED);
        idType.Freeze();
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                1F
            },
            new[]
            {
                2F,
                2F
            },
            new[]
            {
                3F,
                3F
            },
            new[]
            {
                4F,
                4F
            }
        };
        BytesRef[] ids = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c"),
            NewBytesRef("d")
        };
        int[] docIds = new[]
        {
            0,
            1,
            2,
            3
        };
        w.AddBatch(SimpleBatch(4, new ArrayDenseFloatVectorColumn("v", vectorType, vectors), new ArrayBinaryColumn("id", idType, docIds, ids)));
        w.DeleteDocuments(new Term("id", "b"));
        w.DeleteDocuments(new Term("id", "c"));
        // Commit to materialize deletes into the segment before opening the reader.
        w.Commit();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(2, leaf.NumDocs());
        // Iterate the vector values. Either the deletes have been physically merged out (so the
        // iterator only sees 2 docs) or the segment retains the deleted slots (in which case the
        // live-docs bitset filters them). Either way, live count must be 2 and deleted vectors
        // must not appear among the live ones.
        Bits live = leaf.GetLiveDocs();
        int liveCount = 0;
        FloatVectorValues vv = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = vv.GetEnumerator();
        int doc;
        while ((doc = it.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            if (live == null || live[doc])
            {
                liveCount++;
            }
        }

        AssertEquals(2, liveCount);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// forceMerge(1) of two vector batches yields a single segment containing all vectors.
    /// </summary>
    public virtual void TestVectorForceMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        float[][] firstBatch = new[]
        {
            new[]
            {
                1F,
                1F
            },
            new[]
            {
                2F,
                2F
            }
        };
        w.AddBatch(SimpleBatch(2, new ArrayDenseFloatVectorColumn("v", vectorType, firstBatch)));
        w.Commit();
        float[][] secondBatch = new[]
        {
            new[]
            {
                3F,
                3F
            },
            new[]
            {
                4F,
                4F
            },
            new[]
            {
                5F,
                5F
            }
        };
        w.AddBatch(SimpleBatch(3, new ArrayDenseFloatVectorColumn("v", vectorType, secondBatch)));
        w.Commit();
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(5, leaf.MaxDoc());
        FloatVectorValues vv = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = vv.GetEnumerator();
        int count = 0;
        while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            count++;
        }

        AssertEquals(5, count);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// No vectors writer calls {@link VectorValuesCursor#fill} yet, so test it directly.
    /// </summary>
    public virtual void TestValidatingCursorFill()
    {
        VectorSimilarityFunction sim = VectorSimilarityFunction.EUCLIDEAN;
        FieldType vectorType = FloatVectorType(2, sim);

        // the valid prefix is copied, then the non-finite vector at doc 2 is rejected
        float[][] vectors = new float[][] { new float[] { 1F, 2F }, new float[] { 3F, 4F }, new float[] { 5F, float.NaN } };
        VectorColumn<float[]> column = new ArrayDenseFloatVectorColumn("v", vectorType, vectors);
        ValidatingVectorValuesCursor<float[]> cursor = ValidatingVectorValuesCursor<float[]>.OfFloats(column, column.Values(), sim);
        float[] buffer = new float[6];
        cursor.Fill(buffer, 0, 2);
        AssertArrayEquals(new float[] { 1F, 2F, 3F, 4F, 0F, 0F }, buffer, 0F);
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => cursor.Fill(buffer, 4, 1));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("non-finite value at vector[1]"));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("at batch doc 2"));
        // consuming past size() fails
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => cursor.Fill(buffer, 0, 2));

        // a row longer than the dimension is rejected by the default fill, not truncated
        float[][] ragged = new float[][] { new float[] { 1F, 2F }, new float[] { 3F, 4F, 5F } };
        VectorColumn<float[]> raggedColumn = new ArrayDenseFloatVectorColumn("v", vectorType, ragged);
        ValidatingVectorValuesCursor<float[]> raggedCursor = ValidatingVectorValuesCursor<float[]>.OfFloats(raggedColumn, raggedColumn.Values(), sim);
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => raggedCursor.Fill(new float[4], 0, 2));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("expected dimension 2 but got vector of length 3"));
    }

    /// <summary>
    /// Dense batches go through the flat, HNSW and scalar-quantized {@code addDenseValues} overrides.
    /// With the same vectors in the same order they must build the same index as {@code addDocument},
    /// including when the graph is created partway through a batch.
    /// </summary>
    public virtual void TestDenseBatchesMatchAddDocument()
    {
        int threshold = Random().NextInt(5);
        KnnVectorsFormat format = Random().NextBoolean() ? new Lucene99HnswVectorsFormat(16, 100, threshold) : new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UNSIGNED_BYTE, 16, 100, 1, null, threshold);
        VectorSimilarityFunction sim = Random().NextBoolean() ? VectorSimilarityFunction.EUCLIDEAN : VectorSimilarityFunction.COSINE;
        int dim = TestUtil.NextInt(Random(), 2, 16);
        float[][] vectors = new float[TestUtil.NextInt(Random(), 50, 300)][];

        for (int row = 0; row < vectors.Length; row++)
        {
            vectors[row] = new float[dim];
        }

        foreach (float[] vector in vectors)
        {
            for (int i = 0; i < dim; i++)
            {
                vector[i] = Random().NextFloat() + 0.01F;
            }
        }

        FieldType vectorType = FloatVectorType(dim, sim);

        using (Lucene.Store.Directory batchDir = NewDirectory())
        using (Lucene.Store.Directory docDir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(batchDir, SingleSegmentConfig(format)))
            {
                for (int from = 0; from < vectors.Length;)
                {
                    int to = Math.Min(vectors.Length, from + TestUtil.NextInt(Random(), 1, 50));
                    float[][] batch = ArrayUtil.CopyOfSubArray(vectors, from, to);
                    w.AddBatch(SimpleBatch(to - from, new ArrayDenseFloatVectorColumn("v", vectorType, batch)));
                    from = to;
                }
            }

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(docDir, SingleSegmentConfig(format)))
            {
                foreach (float[] vector in vectors)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("v", vector, vectorType));
                    w.AddDocument(doc);
                }
            }

            using (DirectoryReader batchReader = DirectoryReader.Open(batchDir))
            using (DirectoryReader docReader = DirectoryReader.Open(docDir))
            {
                LeafReader batchLeaf = GetOnlyLeafReader(batchReader);
                LeafReader docLeaf = GetOnlyLeafReader(docReader);
                FloatVectorValues batchValues = batchLeaf.GetFloatVectorValues("v");
                FloatVectorValues docValues = docLeaf.GetFloatVectorValues("v");
                AssertEquals(vectors.Length, batchValues.Size());
                for (int ord = 0; ord < vectors.Length; ord++)
                {
                    AssertEquals(docValues.OrdToDoc(ord), batchValues.OrdToDoc(ord));
                    AssertArrayEquals(docValues.VectorValue(ord), batchValues.VectorValue(ord), 0F);
                }

                IndexSearcher batchSearcher = NewSearcher(batchReader);
                IndexSearcher docSearcher = NewSearcher(docReader);
                for (int i = 0; i < 10; i++)
                {
                    float[] query = vectors[Random().NextInt(vectors.Length)];
                    KnnFloatVectorQuery knn = new KnnFloatVectorQuery("v", query, 10);
                    ScoreDoc[] expected = docSearcher.Search(knn, 10).scoreDocs;
                    ScoreDoc[] actual = batchSearcher.Search(knn, 10).scoreDocs;
                    AssertEquals(expected.Length, actual.Length);
                    for (int j = 0; j < expected.Length; j++)
                    {
                        AssertEquals(expected[j].doc, actual[j].doc);
                        // the two directories are randomized independently, so the scorers (heap vs
                        // memory-segment SIMD) may differ in float rounding
                        AssertEquals(expected[j].score, actual[j].score, 1e-5F);
                    }
                }
            }
        }
    }

    private static Lucene.Index.IndexWriterConfig SingleSegmentConfig(KnnVectorsFormat format)
    {
        return new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(format)).SetMergePolicy(NoMergePolicy.INSTANCE).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(64);
    }
}