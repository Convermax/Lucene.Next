using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene99;
public class TestKnnVectorsFormatCustomWriter : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(new PagedHnswVectorsFormat());
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }

    /// <summary>
    /// A {@link KnnVectorsFormat} that produces an HNSW writer whose underlying flat vector writer
    /// uses the paged storage strategy. Reads are delegated to a standard {@link
    /// Lucene99HnswVectorsFormat} — the on-disk format is unchanged.
    /// </summary>
    private sealed class PagedHnswVectorsFormat : KnnVectorsFormat
    {
        private static readonly FlatVectorsScorer SCORER = FlatVectorScorerUtil.GetLucene99FlatVectorsScorer();
        private static readonly FlatVectorsFormat FLAT_FORMAT = new Lucene99FlatVectorsFormat(SCORER);
        private static readonly Lucene99HnswVectorsFormat READ_FORMAT = new Lucene99HnswVectorsFormat();
        internal PagedHnswVectorsFormat() : base("Lucene99HnswVectorsFormat")
        {
        }

        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            // Build a flat writer with our paged strategy, and wrap it in the standard HNSW writer.
            var flatWriter = new Lucene99FlatVectorsWriter(state, SCORER, PagedFieldVectorsWriter<object>.Create);
            return new Lucene99HnswVectorsWriter(state, Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, FLAT_FORMAT, flatWriter, Lucene99HnswVectorsFormat.DEFAULT_NUM_MERGE_WORKER, null);
        }

        public override KnnVectorsReader FieldsReader(SegmentReadState state)
        {
            return READ_FORMAT.FieldsReader(state);
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return DEFAULT_MAX_DIMENSIONS;
        }
    }

    /// <summary>
    /// A {@link FlatFieldVectorsWriter} that accumulates vectors into a list of fixed-size {@link
    /// ByteBuffer} pages, each holding {@link #VECTORS_PER_PAGE} vectors.
    /// </summary>
    private abstract class PagedFieldVectorsWriter<T> : FlatFieldVectorsWriter<T>
        where T : class
    {
        private static readonly long SHALLOW_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(PagedFieldVectorsWriter<T>));
        /// <summary>
        /// Fixed at 10 to keep the test deliberately simple.
        /// </summary>
        private static readonly int VECTORS_PER_PAGE = 10;
        private readonly FieldInfo fieldInfo;
        private readonly int bytesPerVector;
        private readonly DocsWithFieldSet docsWithField = new DocsWithFieldSet();
        private readonly IList<Special.ByteBuffer> pages = new List<Special.ByteBuffer>();
        private int size;
        private int lastDocID = -1;
        private bool finished;
        internal static FlatFieldVectorsWriter Create(FieldInfo fi)
        {
            return fi.GetVectorEncoding() switch
            {
                VectorEncoding.BYTE => new BytePaged(fi),
                VectorEncoding.FLOAT16 => new Float16Paged(fi),
                VectorEncoding.FLOAT32 => new FloatPaged(fi)};
        }

        internal PagedFieldVectorsWriter(FieldInfo fi, int bytesPerVector)
        {
            this.fieldInfo = fi;
            this.bytesPerVector = bytesPerVector;
        }

        /// <summary>
        /// Writes one vector's worth of bytes into {@code buf} at its current position.
        /// </summary>
        internal abstract void Serialize(Special.ByteBuffer buf, T vector);
        /// <summary>
        /// Reads one vector's worth of bytes from {@code buf} at its current position.
        /// </summary>
        internal abstract T Deserialize(Special.ByteBuffer buf);
        /// <summary>
        /// Returns a fresh, positioned view of the byte region holding vector {@code ord}.
        /// </summary>
        private Special.ByteBuffer BufferFor(int ord)
        {
            Special.ByteBuffer page = pages[ord / VECTORS_PER_PAGE];
            int offset = (ord % VECTORS_PER_PAGE) * bytesPerVector;
            return new Special.ByteBuffer(page.Array, page.ArrayOffset + offset, bytesPerVector);
        }

        public override void AddValue(int docID, T vectorValue)
        {
            if (finished)
            {
                throw new InvalidOperationException("already finished, cannot add more values");
            }

            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            lastDocID = docID;
            if (size % VECTORS_PER_PAGE == 0)
            {
                pages.Add(Special.ByteBuffer.Wrap(new byte[VECTORS_PER_PAGE * bytesPerVector]));
            }

            Serialize(BufferFor(size), vectorValue);
            docsWithField.Add(docID);
            size++;
        }

        /// <summary>
        /// Unsupported: this writer owns its storage and copies vector bytes directly in {@link
        /// #addValue} via {@link #serialize(ByteBuffer, Object)}. {@code copyValue} is never invoked.
        /// </summary>
        public override T CopyValue(T vectorValue)
        {
            throw new NotSupportedException();
        }

        public override IList<T> GetVectors()
        {
            return new AnonymousAbstractList(this);
        }

        private sealed class AnonymousAbstractList : AbstractList<T>
        {
            public override T Get(int index)
            {
                return this.pclass.Deserialize(this.pclass.BufferFor(index));
            }

            public override int Size()
            {
                return this.pclass.size;
            }

            private readonly PagedFieldVectorsWriter<T> pclass;
            public AnonymousAbstractList(PagedFieldVectorsWriter<T> pclass)
            {
                this.pclass = pclass;
            }
        }

        public override DocsWithFieldSet GetDocsWithFieldSet()
        {
            return docsWithField;
        }

        public override void Finish()
        {
            finished = true;
        }

        public override bool IsFinished()
        {
            return finished;
        }

        public override long RamBytesUsed()
        {
            return SHALLOW_RAM_BYTES_USED + docsWithField.RamBytesUsed() + (long)(pages.Count) * (RamUsageEstimator.NUM_BYTES_OBJECT_REF + VECTORS_PER_PAGE * bytesPerVector);
        }

        private sealed class FloatPaged : PagedFieldVectorsWriter<float[]>
        {
            private readonly int dim;
            internal FloatPaged(FieldInfo fi) : base(fi, fi.GetVectorDimension() * sizeof(float))
            {
                this.dim = fi.GetVectorDimension();
            }

            internal override void Serialize(Special.ByteBuffer buf, float[] vector)
            {
                buf.AsFloatBuffer().Put(vector);
            }

            internal override float[] Deserialize(Special.ByteBuffer buf)
            {
                float[] @out = new float[dim];
                buf.AsFloatBuffer().Get(@out, 0, @out.Length);
                return @out;
            }
        }

        private sealed class BytePaged : PagedFieldVectorsWriter<byte[]>
        {
            private readonly int dim;
            internal BytePaged(FieldInfo fi) : base(fi, fi.GetVectorDimension())
            {
                this.dim = fi.GetVectorDimension();
            }

            internal override void Serialize(Special.ByteBuffer buf, byte[] vector)
            {
                buf.Put(vector, 0, vector.Length);
            }

            internal override byte[] Deserialize(Special.ByteBuffer buf)
            {
                byte[] @out = new byte[dim];
                buf.Get(@out);
                return @out;
            }
        }

        private sealed class Float16Paged : PagedFieldVectorsWriter<short[]>
        {
            private readonly int dim;

            internal Float16Paged(FieldInfo fi) : base(fi, fi.GetVectorDimension() * sizeof(short))
            {
                this.dim = fi.GetVectorDimension();
            }

            internal override void Serialize(Special.ByteBuffer buf, short[] vector)
            {
                buf.AsShortBuffer().Put(vector);
            }

            internal override short[] Deserialize(Special.ByteBuffer buf)
            {
                short[] @out = new short[dim];
                buf.AsShortBuffer().Get(@out, 0, @out.Length);
                return @out;
            }
        }
    }
}