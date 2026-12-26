using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet;

public class TestMultiDoubleValuesSource : MultiValuesSourceTestCase
{
    public virtual void TestRandom()
    {
        MultiDoubleValuesSource valuesSource;

        valuesSource = MultiDoubleValuesSource.FromIntField("single_int");
        AssertNotNull(valuesSource);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_int");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiDoubleValuesSource.FromLongField("single_long");
        AssertNotNull(valuesSource);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_long");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiDoubleValuesSource.FromIntField("multi_int");
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_int");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiDoubleValuesSource.FromLongField("multi_long");
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_long");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc);
        }

        valuesSource = MultiDoubleValuesSource.FromFloatField("single_float");
        AssertNotNull(valuesSource);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_float");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc, false);
        }

        valuesSource = MultiDoubleValuesSource.FromDoubleField("single_double");
        AssertNotNull(valuesSource);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_double");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc, true);
        }

        valuesSource = MultiDoubleValuesSource.FromFloatField("multi_float");
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_float");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc, false);
        }

        valuesSource = MultiDoubleValuesSource.FromDoubleField("multi_double");
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "multi_double");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc, true);
        }
    }

    public virtual void TestFromSingleValued()
    {
        MultiDoubleValuesSource valuesSource;
        DoubleValuesSource singleton;

        valuesSource = MultiDoubleValuesSource.FromSingleValued(DoubleValuesSource.FromFloatField("single_float"));
        singleton = MultiDoubleValuesSource.UnwrapSingleton(valuesSource);
        AssertNotNull(singleton);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_float");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc, false);

            NumericDocValues singletonDv = DocValues.GetNumeric(ctx.Reader, "single_float");
            DoubleValues singletonVals = singleton.GetValues(ctx, null);
            ValidateFieldBasedSource(singletonDv, singletonVals, ctx.Reader.MaxDoc, false);
        }

        valuesSource = MultiDoubleValuesSource.FromSingleValued(DoubleValuesSource.FromDoubleField("single_double"));
        singleton = MultiDoubleValuesSource.UnwrapSingleton(valuesSource);
        AssertNotNull(singleton);
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            SortedNumericDocValues docValues = DocValues.GetSortedNumeric(ctx.Reader, "single_double");
            MultiDoubleValues values = valuesSource.GetValues(ctx);
            ValidateFieldBasedSource(docValues, values, ctx.Reader.MaxDoc, true);

            NumericDocValues singletonDv = DocValues.GetNumeric(ctx.Reader, "single_double");
            DoubleValues singletonVals = singleton.GetValues(ctx, null);
            ValidateFieldBasedSource(singletonDv, singletonVals, ctx.Reader.MaxDoc, true);
        }
    }

    public virtual void TestCacheable()
    {
        MultiDoubleValuesSource valuesSource = MultiDoubleValuesSource.FromDoubleField("multi_double");
        foreach (LeafReaderContext ctx in searcher.IndexReader.Leaves)
        {
            AssertEquals(DocValues.IsCacheable(ctx, "multi_double"), valuesSource.IsCacheable(ctx));
        }
    }

    public virtual void TestEqualsAndHashcode()
    {
        MultiDoubleValuesSource valuesSource1 = MultiDoubleValuesSource.FromLongField("multi_long");
        MultiDoubleValuesSource valuesSource2 = MultiDoubleValuesSource.FromLongField("multi_long");
        MultiDoubleValuesSource valuesSource3 = MultiDoubleValuesSource.FromLongField("multi_int");
        AssertEquals(valuesSource1, valuesSource2);
        AssertNotEquals(valuesSource1, valuesSource3);
        AssertEquals(valuesSource1.GetHashCode(), valuesSource2.GetHashCode());
        AssertNotEquals(valuesSource1.GetHashCode(), valuesSource3.GetHashCode());

        valuesSource1 = MultiDoubleValuesSource.FromSingleValued(DoubleValuesSource.FromLongField("single_long"));
        valuesSource2 = MultiDoubleValuesSource.FromSingleValued(DoubleValuesSource.FromLongField("single_long"));
        valuesSource3 = MultiDoubleValuesSource.FromSingleValued(DoubleValuesSource.FromLongField("single_int"));
        AssertEquals(valuesSource1, valuesSource2);
        AssertNotEquals(valuesSource1, valuesSource3);
        AssertEquals(valuesSource1.GetHashCode(), valuesSource2.GetHashCode());
        AssertNotEquals(valuesSource1.GetHashCode(), valuesSource3.GetHashCode());

        DoubleValuesSource singleton1 = MultiDoubleValuesSource.UnwrapSingleton(valuesSource1);
        DoubleValuesSource singleton2 = MultiDoubleValuesSource.UnwrapSingleton(valuesSource2);
        DoubleValuesSource singleton3 = MultiDoubleValuesSource.UnwrapSingleton(valuesSource3);
        AssertEquals(singleton1, singleton2);
        AssertNotEquals(singleton1, singleton3);
        AssertEquals(singleton1.GetHashCode(), singleton2.GetHashCode());
        AssertNotEquals(singleton1.GetHashCode(), singleton3.GetHashCode());

        valuesSource1 = MultiDoubleValuesSource.FromField("single_long", v => (double)v);
        valuesSource2 = MultiDoubleValuesSource.FromField("single_long", v => -1 * v);
        valuesSource3 = MultiDoubleValuesSource.FromField("single_int", v => (double)v);
        AssertNotEquals(valuesSource1, valuesSource2);
        AssertNotEquals(valuesSource1, valuesSource3);
        AssertNotEquals(valuesSource1.GetHashCode(), valuesSource2.GetHashCode());
        AssertNotEquals(valuesSource1.GetHashCode(), valuesSource3.GetHashCode());
    }
}
