using static Lucene.Tests.Util.RamUsageTester;
using static Lucene.Util.RamUsageEstimator;
using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Util;
public class TestRamUsageEstimator : LuceneTestCase
{
    internal static readonly string[] strings = new string[]
    {
        "test string",
        "hollow",
        "catchmaster"
    };
    public virtual void TestSanity()
    {
        AssertTrue(RamUsed("test string") > ShallowSizeOfInstance(typeof(string)));
        Holder holder = new Holder();
        holder.holder = new Holder("string2", 5000L);
        AssertTrue(RamUsed(holder) > ShallowSizeOfInstance(typeof(Holder)));
        AssertTrue(RamUsed(holder) > RamUsed(holder.holder));
        AssertTrue(ShallowSizeOfInstance(typeof(HolderSubclass)) >= ShallowSizeOfInstance(typeof(Holder)));
        AssertTrue(ShallowSizeOfInstance(typeof(Holder)) == ShallowSizeOfInstance(typeof(HolderSubclass2)));
        AssertTrue(RamUsed(strings) > ShallowSizeOf(strings));
    }

    public virtual void TestStaticOverloads()
    {
        Random rnd = Random();
        {
            byte[] array = new byte[rnd.NextInt(1024)];
            AssertEquals(SizeOf(array), RamUsed(array));
            AssertEquals(ShallowSizeOf(array), RamUsed(array));
        }

        {
            bool[] array = new bool[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }

        {
            char[] array = new char[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }

        {
            short[] array = new short[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }

        {
            int[] array = new int[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }

        {
            float[] array = new float[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }

        {
            long[] array = new long[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }

        {
            double[] array = new double[rnd.NextInt(1024)];
            AssertEquals(RamUsed(array), SizeOf(array));
            AssertEquals(RamUsed(array), ShallowSizeOf(array));
        }
    }

    public virtual void TestStrings()
    {
        long actual = RamUsed(strings);
        long estimated = SizeOf(strings);
        AssertEquals(actual, estimated);
    }

    public virtual void TestBoxedPrimitives()
    {
        foreach (object value in new object[] { true, (byte)1, 'c', (short)1, 1, 1.0F, 1L, 1.0D })
        {
            AssertEquals(value.GetType().GetName(), RamUsed(value), RamUsageEstimator.SizeOfObject(value));
        }
    }

    public virtual void TestBytesRefHash()
    {
        BytesRefHash bytes = new BytesRefHash();
        for (int i = 0; i < 100; i++)
        {
            bytes.Add(new BytesRef("foo bar " + i));
            bytes.Add(new BytesRef("baz bam " + i));
        }

        long actual = RamUsed(bytes);
        long estimated = SizeOf(bytes);
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * 0.1);
    }

    public virtual void TestMap()
    {
        Dictionary<string, object> map = new Dictionary<string, object>();
        map.Put("primitive", 1234L);
        map.Put("string", "string");
        for (int i = 0; i < 100; i++)
        {
            map.Put("complex " + i, new Term("foo " + i, "bar " + i));
        }

        double errorFactor = COMPRESSED_REFS_ENABLED ? 0.2 : 0.3;
        long actual = RamUsed(map);
        long estimated = RamUsageEstimator.SizeOfObject(map);
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * errorFactor);
        // test recursion
        map.Put("self", map);
        actual = RamUsed(map);
        estimated = RamUsageEstimator.SizeOfObject(map);
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * errorFactor);
    }

    public virtual void TestAccountable()
    {
        AssertEquals(0L, RamUsageEstimator.SizeOf((Accountable)null));
        AssertEquals(1L, RamUsageEstimator.SizeOf(new DummyAccountable()));
    }

    public virtual void TestCollection()
    {
        IList<object> list = new List<object>();
        list.Add(1234L);
        list.Add("string");
        for (int i = 0; i < 100; i++)
        {
            list.Add(new Term("foo " + i, "term " + i));
        }

        long actual = RamUsed(list);
        long estimated = RamUsageEstimator.SizeOfObject(list);
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * 0.1);
        // test recursion
        list.Add(list);
        actual = RamUsed(list);
        estimated = RamUsageEstimator.SizeOfObject(list);
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * 0.1);
    }

    public virtual void TestQuery()
    {
        DisjunctionMaxQuery dismax = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term("foo1", "bar1")), new TermQuery(new Term("baz1", "bam1"))), 1.0F);
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo2", "bar2")), BooleanClause.Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("foo3", "baz3")).Build(), BooleanClause.Occur.MUST_NOT).Add(dismax, BooleanClause.Occur.MUST).Build();
        long actual = RamUsed(bq);
        long estimated = RamUsageEstimator.SizeOfObject(bq);
        // sizeOfObject uses much lower default size estimate than we normally use
        // but the query-specific default is so large that the comparison becomes meaningless.
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * 0.5);
    }

    public virtual void TestReferenceSize()
    {
        AssertTrue(NUM_BYTES_OBJECT_REF == 4 || NUM_BYTES_OBJECT_REF == 8);
        if (Constants.JRE_IS_64BIT)
        {
            AssertEquals("For 64 bit JVMs, reference size must be 8, unless compressed references are enabled", COMPRESSED_REFS_ENABLED ? 4 : 8, NUM_BYTES_OBJECT_REF);
        }
        else
        {
            AssertEquals("For 32bit JVMs, reference size must always be 4", 4, NUM_BYTES_OBJECT_REF);
            AssertFalse("For 32bit JVMs, compressed references can never be enabled", COMPRESSED_REFS_ENABLED);
        }
    }

    public virtual void TestHotspotBean()
    {
        AssumeTrue("testHotspotBean only works on 64bit JVMs.", Constants.JRE_IS_64BIT);
        //AssumeTrue("testHotspotBean only works on Hotspot (OpenJDK, Oracle) virtual machines.", Optional.OfNullable(ManagementFactory.GetCompilationMXBean()).Map(CompilationMXBean.GetName()).OrElse("Unknown").StartsWith("HotSpot"));
        AssertTrue("We should have been able to detect Hotspot's internal settings from the management bean.", JVM_IS_HOTSPOT_64BIT);
    }

    /// <summary>
    /// Helper to print out current settings for debugging {@code -Dtests.verbose=true}
    /// </summary>
    public virtual void TestPrintValues()
    {
        AssumeTrue("Specify -Dtests.verbose=true to print constants of RamUsageEstimator.", VERBOSE);
        DummySystem.@out.Println("JVM_IS_HOTSPOT_64BIT = " + JVM_IS_HOTSPOT_64BIT);
        DummySystem.@out.Println("COMPRESSED_REFS_ENABLED = " + COMPRESSED_REFS_ENABLED);
        DummySystem.@out.Println("NUM_BYTES_OBJECT_ALIGNMENT = " + NUM_BYTES_OBJECT_ALIGNMENT);
        DummySystem.@out.Println("NUM_BYTES_OBJECT_REF = " + NUM_BYTES_OBJECT_REF);
        DummySystem.@out.Println("NUM_BYTES_OBJECT_HEADER = " + NUM_BYTES_OBJECT_HEADER);
        DummySystem.@out.Println("NUM_BYTES_ARRAY_HEADER = " + NUM_BYTES_ARRAY_HEADER);
        DummySystem.@out.Println("LONG_SIZE = " + LONG_SIZE);
    }

    private class Holder
    {
        internal long field1 = 5000L;
        internal string name = "name";
        internal Holder holder;
        internal long field2, field3, field4;
        internal Holder()
        {
        }

        internal Holder(string name, long field1)
        {
            this.name = name;
            this.field1 = field1;
        }
    }

    private class HolderSubclass : Holder
    {
        internal byte foo;
        internal int bar;
    }

    private class HolderSubclass2 : Holder
    {
    }

    private class DummyAccountable : Accountable
    {
        public virtual long RamBytesUsed()
        {
            return 1L;
        }
    }
}