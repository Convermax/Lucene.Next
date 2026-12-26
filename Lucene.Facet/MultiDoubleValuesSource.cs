using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Base class for producing <see cref="MultiDoubleValues"/>. See also <see cref="DoubleValuesSource"/> for a
/// single-valued version.
/// </para>
/// <para>
/// MultiDoubleValuesSource objects for NumericDocValues/SortedNumericDocValues fields can be
/// obtained by calling <see cref="FromFloatField(string)"/>, <see cref="FromDoubleField(string)"/>, <see cref="FromIntField(string)"/>, or <see cref="FromLongField(string)"/>. If custom long-to-double logic is
/// required, <see cref="FromField(string, Func{long, double})"/> can be used. This is valid for both
/// multi-valued and single-valued fields.
/// </para>
/// <para>
/// To obtain a MultiDoubleValuesSource from an existing <see cref="DoubleValuesSource"/>, see <see cref="FromSingleValued(DoubleValuesSource)"/>. Instances created in this way can be "unwrapped" using
/// <see cref="UnwrapSingleton(MultiDoubleValuesSource)"/> if necessary. Note that scores are never
/// provided to the underlying <c>DoubleValuesSource</c>. <see cref="DoubleValuesSource.Rewrite(IndexSearcher)"/> will also never be called. The user should be aware of
/// this if using a <c>DoubleValuesSource</c> that relies on rewriting or scores. The faceting
/// use-cases don't call rewrite or provide scores, which is why this simplification was made.
/// </para>
/// <para>
/// Currently meant only for use within the faceting module. Could be further generalized and made
/// available for more use-cases outside faceting if there is a desire to do so.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class MultiDoubleValuesSource
{
    public abstract bool IsCacheable(LeafReaderContext ctx);
    /// <summary>
    /// Instantiates a new MultiDoubleValuesSource
    /// </summary>
    public MultiDoubleValuesSource()
    {
    }

    /// <summary>
    /// Returns a <see cref="MultiDoubleValues"/> instance for the passed-in LeafReaderContext
    /// </summary>
    public abstract MultiDoubleValues GetValues(LeafReaderContext ctx);

    public abstract override int GetHashCode();

    public abstract override bool Equals(object o);

    public abstract override string ToString();

    /// <summary>
    /// Creates a MultiDoubleValuesSource that wraps a generic NumericDocValues/SortedNumericDocValues
    /// field. Uses the long-to-double decoding logic specified in <c>decoder</c> for converting the
    /// stored value to a double.
    /// </summary>
    public static MultiDoubleValuesSource FromField(string field, Func<long, double> decoder)
    {
        return new FieldMultiValuedSource(field, decoder);
    }

    /// <summary>
    /// Creates a MultiDoubleValuesSource that wraps a double-valued field
    /// </summary>
    public static MultiDoubleValuesSource FromDoubleField(string field)
    {
        return FromField(field, BitConverter.Int64BitsToDouble);
    }

    /// <summary>
    /// Creates a MultiDoubleValuesSource that wraps a float-valued field
    /// </summary>
    public static MultiDoubleValuesSource FromFloatField(string field)
    {
        return FromField(field, v => (double)FloatUtils.IntBitsToFloat((int)v));
    }

    /// <summary>
    /// Creates a MultiDoubleValuesSource that wraps a long-valued field
    /// </summary>
    public static MultiDoubleValuesSource FromLongField(string field)
    {
        return FromField(field, v => (double)v);
    }

    /// <summary>
    /// Creates a MultiDoubleValuesSource that wraps an int-valued field
    /// </summary>
    public static MultiDoubleValuesSource FromIntField(string field)
    {
        return FromLongField(field);
    }

    /// <summary>
    /// Creates a MultiDoubleValuesSource that wraps a single-valued <c>DoubleValuesSource</c>
    /// </summary>
    public static MultiDoubleValuesSource FromSingleValued(DoubleValuesSource singleValued)
    {
        return new SingleValuedAsMultiValued(singleValued);
    }

    /// <summary>
    /// Returns a single-valued view of the <c>MultiDoubleValuesSource</c> if it was previously
    /// wrapped with <see cref="FromSingleValued(DoubleValuesSource)"/>, or null.
    /// </summary>
    public static DoubleValuesSource UnwrapSingleton(MultiDoubleValuesSource @in)
    {
        if (@in is SingleValuedAsMultiValued s)
        {
            return s.@in;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Convert to a MultiLongValuesSource by casting the double values to longs
    /// </summary>
    public MultiLongValuesSource ToMultiLongValuesSource()
    {
        return new LongDoubleValuesSource(this);
    }

    /// <summary>
    /// Convert to a <see cref="MultiLongValuesSource"/> using <see cref="NumericUtils.DoubleToSortableLong"/>
    /// </summary>
    public MultiLongValuesSource ToSortableMultiLongValuesSource()
    {
        return new SortableMultiLongValuesSource(this);
    }

    private class SortableMultiLongValuesSource : MultiLongValuesSource
    {
        internal MultiDoubleValuesSource inner;

        internal SortableMultiLongValuesSource(MultiDoubleValuesSource inner)
        {
            this.inner = Objects.RequireNonNull(inner);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return inner.IsCacheable(ctx);
        }

        public override MultiLongValues GetValues(LeafReaderContext ctx)
        {
            MultiDoubleValues doubleValues = inner.GetValues(ctx);

            return new AnonymousMultiLongValues(doubleValues);
        }

        private sealed class AnonymousMultiLongValues(MultiDoubleValues doubleValues) : MultiLongValues
        {
            public override long ValueCount => doubleValues.ValueCount;

            public override long NextValue()
            {
                return NumericUtils.DoubleToSortableLong(doubleValues.NextValue());
            }

            public override bool AdvanceExact(int doc)
            {
                return doubleValues.AdvanceExact(doc);
            }
        }

        public override int GetHashCode()
        {
            return inner.GetHashCode();
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            SortableMultiLongValuesSource that = (SortableMultiLongValuesSource)o;
            return Objects.Equals(inner, that.inner);
        }

        public override string ToString()
        {
            return "sortableMultiLong(" + inner.ToString() + ")";
        }
    }

    private class FieldMultiValuedSource : MultiDoubleValuesSource
    {
        private readonly string field;
        private readonly Func<long, double> decoder;

        internal FieldMultiValuedSource(string field, Func<long, double> decoder)
        {
            this.field = field;
            this.decoder = decoder;
        }

        public override MultiDoubleValues GetValues(LeafReaderContext ctx)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, field);
            return new AnonymousMultiDoubleValues(this, docValues);
        }

        private sealed class AnonymousMultiDoubleValues(FieldMultiValuedSource pclass, SortedNumericDocValues docValues) : MultiDoubleValues
        {
            public override long ValueCount => docValues.DocValueCount;

            public override double NextValue()
            {
                return pclass.decoder(docValues.NextValue());
            }

            public override bool AdvanceExact(int doc)
            {
                return docValues.AdvanceExact(doc);
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, field);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(field, decoder);
        }

        public override bool Equals(object o)
        {
            if (o == this)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            FieldMultiValuedSource that = (FieldMultiValuedSource)o;
            return Objects.Equals(field, that.field) && Objects.Equals(decoder, that.decoder);
        }

        public override string ToString()
        {
            return "multi-double(" + field + ")";
        }
    }

    private class SingleValuedAsMultiValued : MultiDoubleValuesSource
    {
        internal readonly DoubleValuesSource @in;

        internal SingleValuedAsMultiValued(DoubleValuesSource @in)
        {
            this.@in = @in;
        }

        public override MultiDoubleValues GetValues(LeafReaderContext ctx)
        {
            DoubleValues singleValues = @in.GetValues(ctx, null);
            return new AnonymousMultiDoubleValues1(singleValues);
        }

        private sealed class AnonymousMultiDoubleValues1(DoubleValues singleValues) : MultiDoubleValues
        {
            public override long ValueCount => 1;

            public override double NextValue()
            {
                return singleValues.DoubleValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return singleValues.AdvanceExact(doc);
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return @in.IsCacheable(ctx);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(@in);
        }

        public override bool Equals(object o)
        {
            if (o == this)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            SingleValuedAsMultiValued that = (SingleValuedAsMultiValued)o;
            return Objects.Equals(@in, that.@in);
        }

        public override string ToString()
        {
            return "multi-double(" + @in + ")";
        }
    }

    private class LongDoubleValuesSource : MultiLongValuesSource
    {
        private readonly MultiDoubleValuesSource @in;

        internal LongDoubleValuesSource(MultiDoubleValuesSource @in)
        {
            this.@in = @in;
        }

        public override MultiLongValues GetValues(LeafReaderContext ctx)
        {
            MultiDoubleValues doubleValues = @in.GetValues(ctx);
            return new AnonymousMultiLongValues1(doubleValues);
        }

        private sealed class AnonymousMultiLongValues1(MultiDoubleValues doubleValues) : MultiLongValues
        {
            public override long ValueCount => doubleValues.ValueCount;

            public override long NextValue()
            {
                return (long)doubleValues.NextValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return doubleValues.AdvanceExact(doc);
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return @in.IsCacheable(ctx);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(@in);
        }

        public override bool Equals(object o)
        {
            if (o == this)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            LongDoubleValuesSource that = (LongDoubleValuesSource)o;
            return Objects.Equals(@in, that.@in);
        }

        public override string ToString()
        {
            return "multi-double(" + @in + ")";
        }
    }
}
