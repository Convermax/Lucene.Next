using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Base class for producing <see cref="MultiLongValues"/>. See also <see cref="LongValuesSource"/> for a
/// single-valued version.
/// </para>
/// <para>
/// MultiLongValuesSource objects for long and int-valued NumericDocValues/SortedNumericDocValues
/// fields can be obtained by calling <see cref="FromLongField(string)"/> and <see cref="FromIntField(string)"/>. This is valid for both multi-valued and single-valued fields.
/// </para>
/// <para>
/// To obtain a MultiLongValuesSource from a float or double-valued
/// NumericDocValues/SortedNumericDocValues field, use <see cref="MultiDoubleValuesSource.FromFloatField(string)"/> or <see cref="MultiDoubleValuesSource.FromDoubleField(string)"/> and then call <see cref="MultiDoubleValuesSource.ToMultiLongValuesSource()"/>.
/// </para>
/// <para>
/// To obtain a MultiLongValuesSource from an existing <see cref="LongValuesSource"/>, see <see cref="FromSingleValued(LongValuesSource)"/>. Instances created in this way can be "unwrapped" using
/// <see cref="UnwrapSingleton(MultiLongValuesSource)"/> if necessary. Note that scores are never provided
/// to the underlying <c>LongValuesSource</c>. <see cref="LongValuesSource.Rewrite(IndexSearcher)"/> will
/// also never be called. The user should be aware of this if using a <c>LongValuesSource</c> that
/// relies on rewriting or scores. The faceting use-cases don't call rewrite or provide scores, which
/// is why this simplification was made.
/// </para>
/// <para>
/// Currently meant only for use within the faceting module. Could be further generalized and made
/// available for more use-cases outside faceting if there is a desire to do so.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class MultiLongValuesSource
{
    public abstract bool IsCacheable(LeafReaderContext ctx);
    /// <summary>
    /// Instantiates a new MultiLongValuesSource
    /// </summary>
    public MultiLongValuesSource()
    {
    }

    /// <summary>
    /// Returns a <see cref="MultiLongValues"/> instance for the passed-in LeafReaderContext
    /// </summary>
    public abstract MultiLongValues GetValues(LeafReaderContext ctx);

    public abstract override int GetHashCode();

    public abstract override bool Equals(object o);

    public abstract override string ToString();

    /// <summary>
    /// Creates a MultiLongValuesSource that wraps a long-valued field
    /// </summary>
    public static MultiLongValuesSource FromLongField(string field)
    {
        return new FieldMultiValueSource(field);
    }

    /// <summary>
    /// Creates a MultiLongValuesSource that wraps an int-valued field
    /// </summary>
    public static MultiLongValuesSource FromIntField(string field)
    {
        return FromLongField(field);
    }

    /// <summary>
    /// Creates a MultiLongValuesSource that wraps a single-valued <c>LongValuesSource</c>
    /// </summary>
    public static MultiLongValuesSource FromSingleValued(LongValuesSource singleValued)
    {
        return new SingleValuedAsMultiValued(singleValued);
    }

    /// <summary>
    /// Returns a single-valued view of the <c>MultiLongValuesSource</c> if it was previously wrapped
    /// with <see cref="FromSingleValued(LongValuesSource)"/>, or null.
    /// </summary>
    public static LongValuesSource UnwrapSingleton(MultiLongValuesSource @in)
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
    /// Convert to a MultiDoubleValuesSource by casting long values to doubles
    /// </summary>
    public MultiDoubleValuesSource ToMultiDoubleValuesSource()
    {
        return new DoubleLongValuesSources(this);
    }

    private class FieldMultiValueSource : MultiLongValuesSource
    {
        private readonly string field;

        internal FieldMultiValueSource(string field)
        {
            this.field = field;
        }

        public override MultiLongValues GetValues(LeafReaderContext ctx)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, field);
            return new AnonymousMultiLongValues(docValues);
        }

        private sealed class AnonymousMultiLongValues(SortedNumericDocValues docValues) : MultiLongValues
        {
            public override long ValueCount => docValues.DocValueCount;

            public override long NextValue()
            {
                return docValues.NextValue();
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
            return Objects.Hash(field);
        }

        public override bool Equals(object o)
        {
            if (o == this)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            FieldMultiValueSource that = (FieldMultiValueSource)o;
            return Objects.Equals(field, that.field);
        }

        public override string ToString()
        {
            return "multi-long(" + field + ")";
        }
    }

    private class SingleValuedAsMultiValued : MultiLongValuesSource
    {
        internal readonly LongValuesSource @in;

        internal SingleValuedAsMultiValued(LongValuesSource @in)
        {
            this.@in = @in;
        }

        public override MultiLongValues GetValues(LeafReaderContext ctx)
        {
            LongValues singleValued = @in.GetValues(ctx, null);
            return new AnonymousMultiLongValues1(singleValued);
        }

        private sealed class AnonymousMultiLongValues1(LongValues singleValued) : MultiLongValues
        {
            public override long ValueCount => 1;

            public override long NextValue()
            {
                return singleValued.LongValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return singleValued.AdvanceExact(doc);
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
            return "multi-long(" + @in + ")";
        }
    }

    private class DoubleLongValuesSources : MultiDoubleValuesSource
    {
        private readonly MultiLongValuesSource @in;

        internal DoubleLongValuesSources(MultiLongValuesSource @in)
        {
            this.@in = @in;
        }

        public override MultiDoubleValues GetValues(LeafReaderContext ctx)
        {
            MultiLongValues longValues = @in.GetValues(ctx);
            return new AnonymousMultiDoubleValues(longValues);
        }

        private sealed class AnonymousMultiDoubleValues(MultiLongValues longValues) : MultiDoubleValues
        {
            public override long ValueCount => longValues.ValueCount;

            public override double NextValue()
            {
                return (double)longValues.NextValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return longValues.AdvanceExact(doc);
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
            DoubleLongValuesSources that = (DoubleLongValuesSources)o;
            return Objects.Equals(@in, that.@in);
        }

        public override string ToString()
        {
            return "multi-long(" + @in + ")";
        }
    }
}
