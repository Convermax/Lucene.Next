using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Document.Column;
public class ColumnBatchTestUtil
{
    private ColumnBatchTestUtil()
    {
    }

    public static FieldType FloatVectorType(int dimension, VectorSimilarityFunction sim)
    {
        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.FLOAT32, sim);
        type.Freeze();
        return type;
    }

    public static FieldType ByteVectorType(int dimension, VectorSimilarityFunction sim)
    {
        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.BYTE, sim);
        type.Freeze();
        return type;
    }

    public static FieldType Float16VectorType(int dimension, VectorSimilarityFunction sim)
    {
        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.FLOAT16, sim);
        type.Freeze();
        return type;
    }

    public static ColumnBatch SimpleBatch(int numDocs, params Column[] columns)
    {
        return new AnonymousColumnBatch(numDocs, columns);
    }

    private sealed class AnonymousColumnBatch : ColumnBatch
    {
        public override int NumDocs()
        {
            return numDocs;
        }

        public override IEnumerable<Column> Columns()
        {
            return ListUtils.Of(columns);
        }

        private readonly int numDocs;
        private readonly Column[] columns;
        public AnonymousColumnBatch(int numDocs, Column[] columns)
        {
            this.numDocs = numDocs;
            this.columns = columns;
        }
    }

    public class ArrayLongColumn : LongColumn
    {
        private readonly int[] docIds;
        private readonly long[] values;
        public ArrayLongColumn(string name, IndexableFieldType fieldType, int[] docIds, long[] values) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
        }

        public ArrayLongColumn(string name, IndexableFieldType fieldType, NumericKindEnum numericKind, int[] docIds, long[] values) : base(name, fieldType, DensityEnum.SPARSE, numericKind)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
        }

        public override LongTupleCursor Tuples()
        {
            return new AnonymousLongTupleCursor(this);
        }

        private sealed class AnonymousLongTupleCursor : LongTupleCursor
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override long LongValue()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayLongColumn pclass;
            public AnonymousLongTupleCursor(ArrayLongColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    public class ArrayBinaryColumn : BinaryColumn
    {
        private readonly int[] docIds;
        private readonly BytesRef[] values;
        private readonly StoredValue.Type storedType;
        public ArrayBinaryColumn(string name, IndexableFieldType fieldType, int[] docIds, BytesRef[] values) : this(name, fieldType, docIds, values, StoredValue.Type.BINARY)
        {
        }

        public ArrayBinaryColumn(string name, IndexableFieldType fieldType, int[] docIds, BytesRef[] values, StoredValue.Type storedType) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
            this.storedType = storedType;
        }

        public override StoredValue.Type StoredType()
        {
            return storedType;
        }

        public override ObjectTupleCursor<BytesRef> Tuples()
        {
            return new AnonymousObjectTupleCursor(this);
        }

        private sealed class AnonymousObjectTupleCursor : ObjectTupleCursor<BytesRef>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override BytesRef Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayBinaryColumn pclass;
            public AnonymousObjectTupleCursor(ArrayBinaryColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Sparse {@link TokenStreamColumn} backed by parallel docId/stream arrays.
    /// </summary>
    public class ArrayTokenStreamColumn : TokenStreamColumn
    {
        private readonly int[] docIds;
        private readonly TokenStream[] streams;
        public ArrayTokenStreamColumn(string name, IndexableFieldType fieldType, int[] docIds, TokenStream[] streams) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == streams.Length))
                throw new InvalidOperationException("docIds.length==streams.length");
            this.docIds = docIds;
            this.streams = streams;
        }

        public override ObjectTupleCursor<TokenStream> Tuples()
        {
            return new AnonymousObjectTupleCursor1(this);
        }

        private sealed class AnonymousObjectTupleCursor1 : ObjectTupleCursor<TokenStream>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override TokenStream Value()
            {
                return this.pclass.streams[pos];
            }

            private readonly ArrayTokenStreamColumn pclass;
            public AnonymousObjectTupleCursor1(ArrayTokenStreamColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Dense {@link BinaryColumn} backed by a fixed {@link BytesRef} array, one value per doc.
    /// </summary>
    public class ArrayDenseBinaryColumn : BinaryColumn
    {
        private readonly BytesRef[] values;
        public ArrayDenseBinaryColumn(string name, IndexableFieldType fieldType, BytesRef[] values) : base(name, fieldType, DensityEnum.DENSE)
        {
            this.values = values;
        }

        public override ObjectTupleCursor<BytesRef> Tuples()
        {
            return new AnonymousObjectTupleCursor2(this);
        }

        private sealed class AnonymousObjectTupleCursor2 : ObjectTupleCursor<BytesRef>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.values.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override BytesRef Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayDenseBinaryColumn pclass;
            public AnonymousObjectTupleCursor2(ArrayDenseBinaryColumn pclass)
            {
                this.pclass = pclass;
            }
        }

        public override BytesRefValuesCursor Values()
        {
            return new AnonymousBytesRefValuesCursor(values.Length, this);
        }

        private sealed class AnonymousBytesRefValuesCursor : BytesRefValuesCursor
        {
            internal int pos = 0;
            public override BytesRef NextValue()
            {
                if (pos >= this.pclass.values.Length)
                {
                    throw new InvalidOperationException("BytesRefValuesCursor exhausted: size=" + this.pclass.values.Length);
                }

                return this.pclass.values[pos++];
            }

            private readonly int size;
            private readonly ArrayDenseBinaryColumn pclass;
            public AnonymousBytesRefValuesCursor(int size, ArrayDenseBinaryColumn pclass) : base(size)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Dense {@link BinaryColumn} backed by a single contiguous packed {@code byte[]} of {@code n *
    /// width} bytes.
    /// </summary>
    public class ContiguousDenseBinaryColumn : BinaryColumn
    {
        private readonly byte[] packed;
        private readonly int width;
        private readonly int n;
        /// <summary>
        /// </summary>
        /// <param name = "packed">flat array of {@code n * width} bytes; {@code packed[i*width..(i+1)*width)} is
        ///     the value for batch-local doc-id {@code i}.</param>
        /// <param name = "width">number of bytes per value</param>
        public ContiguousDenseBinaryColumn(string name, IndexableFieldType fieldType, byte[] packed, int width) : base(name, fieldType, DensityEnum.DENSE)
        {
            if (Asserts.Enabled && !(packed.Length % width == 0))
                throw new InvalidOperationException("packed.length must be a multiple of width");
            this.packed = packed;
            this.width = width;
            this.n = packed.Length / width;
        }

        public override ObjectTupleCursor<BytesRef> Tuples()
        {
            return new AnonymousObjectTupleCursor3(this);
        }

        private sealed class AnonymousObjectTupleCursor3 : ObjectTupleCursor<BytesRef>
        {
            internal int pos = -1;
            internal readonly BytesRef @ref;
            public override int NextDoc()
            {
                pos++;
                if (pos < this.pclass.n)
                {
                    @ref.offset = pos * this.pclass.width;
                    return pos;
                }

                return DocIdSetIterator.NO_MORE_DOCS;
            }

            public override BytesRef Value()
            {
                return @ref;
            }

            private readonly ContiguousDenseBinaryColumn pclass;
            public AnonymousObjectTupleCursor3(ContiguousDenseBinaryColumn pclass)
            {
                this.pclass = pclass;
                this.@ref = new BytesRef(this.pclass.packed, 0, this.pclass.width);
            }
        }

        public override BytesRefValuesCursor Values()
        {
            return new AnonymousBytesRefValuesCursor1(n, this);
        }

        private sealed class AnonymousBytesRefValuesCursor1 : BytesRefValuesCursor
        {
            internal int consumed = 0;
            internal readonly BytesRef @ref;
            public override BytesRef NextValue()
            {
                if (consumed >= this.pclass.n)
                {
                    throw new InvalidOperationException("BytesRefValuesCursor exhausted: size=" + this.pclass.n);
                }

                @ref.offset = consumed * this.pclass.width;
                consumed++;
                return @ref;
            }

            /// <summary>
            /// Single bulk copy — exercises the override path.
            /// </summary>
            public override void FillPackedPoints(byte[] dst, int offset, int length, int width)
            {
                if (consumed + length > this.pclass.n)
                {
                    throw new InvalidOperationException("BytesRefValuesCursor exhausted: size=" + this.pclass.n);
                }

                Array.Copy(this.pclass.packed, consumed * width, dst, offset, length * width);
                consumed += length;
            }

            private readonly int n;
            private readonly ContiguousDenseBinaryColumn pclass;
            public AnonymousBytesRefValuesCursor1(int n, ContiguousDenseBinaryColumn pclass) : base(n)
            {
                this.n = n;
                this.pclass = pclass;
                this.@ref = new BytesRef(this.pclass.packed, 0, this.pclass.width);
            }
        }
    }

    /// <summary>
    /// Dense {@link LongColumn} with an optional bulk values cursor.
    /// </summary>
    public class ArrayDenseLongColumn : LongColumn
    {
        private readonly long[] values;
        public ArrayDenseLongColumn(string name, IndexableFieldType fieldType, long[] values) : base(name, fieldType, DensityEnum.DENSE)
        {
            this.values = values;
        }

        public ArrayDenseLongColumn(string name, IndexableFieldType fieldType, NumericKindEnum numericKind, long[] values) : base(name, fieldType, DensityEnum.DENSE, numericKind)
        {
            this.values = values;
        }

        public override LongTupleCursor Tuples()
        {
            return new AnonymousLongTupleCursor1(this);
        }

        private sealed class AnonymousLongTupleCursor1 : LongTupleCursor
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.values.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override long LongValue()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayDenseLongColumn pclass;
            public AnonymousLongTupleCursor1(ArrayDenseLongColumn pclass)
            {
                this.pclass = pclass;
            }
        }

        public override LongValuesCursor Values()
        {
            return new AnonymousLongValuesCursor(values.Length, this);
        }

        private sealed class AnonymousLongValuesCursor : LongValuesCursor
        {
            internal int pos = 0;
            public override long NextLong()
            {
                if (pos >= this.pclass.values.Length)
                {
                    throw new InvalidOperationException("LongValuesCursor exhausted: size=" + this.pclass.values.Length);
                }

                return this.pclass.values[pos++];
            }

            public override void FillDocValues(long[] dst, int offset, int length)
            {
                if (pos + length > this.pclass.values.Length)
                {
                    throw new InvalidOperationException("LongValuesCursor exhausted: size=" + this.pclass.values.Length);
                }

                Array.Copy(this.pclass.values, pos, dst, offset, length);
                pos += length;
            }

            private readonly int size;
            private readonly ArrayDenseLongColumn pclass;
            public AnonymousLongValuesCursor(int size, ArrayDenseLongColumn pclass) : base(size)
            {
                this.pclass = pclass;
            }
        }
    }

    public class ArrayFloatVectorColumn : VectorColumn<float[]>
    {
        private readonly int[] docIds;
        private readonly float[][] values;
        public ArrayFloatVectorColumn(string name, IndexableFieldType fieldType, int[] docIds, float[][] values) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
        }

        public override ObjectTupleCursor<float[]> Tuples()
        {
            return new AnonymousObjectTupleCursor4(this);
        }

        private sealed class AnonymousObjectTupleCursor4 : ObjectTupleCursor<float[]>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override float[] Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayFloatVectorColumn pclass;
            public AnonymousObjectTupleCursor4(ArrayFloatVectorColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    public class ArrayByteVectorColumn : VectorColumn<byte[]>
    {
        private readonly int[] docIds;
        private readonly byte[][] values;
        public ArrayByteVectorColumn(string name, IndexableFieldType fieldType, int[] docIds, byte[][] values) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
        }

        public override ObjectTupleCursor<byte[]> Tuples()
        {
            return new AnonymousObjectTupleCursor5(this);
        }

        private sealed class AnonymousObjectTupleCursor5 : ObjectTupleCursor<byte[]>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override byte[] Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayByteVectorColumn pclass;
            public AnonymousObjectTupleCursor5(ArrayByteVectorColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    public class ArrayDenseFloatVectorColumn : VectorColumn<float[]>
    {
        private readonly float[][] values;
        private readonly bool bulkFill;

        public ArrayDenseFloatVectorColumn(string name, IndexableFieldType fieldType, float[][] values) : base(name, fieldType, DensityEnum.DENSE)
        {
            this.bulkFill = LuceneTestCase.Random().NextBoolean();
            this.values = values;
        }

        public override ObjectTupleCursor<float[]> Tuples()
        {
            return new AnonymousObjectTupleCursor6(this);
        }

        private sealed class AnonymousObjectTupleCursor6 : ObjectTupleCursor<float[]>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.values.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override float[] Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayDenseFloatVectorColumn pclass;
            public AnonymousObjectTupleCursor6(ArrayDenseFloatVectorColumn pclass)
            {
                this.pclass = pclass;
            }
        }

        public override VectorValuesCursor<float[]> Values()
        {
            return VectorValuesCursor(values, FieldType().VectorDimension(), bulkFill);
        }
    }

    public class ArrayDenseByteVectorColumn : VectorColumn<byte[]>
    {
        private readonly byte[][] values;
        private readonly bool bulkFill;

        public ArrayDenseByteVectorColumn(string name, IndexableFieldType fieldType, byte[][] values) : base(name, fieldType, DensityEnum.DENSE)
        {
            this.bulkFill = LuceneTestCase.Random().NextBoolean();
            this.values = values;
        }

        public override ObjectTupleCursor<byte[]> Tuples()
        {
            return new AnonymousObjectTupleCursor7(this);
        }

        private sealed class AnonymousObjectTupleCursor7 : ObjectTupleCursor<byte[]>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.values.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override byte[] Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ArrayDenseByteVectorColumn pclass;
            public AnonymousObjectTupleCursor7(ArrayDenseByteVectorColumn pclass)
            {
                this.pclass = pclass;
            }
        }

        public override VectorValuesCursor<byte[]> Values()
        {
            return VectorValuesCursor(values, FieldType().VectorDimension(), bulkFill);
        }
    }

    public class ArrayDenseFloat16VectorColumn : VectorColumn<short[]>
    {
        private readonly short[][] values;
        private readonly bool bulkFill;

        public ArrayDenseFloat16VectorColumn(string name, IndexableFieldType fieldType, short[][] values) : base(name, fieldType, Column.DensityEnum.DENSE)
        {
            this.bulkFill = LuceneTestCase.Random().NextBoolean();
            this.values = values;
        }

        public override ObjectTupleCursor<short[]> Tuples()
        {
            return new AnonymousObjectTupleCursor10(this);
        }

        private sealed class AnonymousObjectTupleCursor10(ArrayDenseFloat16VectorColumn pclass) : ObjectTupleCursor<short[]>
        {
            internal int pos = -1;

            public override int NextDoc()
            {
                pos++;
                return pos < pclass.values.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override short[] Value()
            {
                return pclass.values[pos];
            }
        }

        public override VectorValuesCursor<short[]> Values()
        {
            return VectorValuesCursor(values, FieldType().VectorDimension(), bulkFill);
        }
    }

    /// <summary>
    /// Returns a dense vector cursor over {@code rows}. When {@code bulkFill} is true and every row
    /// has {@code dimension} elements, {@link VectorValuesCursor#fill} is overridden with a single
    /// copy from a flat row-major array; otherwise it uses the default per-vector implementation.
    /// </summary>
    internal static VectorValuesCursor<T> VectorValuesCursor<T>(T[] rows, int dimension, bool bulkFill)
        where T : class
    {
        bool uniform = true;
        foreach (T row in rows)
        {
            uniform &= ((Array)(object)row).Length == dimension;
        }

        T flat;
        if (bulkFill && uniform)
        {
            flat = (T)(object)Array.CreateInstance(typeof(T).GetElementType(), rows.Length * dimension);
            for (int i = 0; i < rows.Length; i++)
            {
                Array.Copy((Array)(object)rows[i], 0, (Array)(object)flat, i * dimension, dimension);
            }
        }
        else
        {
            flat = null;
        }

        return new AnonymousVectorValuesCursor<T>(rows, flat, dimension);
    }

    private sealed class AnonymousVectorValuesCursor<T>(T[] rows, T flat, int dimension) : VectorValuesCursor<T>(rows.Length, dimension)
        where T : class
    {
        internal int pos;

        private void Advance(int count)
        {
            if (count > Size() - pos)
            {
                throw new InvalidOperationException("cannot consume " + count + " vectors; " + pos + " of " + Size() + " consumed");
            }

            pos += count;
        }

        public override T Next()
        {
            Advance(1);
            return rows[pos - 1];
        }

        public override void Fill(T dst, int dstOffset, int count)
        {
            if (flat == null)
            {
                base.Fill(dst, dstOffset, count);
                return;
            }

            int start = pos;
            Advance(count);
            Array.Copy((Array)(object)flat, start * dimension, (Array)(object)dst, dstOffset, count * dimension);
        }
    }

    // ---------------------------------------------------------------------------
    // Throwing-cursor helpers: each variant throws the supplied RuntimeException
    // at a designated cursor index so tests can exercise the failure-cleanup path
    // in DocumentsWriterPerThread#updateBatch.
    // ---------------------------------------------------------------------------
    /// <summary>
    /// Sparse {@link LongColumn} whose tuple cursor throws after {@code throwAt} successful calls.
    /// </summary>
    public class ThrowingLongColumn : LongColumn
    {
        private readonly int[] docIds;
        private readonly long[] values;
        private readonly int throwAt;
        private readonly Exception exception;
        public ThrowingLongColumn(string name, IndexableFieldType fieldType, int[] docIds, long[] values, int throwAt, Exception exception) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
            this.throwAt = throwAt;
            this.exception = exception;
        }

        public override LongTupleCursor Tuples()
        {
            return new AnonymousLongTupleCursor2(this);
        }

        private sealed class AnonymousLongTupleCursor2 : LongTupleCursor
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                if (pos == this.pclass.throwAt)
                {
                    throw this.pclass.exception;
                }

                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override long LongValue()
            {
                return this.pclass.values[pos];
            }

            private readonly ThrowingLongColumn pclass;
            public AnonymousLongTupleCursor2(ThrowingLongColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Dense {@link LongColumn} whose values cursor throws partway through {@link
    /// LongValuesCursor#fillDocValues}. The tuple cursor (used by row pass) is well-behaved.
    /// </summary>
    public class ThrowingDenseLongColumn : LongColumn
    {
        private readonly long[] values;
        private readonly int throwAt;
        private readonly Exception exception;
        public ThrowingDenseLongColumn(string name, IndexableFieldType fieldType, long[] values, int throwAt, Exception exception) : base(name, fieldType, DensityEnum.DENSE)
        {
            this.values = values;
            this.throwAt = throwAt;
            this.exception = exception;
        }

        public override LongTupleCursor Tuples()
        {
            return new AnonymousLongTupleCursor3(this);
        }

        private sealed class AnonymousLongTupleCursor3 : LongTupleCursor
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.values.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override long LongValue()
            {
                return this.pclass.values[pos];
            }

            private readonly ThrowingDenseLongColumn pclass;
            public AnonymousLongTupleCursor3(ThrowingDenseLongColumn pclass)
            {
                this.pclass = pclass;
            }
        }

        public override LongValuesCursor Values()
        {
            return new AnonymousLongValuesCursor1(values.Length, this);
        }

        private sealed class AnonymousLongValuesCursor1 : LongValuesCursor
        {
            internal int pos = 0;
            public override long NextLong()
            {
                if (pos == this.pclass.throwAt)
                {
                    throw this.pclass.exception;
                }

                return this.pclass.values[pos++];
            }

            public override void FillDocValues(long[] dst, int offset, int length)
            {
                for (int i = 0; i < length; i++)
                {
                    if (pos == this.pclass.throwAt)
                    {
                        throw this.pclass.exception;
                    }

                    dst[offset + i] = this.pclass.values[pos++];
                }
            }

            private readonly int size;
            private readonly ThrowingDenseLongColumn pclass;
            public AnonymousLongValuesCursor1(int size, ThrowingDenseLongColumn pclass) : base(size)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Sparse {@link BinaryColumn} whose tuple cursor throws after {@code throwAt} calls.
    /// </summary>
    public class ThrowingBinaryColumn : BinaryColumn
    {
        private readonly int[] docIds;
        private readonly BytesRef[] values;
        private readonly int throwAt;
        private readonly Exception exception;
        public ThrowingBinaryColumn(string name, IndexableFieldType fieldType, int[] docIds, BytesRef[] values, int throwAt, Exception exception) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
            this.throwAt = throwAt;
            this.exception = exception;
        }

        public override ObjectTupleCursor<BytesRef> Tuples()
        {
            return new AnonymousObjectTupleCursor8(this);
        }

        private sealed class AnonymousObjectTupleCursor8 : ObjectTupleCursor<BytesRef>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                if (pos == this.pclass.throwAt)
                {
                    throw this.pclass.exception;
                }

                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override BytesRef Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ThrowingBinaryColumn pclass;
            public AnonymousObjectTupleCursor8(ThrowingBinaryColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Sparse float {@link VectorColumn} whose tuple cursor throws after {@code throwAt} calls.
    /// </summary>
    public class ThrowingFloatVectorColumn : VectorColumn<float[]>
    {
        private readonly int[] docIds;
        private readonly float[][] values;
        private readonly int throwAt;
        private readonly Exception exception;
        public ThrowingFloatVectorColumn(string name, IndexableFieldType fieldType, int[] docIds, float[][] values, int throwAt, Exception exception) : base(name, fieldType, DensityEnum.SPARSE)
        {
            if (Asserts.Enabled && !(docIds.Length == values.Length))
                throw new InvalidOperationException("docIds.length==values.length");
            this.docIds = docIds;
            this.values = values;
            this.throwAt = throwAt;
            this.exception = exception;
        }

        public override ObjectTupleCursor<float[]> Tuples()
        {
            return new AnonymousObjectTupleCursor9(this);
        }

        private sealed class AnonymousObjectTupleCursor9 : ObjectTupleCursor<float[]>
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                if (pos == this.pclass.throwAt)
                {
                    throw this.pclass.exception;
                }

                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override float[] Value()
            {
                return this.pclass.values[pos];
            }

            private readonly ThrowingFloatVectorColumn pclass;
            public AnonymousObjectTupleCursor9(ThrowingFloatVectorColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Sparse {@link DictionaryColumn} backed by parallel docId/ordinal arrays.
    /// </summary>
    public class ArrayDictionaryColumn : DictionaryColumn
    {
        private readonly int[] docIds;
        private readonly int[] ords;
        private readonly StoredValue.Type storedType;
        public ArrayDictionaryColumn(string name, IndexableFieldType fieldType, IList<BytesRef> dictionary, int[] docIds, int[] ords) : this(name, fieldType, dictionary, docIds, ords, StoredValue.Type.BINARY)
        {
        }

        public ArrayDictionaryColumn(string name, IndexableFieldType fieldType, IList<BytesRef> dictionary, int[] docIds, int[] ords, StoredValue.Type storedType) : base(name, fieldType, DensityEnum.SPARSE, dictionary)
        {
            if (Asserts.Enabled && !(docIds.Length == ords.Length))
                throw new InvalidOperationException("docIds.length==ords.length");
            this.docIds = docIds;
            this.ords = ords;
            this.storedType = storedType;
        }

        public override StoredValue.Type StoredType()
        {
            return storedType;
        }

        public override OrdinalsTupleCursor Tuples()
        {
            return new AnonymousOrdinalsTupleCursor(this);
        }

        private sealed class AnonymousOrdinalsTupleCursor : OrdinalsTupleCursor
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.docIds.Length ? this.pclass.docIds[pos] : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override int OrdValue()
            {
                return this.pclass.ords[pos];
            }

            private readonly ArrayDictionaryColumn pclass;
            public AnonymousOrdinalsTupleCursor(ArrayDictionaryColumn pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// Dense {@link DictionaryColumn} backed by a contiguous ordinal array.
    /// </summary>
    public class ArrayDenseDictionaryColumn : DictionaryColumn
    {
        private readonly int[] ords;
        public ArrayDenseDictionaryColumn(string name, IndexableFieldType fieldType, IList<BytesRef> dictionary, int[] ords) : base(name, fieldType, DensityEnum.DENSE, dictionary)
        {
            this.ords = ords;
        }

        public override OrdinalsTupleCursor Tuples()
        {
            return new AnonymousOrdinalsTupleCursor1(this);
        }

        private sealed class AnonymousOrdinalsTupleCursor1 : OrdinalsTupleCursor
        {
            internal int pos = -1;
            public override int NextDoc()
            {
                pos++;
                return pos < this.pclass.ords.Length ? pos : DocIdSetIterator.NO_MORE_DOCS;
            }

            public override int OrdValue()
            {
                return this.pclass.ords[pos];
            }

            private readonly ArrayDenseDictionaryColumn pclass;
            public AnonymousOrdinalsTupleCursor1(ArrayDenseDictionaryColumn pclass)
            {
                this.pclass = pclass;
            }
        }

        public override OrdinalsCursor Values()
        {
            return new AnonymousOrdinalsCursor(ords.Length, this);
        }

        private sealed class AnonymousOrdinalsCursor : OrdinalsCursor
        {
            internal int pos = 0;
            public override int NextOrd()
            {
                if (pos >= this.pclass.ords.Length)
                {
                    throw new InvalidOperationException("OrdinalsCursor exhausted: size=" + this.pclass.ords.Length);
                }

                return this.pclass.ords[pos++];
            }

            private readonly int size;
            private readonly ArrayDenseDictionaryColumn pclass;
            public AnonymousOrdinalsCursor(int size, ArrayDenseDictionaryColumn pclass) : base(size)
            {
                this.pclass = pclass;
            }
        }
    }
}