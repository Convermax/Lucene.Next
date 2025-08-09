using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Function.Docvalues;
using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using static Lucene.Search.SortedNumericSelector;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Function;
public class TestValueSources : LuceneTestCase
{
    internal static Lucene.Store.Directory dir;
    internal static Analyzer analyzer;
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    internal static readonly ValueSource BOGUS_FLOAT_VS = new FloatFieldSource("bogus_field");
    internal static readonly ValueSource BOGUS_DOUBLE_VS = new DoubleFieldSource("bogus_field");
    internal static readonly ValueSource BOGUS_INT_VS = new IntFieldSource("bogus_field");
    internal static readonly ValueSource BOGUS_LONG_VS = new LongFieldSource("bogus_field");
    internal static readonly IList<string[]> documents = DummyArrays.AsList(new string[][] { new string[] { "0", "3.63", "5.2", "35", "4343", "test", "this is a test test test", "2.13", "3.69", "0.11", "1", "7", "5" }, new string[] { "1", "5.65", "9.3", "54", "1954", "bar", "second test", "12.79", "123.456", "0.01", "12", "900", "3" } });
    public TestValueSources()
    {
        dir = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(analyzer);
        iwConfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig);
        foreach (string[] doc in documents)
        {
            Lucene.Document.Document document = new Lucene.Document.Document();
            document.Add(new StringField("id", doc[0], Field.Store.NO));
            document.Add(new SortedDocValuesField("id", new BytesRef(doc[0])));
            document.Add(new NumericDocValuesField("double", BitConversion.DoubleToRawInt64Bits(double.Parse(doc[1]))));
            document.Add(new NumericDocValuesField("float", FloatUtils.FloatToRawIntBits(float.Parse(doc[2]))));
            document.Add(new NumericDocValuesField("int", int.Parse(doc[3])));
            document.Add(new NumericDocValuesField("long", long.Parse(doc[4])));
            document.Add(new StringField("string", doc[5], Field.Store.NO));
            document.Add(new SortedDocValuesField("string", new BytesRef(doc[5])));
            document.Add(new TextField("text", doc[6], Field.Store.NO));
            document.Add(new SortedNumericDocValuesField("floatMv", NumericUtils.FloatToSortableInt(float.Parse(doc[7]))));
            document.Add(new SortedNumericDocValuesField("floatMv", NumericUtils.FloatToSortableInt(float.Parse(doc[8]))));
            document.Add(new SortedNumericDocValuesField("floatMv", NumericUtils.FloatToSortableInt(float.Parse(doc[9]))));
            document.Add(new SortedNumericDocValuesField("doubleMv", NumericUtils.DoubleToSortableLong(double.Parse(doc[7]))));
            document.Add(new SortedNumericDocValuesField("doubleMv", NumericUtils.DoubleToSortableLong(double.Parse(doc[8]))));
            document.Add(new SortedNumericDocValuesField("doubleMv", NumericUtils.DoubleToSortableLong(double.Parse(doc[9]))));
            document.Add(new SortedNumericDocValuesField("intMv", long.Parse(doc[10])));
            document.Add(new SortedNumericDocValuesField("intMv", long.Parse(doc[11])));
            document.Add(new SortedNumericDocValuesField("intMv", long.Parse(doc[12])));
            document.Add(new SortedNumericDocValuesField("longMv", long.Parse(doc[10])));
            document.Add(new SortedNumericDocValuesField("longMv", long.Parse(doc[11])));
            document.Add(new SortedNumericDocValuesField("longMv", long.Parse(doc[12])));
            iw.AddDocument(document);
        }

        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        iw.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        searcher = null;
        reader.Dispose();
        reader = null;
        dir.Dispose();
        dir = null;
        analyzer.Dispose();
        analyzer = null;
    }

    public virtual void TestConst()
    {
        ValueSource vs = new ConstValueSource(0.3F);
        AssertHits(new FunctionQuery(vs), new float[] { 0.3F, 0.3F });
        AssertAllExist(vs);
    }

    public virtual void TestDiv()
    {
        ValueSource vs = new DivFloatFunction(new ConstValueSource(10F), new ConstValueSource(5F));
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        AssertAllExist(vs);
        vs = new DivFloatFunction(new ConstValueSource(10F), BOGUS_FLOAT_VS);
        AssertNoneExist(vs);
        vs = new DivFloatFunction(BOGUS_FLOAT_VS, new ConstValueSource(10F));
        AssertNoneExist(vs);
    }

    public virtual void TestDocFreq()
    {
        ValueSource vs = new DocFreqValueSource("bogus", "bogus", "text", new BytesRef("test"));
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        AssertAllExist(vs);
    }

    public virtual void TestDoubleConst()
    {
        ValueSource vs = new DoubleConstValueSource(0.3D);
        AssertHits(new FunctionQuery(vs), new float[] { 0.3F, 0.3F });
        AssertAllExist(vs);
    }

    public virtual void TestDouble()
    {
        ValueSource vs = new DoubleFieldSource("double");
        AssertHits(new FunctionQuery(vs), new float[] { 3.63F, 5.65F });
        AssertAllExist(vs);
        AssertNoneExist(BOGUS_DOUBLE_VS);
    }

    public virtual void TestDoubleMultiValued()
    {
        ValueSource vs = new MultiValuedDoubleFieldSource("doubleMv", SortedNumericSelector.Type.MAX);
        AssertHits(new FunctionQuery(vs), new float[] { 3.69F, 123.456F });
        AssertAllExist(vs);
        vs = new MultiValuedDoubleFieldSource("doubleMv", SortedNumericSelector.Type.MIN);
        AssertHits(new FunctionQuery(vs), new float[] { 0.11F, 0.01F });
        AssertAllExist(vs);
    }

    public virtual void TestFloat()
    {
        ValueSource vs = new FloatFieldSource("float");
        AssertHits(new FunctionQuery(vs), new float[] { 5.2F, 9.3F });
        AssertAllExist(vs);
        AssertNoneExist(BOGUS_FLOAT_VS);
    }

    public virtual void TestFloatMultiValued()
    {
        ValueSource vs = new MultiValuedFloatFieldSource("floatMv", SortedNumericSelector.Type.MAX);
        AssertHits(new FunctionQuery(vs), new float[] { 3.69F, 123.456F });
        AssertAllExist(vs);
        vs = new MultiValuedFloatFieldSource("floatMv", SortedNumericSelector.Type.MIN);
        AssertHits(new FunctionQuery(vs), new float[] { 0.11F, 0.01F });
        AssertAllExist(vs);
    }

    public virtual void TestIDF()
    {
        Similarity saved = searcher.GetSimilarity();
        try
        {
            searcher.SetSimilarity(new ClassicSimilarity());
            ValueSource vs = new IDFValueSource("bogus", "bogus", "text", new BytesRef("test"));
            AssertHits(new FunctionQuery(vs), new float[] { 1.0F, 1.0F });
            AssertAllExist(vs);
        }
        finally
        {
            searcher.SetSimilarity(saved);
        }
    }

    public virtual void TestIf()
    {
        ValueSource vs = new IfFunction(new BytesRefFieldSource("id"), new ConstValueSource(1.0F), new ConstValueSource(2.0F));
        AssertHits(new FunctionQuery(vs), new float[] { 1F, 1F });
        AssertAllExist(vs);
        // true just if a test value exists...
        vs = new IfFunction(new LiteralValueSource("false"), new ConstValueSource(1.0F), new ConstValueSource(2.0F));
        AssertHits(new FunctionQuery(vs), new float[] { 1F, 1F });
        AssertAllExist(vs);
        // false value if tests value does not exist
        vs = new IfFunction(BOGUS_FLOAT_VS, new ConstValueSource(1.0F), new ConstValueSource(2.0F)); // match
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        AssertAllExist(vs);
        // final value may still not exist
        vs = new IfFunction(new BytesRefFieldSource("id"), BOGUS_FLOAT_VS, new ConstValueSource(1.0F));
        AssertNoneExist(vs);
    }

    public virtual void TestInt()
    {
        ValueSource vs = new IntFieldSource("int");
        AssertHits(new FunctionQuery(vs), new float[] { 35F, 54F });
        AssertAllExist(vs);
        AssertNoneExist(BOGUS_INT_VS);
    }

    public virtual void TestIntMultiValued()
    {
        ValueSource vs = new MultiValuedIntFieldSource("intMv", SortedNumericSelector.Type.MAX);
        AssertHits(new FunctionQuery(vs), new float[] { 7F, 900F });
        AssertAllExist(vs);
        vs = new MultiValuedIntFieldSource("intMv", SortedNumericSelector.Type.MIN);
        AssertHits(new FunctionQuery(vs), new float[] { 1F, 3F });
        AssertAllExist(vs);
    }

    public virtual void TestJoinDocFreq()
    {
        AssertHits(new FunctionQuery(new JoinDocFreqValueSource("string", "text")), new float[] { 2F, 0F }); // TODO: what *should* the rules be for exist() ?
    }

    public virtual void TestLinearFloat()
    {
        ValueSource vs = new LinearFloatFunction(new ConstValueSource(2.0F), 3, 1);
        AssertHits(new FunctionQuery(vs), new float[] { 7F, 7F });
        AssertAllExist(vs);
        vs = new LinearFloatFunction(BOGUS_FLOAT_VS, 3, 1);
        AssertNoneExist(vs);
    }

    public virtual void TestLong()
    {
        ValueSource vs = new LongFieldSource("long");
        AssertHits(new FunctionQuery(vs), new float[] { 4343F, 1954F });
        AssertAllExist(vs);
        AssertNoneExist(BOGUS_LONG_VS);
    }

    public virtual void TestLongMultiValued()
    {
        ValueSource vs = new MultiValuedLongFieldSource("longMv", SortedNumericSelector.Type.MAX);
        AssertHits(new FunctionQuery(vs), new float[] { 7F, 900F });
        AssertAllExist(vs);
        vs = new MultiValuedLongFieldSource("longMv", SortedNumericSelector.Type.MIN);
        AssertHits(new FunctionQuery(vs), new float[] { 1F, 3F });
        AssertAllExist(vs);
    }

    public virtual void TestMaxDoc()
    {
        ValueSource vs = new MaxDocValueSource();
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        AssertAllExist(vs);
    }

    public virtual void TestMaxFloat()
    {
        ValueSource vs = new MaxFloatFunction(new ValueSource[] { new ConstValueSource(1F), new ConstValueSource(2F) });
        AssertAllExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        // as long as one value exists, then max exists
        vs = new MaxFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(2F) });
        AssertAllExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        vs = new MaxFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(2F), BOGUS_DOUBLE_VS });
        AssertAllExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        // if none exist, then max doesn't exist
        vs = new MaxFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, BOGUS_INT_VS, BOGUS_DOUBLE_VS });
        AssertNoneExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 0F, 0F });
        // if no values exist should return 0f even if value returned is non zero
        vs = new MaxFloatFunction(new ValueSource[] { new SumFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(42) }) });
        AssertNoneExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 0F, 0F });
    }

    public virtual void TestMinFloat()
    {
        ValueSource vs = new MinFloatFunction(new ValueSource[] { new ConstValueSource(1F), new ConstValueSource(2F) });
        AssertAllExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 1F, 1F });
        // as long as one value exists, then min exists
        vs = new MinFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(2F) });
        AssertAllExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        vs = new MinFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(2F), BOGUS_DOUBLE_VS });
        AssertAllExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        // if none exist, then min doesn't exist
        vs = new MinFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, BOGUS_INT_VS, BOGUS_DOUBLE_VS });
        AssertNoneExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 0F, 0F });
        // if no values exist should return 0f even if value returned is non zero
        vs = new MinFloatFunction(new ValueSource[] { new SumFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(42) }) });
        AssertNoneExist(vs);
        AssertHits(new FunctionQuery(vs), new float[] { 0F, 0F });
    }

    public virtual void TestNorm()
    {
        Similarity saved = searcher.GetSimilarity();
        try
        {
            // no norm field (so agnostic to indexed similarity)
            searcher.SetSimilarity(new ClassicSimilarity());
            ValueSource vs = new NormValueSource("byte");
            AssertHits(new FunctionQuery(vs), new float[] { 1F, 1F });
            // regardless of whether norms exist, value source exists == 0
            AssertAllExist(vs);
            vs = new NormValueSource("text");
            AssertAllExist(vs);
        }
        finally
        {
            searcher.SetSimilarity(saved);
        }
    }

    public virtual void TestNumDocs()
    {
        ValueSource vs = new NumDocsValueSource();
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        AssertAllExist(vs);
    }

    public virtual void TestPow()
    {
        ValueSource vs = new PowFloatFunction(new ConstValueSource(2F), new ConstValueSource(3F));
        AssertHits(new FunctionQuery(vs), new float[] { 8F, 8F });
        AssertAllExist(vs);
        vs = new PowFloatFunction(BOGUS_FLOAT_VS, new ConstValueSource(3F));
        AssertNoneExist(vs);
        vs = new PowFloatFunction(new ConstValueSource(3F), BOGUS_FLOAT_VS);
        AssertNoneExist(vs);
    }

    public virtual void TestProduct()
    {
        ValueSource vs = new ProductFloatFunction(new ValueSource[] { new ConstValueSource(2F), new ConstValueSource(3F) });
        AssertHits(new FunctionQuery(vs), new float[] { 6F, 6F });
        AssertAllExist(vs);
        vs = new ProductFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(3F) });
        AssertNoneExist(vs);
    }

    public virtual void TestQueryWrappedFuncWrappedQuery()
    {
        ValueSource vs = new QueryValueSource(new FunctionQuery(new ConstValueSource(2F)), 0F);
        AssertHits(new FunctionQuery(vs), new float[] { 2F, 2F });
        AssertAllExist(vs);
        vs = new QueryValueSource(new FunctionRangeQuery(new IntFieldSource("int"), int.MinValue, int.MaxValue, true, true), 0F);
        AssertHits(new FunctionQuery(vs), new float[] { 35F, 54F });
        AssertAllExist(vs);
    }

    public virtual void TestQuery()
    {
        Similarity saved = searcher.GetSimilarity();
        try
        {
            searcher.SetSimilarity(new ClassicSimilarity());
            ValueSource vs = new QueryValueSource(new TermQuery(new Term("string", "bar")), 42F);
            AssertHits(new FunctionQuery(vs), new float[] { 42F, 1.4054651F });
            // valuesource should exist only for things matching the term query
            // sanity check via quick & dirty wrapper around tf
            ValueSource expected = new AnonymousMultiFloatFunction(new ValueSource[] { new TFValueSource("bogus", "bogus", "string", new BytesRef("bar")) });
            AssertExists(expected, vs);
            // Query matches all docs, func exists for all docs
            vs = new QueryValueSource(new TermQuery(new Term("text", "test")), 0F);
            AssertAllExist(vs);
            // Query matches no docs, func exists for no docs
            vs = new QueryValueSource(new TermQuery(new Term("bogus", "does not exist")), 0F);
            AssertNoneExist(vs);
            // doc doesn't match the query, so default value should be returned
            vs = new QueryValueSource(MatchNoDocsQuery.INSTANCE, 5.0F);
            LeafReaderContext leaf = searcher.GetIndexReader().Leaves()[0];
            FunctionValues fv = vs.GetValues(ValueSource.NewContext(searcher), leaf);
            AssertEquals(5.0F, fv.ObjectVal(1));
            // test with def value but doc matches the query, so def value shouldn't be returned
            vs = new QueryValueSource(new TermQuery(new Term("text", "test")), 2F);
            fv = vs.GetValues(ValueSource.NewContext(searcher), leaf);
            AssertNotEquals(2F, fv.ObjectVal(1));
        }
        finally
        {
            searcher.SetSimilarity(saved);
        }
    }

    private sealed class AnonymousMultiFloatFunction : MultiFloatFunction
    {
        public AnonymousMultiFloatFunction(ValueSource[] sources) : base(sources)
        {
        }

        protected override string Name()
        {
            return "tf_based_exists";
        }

        protected override float Func(int doc, FunctionValues[] valsArr)
        {
            return valsArr[0].FloatVal(doc);
        }

        protected override bool Exists(int doc, FunctionValues[] valsArr)
        {
            // if tf > 0, then it should exist
            return 0 < Func(doc, valsArr);
        }
    }

    public virtual void TestRangeMap()
    {
        AssertHits(new FunctionQuery(new RangeMapFloatFunction(new FloatFieldSource("float"), 5, 6, 1, 0F)), new float[] { 1F, 0F });
        AssertHits(new FunctionQuery(new RangeMapFloatFunction(new FloatFieldSource("float"), 5, 6, new SumFloatFunction(new ValueSource[] { new ConstValueSource(1F), new ConstValueSource(2F) }), new ConstValueSource(11F))), new float[] { 3F, 11F }); // TODO: what *should* the rules be for exist() ?
    // ((source exists && source in range && target exists) OR (source not in range && default
    // exists)) ?
    }

    public virtual void TestReciprocal()
    {
        ValueSource vs = new ReciprocalFloatFunction(new ConstValueSource(2F), 3, 1, 4);
        AssertHits(new FunctionQuery(vs), new float[] { 0.1F, 0.1F });
        AssertAllExist(vs);
        vs = new ReciprocalFloatFunction(BOGUS_FLOAT_VS, 3, 1, 4);
        AssertNoneExist(vs);
    }

    public virtual void TestScale()
    {
        ValueSource vs = new ScaleFloatFunction(new IntFieldSource("int"), 0, 1);
        AssertHits(new FunctionQuery(vs), new float[] { 0.0F, 1.0F });
        AssertAllExist(vs);
        vs = new ScaleFloatFunction(BOGUS_INT_VS, 0, 1);
        AssertNoneExist(vs);
    }

    public virtual void TestSumFloat()
    {
        ValueSource vs = new SumFloatFunction(new ValueSource[] { new ConstValueSource(1F), new ConstValueSource(2F) });
        AssertHits(new FunctionQuery(vs), new float[] { 3F, 3F });
        AssertAllExist(vs);
        vs = new SumFloatFunction(new ValueSource[] { BOGUS_FLOAT_VS, new ConstValueSource(2F) });
        AssertNoneExist(vs);
    }

    public virtual void TestSumTotalTermFreq()
    {
        ValueSource vs = new SumTotalTermFreqValueSource("text");
        AssertHits(new FunctionQuery(vs), new float[] { 8F, 8F });
        AssertAllExist(vs);
    }

    public virtual void TestTermFreq()
    {
        ValueSource vs = new TermFreqValueSource("bogus", "bogus", "text", new BytesRef("test"));
        AssertHits(new FunctionQuery(vs), new float[] { 3F, 1F });
        AssertAllExist(vs);
        vs = new TermFreqValueSource("bogus", "bogus", "string", new BytesRef("bar"));
        AssertHits(new FunctionQuery(vs), new float[] { 0F, 1F });
        AssertAllExist(vs);
        // regardless of whether norms exist, value source exists == 0
        vs = new TermFreqValueSource("bogus", "bogus", "bogus", new BytesRef("bogus"));
        AssertHits(new FunctionQuery(vs), new float[] { 0F, 0F });
        AssertAllExist(vs);
    }

    public virtual void TestMultiBoolFunction()
    {
        // verify toString and description
        IList<ValueSource> valueSources = new List<ValueSource>(DummyArrays.AsList<ValueSource>(new ConstValueSource(4.1F), new ConstValueSource(1.2F), new DoubleFieldSource("some_double")));
        ValueSource vs = new AnonymousMultiBoolFunction(valueSources);
        AssertEquals("test(const(4.1),const(1.2),double(some_double))", vs.Description());
        LeafReaderContext leaf = searcher.GetIndexReader().Leaves()[0];
        FunctionValues fv = vs.GetValues(ValueSource.NewContext(searcher), leaf);
        // doesn't matter what is the docId, verify toString
        AssertEquals("test(const(4.1),const(1.2),double(some_double)=0.0)", fv.ToString(1));
    }

    private sealed class AnonymousMultiBoolFunction : MultiBoolFunction
    {
        public AnonymousMultiBoolFunction(IList<ValueSource> sources) : base(sources)
        {
        }

        protected override string Name()
        {
            return "test";
        }

        protected override bool Func(int doc, FunctionValues[] vals)
        {
            return false;
        }
    }

    public virtual void TestTF()
    {
        Similarity saved = searcher.GetSimilarity();
        try
        {
            // no norm field (so agnostic to indexed similarity)
            searcher.SetSimilarity(new ClassicSimilarity());
            ValueSource vs = new TFValueSource("bogus", "bogus", "text", new BytesRef("test"));
            AssertHits(new FunctionQuery(vs), new float[] { (float)(Math.Sqrt(3D)), (float)(Math.Sqrt(1D)) });
            AssertAllExist(vs);
            vs = new TFValueSource("bogus", "bogus", "string", new BytesRef("bar"));
            AssertHits(new FunctionQuery(vs), new float[] { 0F, 1F });
            AssertAllExist(vs);
            // regardless of whether norms exist, value source exists == 0
            vs = new TFValueSource("bogus", "bogus", "bogus", new BytesRef("bogus"));
            AssertHits(new FunctionQuery(vs), new float[] { 0F, 0F });
            AssertAllExist(vs);
        }
        finally
        {
            searcher.SetSimilarity(saved);
        }
    }

    public virtual void TestTotalTermFreq()
    {
        ValueSource vs = new TotalTermFreqValueSource("bogus", "bogus", "text", new BytesRef("test"));
        AssertHits(new FunctionQuery(vs), new float[] { 4F, 4F });
        AssertAllExist(vs);
    }

    public virtual void TestMultiFunctionHelperEquivalence()
    {
        // the 2 arg versions of these methods should return the exact same results as
        // the multi arg versions with a 2 element array
        // actual doc / index is not relevant for this test
        LeafReaderContext leaf = searcher.GetIndexReader().Leaves()[0];
        Dictionary<object, object> context = ValueSource.NewContext(searcher);
        ALL_EXIST_VS.CreateWeight(context, searcher);
        NONE_EXIST_VS.CreateWeight(context, searcher);
        FunctionValues ALL = ALL_EXIST_VS.GetValues(context, leaf);
        FunctionValues NONE = NONE_EXIST_VS.GetValues(context, leaf);
        // quick sanity checks of explicit results
        AssertTrue(MultiFunction.AllExists(1, ALL, ALL));
        AssertTrue(MultiFunction.AllExists(1, new FunctionValues[] { ALL, ALL }));
        AssertTrue(MultiFunction.AnyExists(1, ALL, NONE));
        AssertTrue(MultiFunction.AnyExists(1, new FunctionValues[] { ALL, NONE }));
        //
        AssertFalse(MultiFunction.AllExists(1, ALL, NONE));
        AssertFalse(MultiFunction.AllExists(1, new FunctionValues[] { ALL, NONE }));
        AssertFalse(MultiFunction.AnyExists(1, NONE, NONE));
        AssertFalse(MultiFunction.AnyExists(1, new FunctionValues[] { NONE, NONE }));
        // iterate all permutations and verify equivalence
        foreach (FunctionValues firstArg in new FunctionValues[]
        {
            ALL,
            NONE
        }

        )
        {
            foreach (FunctionValues secondArg in new FunctionValues[]
            {
                ALL,
                NONE
            }

            )
            {
                AssertEquals("allExists(" + firstArg + "," + secondArg + ")", MultiFunction.AllExists(1, firstArg, secondArg), MultiFunction.AllExists(1, new FunctionValues[] { firstArg, secondArg }));
                AssertEquals("anyExists(" + firstArg + "," + secondArg + ")", MultiFunction.AnyExists(1, firstArg, secondArg), MultiFunction.AnyExists(1, new FunctionValues[] { firstArg, secondArg }));
                // future proof against possibility of someone "optimizing" the array method
                // if .length==2 ... redundant third arg should give same results as well...
                AssertEquals("allExists(" + firstArg + "," + secondArg + "," + secondArg + ")", MultiFunction.AllExists(1, firstArg, secondArg), MultiFunction.AllExists(1, new FunctionValues[] { firstArg, secondArg, secondArg }));
                AssertEquals("anyExists(" + firstArg + "," + secondArg + "," + secondArg + ")", MultiFunction.AnyExists(1, firstArg, secondArg), MultiFunction.AnyExists(1, new FunctionValues[] { firstArg, secondArg, secondArg }));
            }
        }
    }

    public virtual void TestReWrappingAsDoubleValues()
    {
        ValueSource original = new DoubleFieldSource("double");
        AssertSame(original, ValueSource.FromDoubleValuesSource(original.AsDoubleValuesSource()));
    }

    public virtual void TestUnWrappingDoubleValues()
    {
        DoubleValuesSource original = DoubleValuesSource.FromDoubleField("double");
        AssertSame(original, ValueSource.FromDoubleValuesSource(original).AsDoubleValuesSource());
    }

    public virtual void TestWrappingAsDoubleValues()
    {
        FunctionScoreQuery q = FunctionScoreQuery.BoostByValue(new AssertScoreComputedOnceQuery(new TermQuery(new Term("text", "test"))), new DoubleFieldSource("double").AsDoubleValuesSource());
        var topFieldDocs = searcher.Search(q, 1);
        AssertTrue(topFieldDocs.scoreDocs.Length > 0);
        // assert that the query has not cached a reference to the IndexSearcher
        FunctionScoreQuery.MultiplicativeBoostValuesSource source1 = (FunctionScoreQuery.MultiplicativeBoostValuesSource)(q.GetSource());
        ValueSource.WrappedDoubleValuesSource source2 = (ValueSource.WrappedDoubleValuesSource)(source1.boost);
        AssertNull(source2.searcher);
    }

    internal class AssertScoreComputedOnceQuery : Query
    {
        private readonly Query @in;
        public AssertScoreComputedOnceQuery(Query query)
        {
            @in = query;
        }

        public override string ToString(string field)
        {
            return @in.ToString(field);
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousFilterWeight(@in.CreateWeight(searcher, scoreMode, boost));
        }

        private sealed class AnonymousFilterScorer : FilterScorer
        {
            internal int lastDocId = -1;

            public AnonymousFilterScorer(Scorer @in) : base(@in)
            {
            }

            public override float Score()
            {
                AssertTrue("shouldn't re-compute score", lastDocId != DocID());
                this.lastDocId = DocID();
                return @in.Score();
            }

            public override float GetMaxScore(int upTo)
            {
                return @in.GetMaxScore(upTo);
            }
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public AnonymousFilterWeight(Weight weight) : base(weight)
            {
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var subScorer = @in.Scorer(context);
                if (subScorer == null)
                {
                    return null;
                }

                var scorer = new AnonymousFilterScorer(subScorer);
                return new DefaultScorerSupplier(scorer);
            }
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            var rewrite = @in.Rewrite(indexSearcher);
            return rewrite == @in ? this : new AssertScoreComputedOnceQuery(rewrite);
        }

        public override void Visit(QueryVisitor visitor)
        {
            @in.Visit(visitor);
        }

        public override bool Equals(object obj)
        {
            throw new NotSupportedException();
        }

        public override int GetHashCode()
        {
            return @in.GetHashCode();
        }
    }

    /// <summary>
    /// Tests "scorer" key-value inside the Map context to ValueSource
    /// </summary>
    public virtual void TestScorerContext()
    {
        var plainQ = new TermQuery(new Term("text", "test"));
        float origScore = searcher.Search(plainQ, 1).scoreDocs[0].score;
        // boosts the score by the value source (which is the score), thus score^2
        var scoreSquaredQ = FunctionScoreQuery.BoostByValue(plainQ, new ScoreValueSource().AsDoubleValuesSource());
        var topFieldDocs = searcher.Search(scoreSquaredQ, 1);
        AssertTrue(topFieldDocs.scoreDocs.Length > 0);
        AssertEquals(origScore * origScore, topFieldDocs.scoreDocs[0].score, 0.00001);
    }

    internal class ScoreValueSource : ValueSource
    {
        public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
        {
            var scorer = (Scorable)(context["scorer"]);
            AssertNotNull(scorer);
            return new AnonymousFloatDocValues(this, scorer);
        }

        private sealed class AnonymousFloatDocValues : FloatDocValues
        {
            public override float FloatVal(int doc)
            {
                return scorer.Score();
            }

            private readonly Lucene.Queries.Function.ValueSource vs;
            private readonly Scorable scorer;
            public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, Scorable scorer) : base(vs)
            {
                this.scorer = scorer;
            }
        }

        public override bool Equals(object o)
        {
            // just for a test
            return this == o;
        }

        public override int GetHashCode()
        {
            // just for a test
            return 0;
        }

        public override string Description()
        {
            return "score";
        }
    }

    public virtual void TestBuildingFromDoubleValues()
    {
        DoubleValuesSource dvs = ValueSource.FromDoubleValuesSource(DoubleValuesSource.FromDoubleField("double")).AsDoubleValuesSource();
        AssertHits(new FunctionQuery(ValueSource.FromDoubleValuesSource(dvs)), new float[] { 3.63F, 5.65F });
    }

    public virtual void TestFromDoubleValuesSortWithScore()
    {
        // Create a query that matches all documents
        var query = new TermQuery(new Term("text", "test"));
        // Get the original scores
        TopDocs originalDocs = searcher.Search(query, documents.Count);
        ScoreDoc[] originalScoreDocs = originalDocs.scoreDocs;
        // Use a DoubleValuesSource that references the score and convert it to a ValueSource
        ValueSource scoreSource = ValueSource.FromDoubleValuesSource(DoubleValuesSource.SCORES);
        // true for reverse (descending)
        SortField sortField = scoreSource.GetSortField(true);
        Sort sort = new Sort(sortField);
        // Search with the sort.
        //   note: used to fail with an assertion before fromDoubleValuesSource's impl was improved
        TopDocs sortedDocs = searcher.Search(query, documents.Count, sort);
        ScoreDoc[] sortedScoreDocs = sortedDocs.scoreDocs;
        // Verify we got the same docs in-order but don't check the scores
        AssertEquals(originalScoreDocs.Length, sortedScoreDocs.Length);
        for (int i = 0; i < originalScoreDocs.Length; i++)
        {
            AssertEquals(originalScoreDocs[i].doc, sortedScoreDocs[i].doc);
        }
    }

    /// <summary>
    /// Asserts that for every doc, the {@link FunctionValues#exists} value from the {@link
    /// ValueSource} is <b>true</b>.
    /// </summary>
    internal virtual void AssertAllExist(ValueSource vs)
    {
        AssertExists(ALL_EXIST_VS, vs);
    }

    /// <summary>
    /// Asserts that for every doc, the {@link FunctionValues#exists} value from the {@link
    /// ValueSource} is <b>false</b>.
    /// </summary>
    internal virtual void AssertNoneExist(ValueSource vs)
    {
        AssertExists(NONE_EXIST_VS, vs);
    }

    /// <summary>
    /// Asserts that for every doc, the {@link FunctionValues#exists} value from the <code>actual
    /// </code> {@link ValueSource} matches the {@link FunctionValues#exists} value from the <code>
    /// expected</code> {@link ValueSource}
    /// </summary>
    internal virtual void AssertExists(ValueSource expected, ValueSource actual)
    {
        Dictionary<object, object> context = ValueSource.NewContext(searcher);
        try
        {
            expected.CreateWeight(context, searcher);
            actual.CreateWeight(context, searcher);
            foreach (Lucene.Index.LeafReaderContext leaf in searcher.GetIndexReader().Leaves())
            {
                FunctionValues expectedVals = expected.GetValues(context, leaf);
                FunctionValues actualVals = actual.GetValues(context, leaf);
                string msg = expected.ToString() + " ?= " + actual.ToString() + " -> ";
                for (int i = 0; i < leaf.Reader().MaxDoc(); ++i)
                {
                    AssertEquals(msg + i, expectedVals.Exists(i), actualVals.Exists(i));
                }
            }
        }
        catch (System.IO.IOException e)
        {
            throw new Exception(actual.ToString(), e);
        }
    }

    internal virtual void AssertHits(Query q, float[] scores)
    {
        ScoreDoc[] expected = new ScoreDoc[scores.Length];
        int[] expectedDocs = new int[scores.Length];
        for (int i = 0; i < expected.Length; i++)
        {
            expectedDocs[i] = i;
            expected[i] = new ScoreDoc(i, scores[i]);
        }

        TopDocs docs = searcher.Search(q, documents.Count, new Sort(new SortField("id", SortField.Type.STRING)), true);
        CheckHits.DoCheckHits(Random(), q, "", searcher, expectedDocs);
        CheckHits.CheckHitsQuery(q, expected, docs.scoreDocs, expectedDocs);
        CheckHits.CheckExplanations(q, "", searcher);
    }

    /// <summary>
    /// Simple test value source that implements {@link FunctionValues#exists} as a constant
    /// </summary>
    /// <remarks>
    /// @see#ALL_EXIST_VS
    /// @see#NONE_EXIST_VS
    /// </remarks>
    private sealed class ExistsValueSource : ValueSource
    {
        internal readonly bool expected;
        internal readonly int value;
        public ExistsValueSource(bool expected)
        {
            this.expected = expected;
            this.value = expected ? 1 : 0;
        }

        public override bool Equals(object o)
        {
            return o == this;
        }

        public override int GetHashCode()
        {
            return value;
        }

        public override string Description()
        {
            return expected ? "ALL_EXIST" : "NONE_EXIST";
        }

        public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
        {
            return new AnonymousFloatDocValues1(this, this);
        }

        private sealed class AnonymousFloatDocValues1 : FloatDocValues
        {
            public override float FloatVal(int doc)
            {
                return (float)(this.pclass.value);
            }

            public override bool Exists(int doc)
            {
                return this.pclass.expected;
            }

            private readonly Lucene.Queries.Function.ValueSource vs;
            private readonly ExistsValueSource pclass;
            public AnonymousFloatDocValues1(Lucene.Queries.Function.ValueSource vs, ExistsValueSource pclass) : base(vs)
            {
                this.pclass = pclass;
            }
        }
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeExistsValueSource</remarks>
    private static readonly ValueSource ALL_EXIST_VS = new ExistsValueSource(true);
    /// <summary>
    /// </summary>
    /// <remarks>@seeExistsValueSource</remarks>
    private static readonly ValueSource NONE_EXIST_VS = new ExistsValueSource(false);
}