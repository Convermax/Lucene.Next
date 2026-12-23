using Lucene.Codecs;
using Lucene.Search;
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
/// <summary>
/// Vector values restricted to {@code [start, end)} rather than merely masked.
///
/// <p>Merging vectors walks every value with {@link KnnVectorValues.DocIndexIterator#nextDoc()} and
/// drops whatever the document map sends to {@code -1}, having already read it. Each output of a
/// partitioned merge would therefore read every vector of every input, and k outputs would read them
/// k times -- which for a vector index is most of the data. Seeking to the range instead makes the
/// outputs together read each vector once.
///
/// <p>Only the iteration is restricted. Ordinals still belong to the reader underneath, so {@code
/// vectorValue(ord)} is unchanged and {@link KnnVectorValues#size()} still reports what that reader
/// holds: a caller reaches a value through the ordinal an iterator gave it, never by counting.
/// </summary>
internal sealed class DocRangeKnnVectorsReader : KnnVectorsReader
{
    private readonly KnnVectorsReader @in;
    private readonly int start;
    private readonly int end;

    internal DocRangeKnnVectorsReader(KnnVectorsReader @in, int start, int end)
    {
        this.@in = @in;
        this.start = start;
        this.end = end;
    }

    /// <summary>
    /// The reader underneath, however many times it has been narrowed.
    ///
    /// <p>Every output of one partitioned merge narrows the same reader, so anything that must happen
    /// once per reader -- {@link KnnVectorsReader#finishMerge()} -- has to be able to tell that these
    /// are the same reader.
    /// </summary>
    internal static KnnVectorsReader Unwrap(KnnVectorsReader reader)
    {
        while (reader is DocRangeKnnVectorsReader ranged)
        {
            reader = ranged.@in;
        }

        return reader;
    }

    private KnnVectorValues.DocIndexIterator RangeIterator(KnnVectorValues.DocIndexIterator it)
    {
        return new AnonymousKnnVectorValues(this, it);
    }

    private sealed class AnonymousKnnVectorValues(DocRangeKnnVectorsReader pclass, KnnVectorValues.DocIndexIterator it) : KnnVectorValues.DocIndexIterator
    {
        private int doc = -1;

        public override int Index()
        {
            return it.Index();
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            // Once past the range, stay there rather than stepping the iterator underneath into the
            // documents another output owns.
            if (doc >= pclass.end)
            {
                return doc = NO_MORE_DOCS;
            }
            // The first call seeks to the range; the rest walk inside it.
            return doc = Clamp(doc < pclass.start ? it.Advance(pclass.start) : it.NextDoc());
        }

        public override int Advance(int target)
        {
            return doc = Clamp(it.Advance(Math.Max(target, pclass.start)));
        }

        public override long Cost()
        {
            return pclass.end - pclass.start;
        }

        private int Clamp(int d)
        {
            return d >= pclass.end ? NO_MORE_DOCS : d;
        }
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        FloatVectorValues values = @in.GetFloatVectorValues(field);
        if (values == null)
        {
            return null;
        }

        return Wrap(values);
    }

    private FloatVectorValues Wrap(FloatVectorValues values)
    {
        return new AnonymousFloatVectorValues(this, values);
    }

    private sealed class AnonymousFloatVectorValues(DocRangeKnnVectorsReader pclass, FloatVectorValues values) : FloatVectorValues
    {
        public override float[] VectorValue(int ord)
        {
            return values.VectorValue(ord);
        }

        public override FloatVectorValues Copy()
        {
            return pclass.Wrap(values.Copy());
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Size();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return pclass.RangeIterator(values.GetEnumerator());
        }
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        ByteVectorValues values = @in.GetByteVectorValues(field);
        if (values == null)
        {
            return null;
        }

        return WrapBytes(values);
    }

    private ByteVectorValues WrapBytes(ByteVectorValues values)
    {
        return new AnonymousByteVectorValues(this, values);
    }

    private sealed class AnonymousByteVectorValues(DocRangeKnnVectorsReader pclass, ByteVectorValues values) : ByteVectorValues
    {
        public override byte[] VectorValue(int ord)
        {
            return values.VectorValue(ord);
        }

        public override ByteVectorValues Copy()
        {
            return pclass.WrapBytes(values.Copy());
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Size();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return pclass.RangeIterator(values.GetEnumerator());
        }
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        Float16VectorValues values = @in.GetFloat16VectorValues(field);
        if (values == null)
        {
            return null;
        }

        return WrapFloat16(values);
    }

    private Float16VectorValues WrapFloat16(Float16VectorValues values)
    {
        return new AnonymousFloat16VectorValues(this, values);
    }

    private sealed class AnonymousFloat16VectorValues(DocRangeKnnVectorsReader pclass, Float16VectorValues values) : Float16VectorValues
    {
        public override short[] VectorValue(int ord)
        {
            return values.VectorValue(ord);
        }

        public override Float16VectorValues Copy()
        {
            return pclass.WrapFloat16(values.Copy());
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Size();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return pclass.RangeIterator(values.GetEnumerator());
        }
    }

    // Search is not part of a merge; it is left to the reader underneath, over all of its documents.
    public override void Search(string field, float[] target, KnnCollector collector, AcceptDocs acceptDocs)
    {
        @in.Search(field, target, collector, acceptDocs);
    }

    public override void Search(string field, byte[] target, KnnCollector collector, AcceptDocs acceptDocs)
    {
        @in.Search(field, target, collector, acceptDocs);
    }

    public override void Search(string field, short[] target, KnnCollector collector, AcceptDocs acceptDocs)
    {
        @in.Search(field, target, collector, acceptDocs);
    }

    public override KnnVectorsReader GetMergeInstance()
    {
        return new DocRangeKnnVectorsReader(@in.GetMergeInstance(), start, end);
    }

    public override void FinishMerge()
    {
        @in.FinishMerge();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        @in.CheckIntegrity(merge);
    }

    public override void Dispose()
    {
        // The wrapped reader is owned by the reader this narrows, not by the narrowing.
    }
}
