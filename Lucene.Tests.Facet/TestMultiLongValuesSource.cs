using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet;

public class TestMultiLongValuesSource : MultiValuesSourceTestCase
{
    public virtual void TestRandom()
    {
        MultiLongValuesSource valuesSource;

        valuesSource = MultiLongValuesSource.FromIntField("single_int");
        AssertNotNull(valuesSource);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_int");
            MultiLongValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiLongValuesSource.FromLongField("single_long");
        AssertNotNull(valuesSource);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_long");
            MultiLongValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiLongValuesSource.FromIntField("multi_int");
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_int");
            MultiLongValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiLongValuesSource.FromLongField("multi_long");
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_long");
            MultiLongValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }
    }

    public virtual void TestFromSingleValued()
    {
        MultiLongValuesSource valuesSource;
        LongValuesSource singleton;

        valuesSource = MultiLongValuesSource.FromSingleValued(LongValuesSource.FromIntField("single_int"));
        singleton = MultiLongValuesSource.UnwrapSingleton(valuesSource);
        AssertNotNull(singleton);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_int");
            MultiLongValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);

            NumericDocValues singletonDv = DocValues.GetNumeric(ctx.Reader, "single_int");
            LongValues singletonVals = singleton.GetValues(ctx, null);
            ValidateFieldBasedSource(singletonDv, singletonVals, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("single_long"));
        singleton = MultiLongValuesSource.UnwrapSingleton(valuesSource);
        AssertNotNull(singleton);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_long");
            MultiLongValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);

            NumericDocValues singletonDv = DocValues.GetNumeric(ctx.Reader, "single_long");
            LongValues singletonVals = singleton.GetValues(ctx, null);
            ValidateFieldBasedSource(singletonDv, singletonVals, ctx.Reader.MaxDoc);
        }
    }

    public virtual void TestToDouble()
    {
        MultiDoubleValuesSource valuesSource = MultiLongValuesSource.FromLongField("multi_long").ToMultiDoubleValuesSource();
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_long");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }
    }

    public virtual void TestCacheable()
    {
        MultiLongValuesSource valuesSource = MultiLongValuesSource.FromLongField("multi_long");
        foreach (LeafReaderContext ctx in searcher.IndexReader.Leaves)
        {
            AssertEquals(DocValues.IsCacheable(ctx, "multi_long"), valuesSource.IsCacheable(ctx));
        }
    }

    public virtual void TestEqualsAndHashcode()
    {
        MultiLongValuesSource valuesSource1 = MultiLongValuesSource.FromLongField("multi_long");
        MultiLongValuesSource valuesSource2 = MultiLongValuesSource.FromLongField("multi_long");
        MultiLongValuesSource valuesSource3 = MultiLongValuesSource.FromLongField("multi_int");
        AssertEquals(valuesSource1, valuesSource2);
        AssertNotEquals(valuesSource1, valuesSource3);
        AssertEquals(valuesSource1.GetHashCode(), valuesSource2.GetHashCode());
        AssertNotEquals(valuesSource1.GetHashCode(), valuesSource3.GetHashCode());

        valuesSource1 = MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("single_long"));
        valuesSource2 = MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("single_long"));
        valuesSource3 = MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("single_int"));
        AssertEquals(valuesSource1, valuesSource2);
        AssertNotEquals(valuesSource1, valuesSource3);
        AssertEquals(valuesSource1.GetHashCode(), valuesSource2.GetHashCode());
        AssertNotEquals(valuesSource1.GetHashCode(), valuesSource3.GetHashCode());

        LongValuesSource singleton1 = MultiLongValuesSource.UnwrapSingleton(valuesSource1);
        LongValuesSource singleton2 = MultiLongValuesSource.UnwrapSingleton(valuesSource2);
        LongValuesSource singleton3 = MultiLongValuesSource.UnwrapSingleton(valuesSource3);
        AssertEquals(singleton1, singleton2);
        AssertNotEquals(singleton1, singleton3);
        AssertEquals(singleton1.GetHashCode(), singleton2.GetHashCode());
        AssertNotEquals(singleton1.GetHashCode(), singleton3.GetHashCode());

        MultiDoubleValuesSource doubleValuesSource1 = valuesSource1.ToMultiDoubleValuesSource();
        MultiDoubleValuesSource doubleValuesSource2 = valuesSource2.ToMultiDoubleValuesSource();
        MultiDoubleValuesSource doubleValuesSource3 = valuesSource3.ToMultiDoubleValuesSource();
        AssertEquals(doubleValuesSource1, doubleValuesSource2);
        AssertNotEquals(doubleValuesSource1, doubleValuesSource3);
        AssertEquals(doubleValuesSource1.GetHashCode(), doubleValuesSource2.GetHashCode());
        AssertNotEquals(doubleValuesSource1.GetHashCode(), doubleValuesSource3.GetHashCode());
    }
}
