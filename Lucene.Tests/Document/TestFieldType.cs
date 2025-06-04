using Lucene.Index;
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
using System.Reflection;

namespace Lucene.Document;
public class TestFieldType : LuceneTestCase
{
    public virtual void TestEquals()
    {
        FieldType ft = new FieldType();
        AssertEquals(ft, ft);
        AssertFalse(ft.Equals(null));
        FieldType ft2 = new FieldType();
        AssertEquals(ft, ft2);
        AssertEquals(ft.GetHashCode(), ft2.GetHashCode());
        FieldType ft3 = new FieldType();
        ft3.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        AssertFalse(ft3.Equals(ft));
        FieldType ft4 = new FieldType();
        ft4.SetDocValuesType(DocValuesType.BINARY);
        AssertFalse(ft4.Equals(ft));
        FieldType ft5 = new FieldType();
        ft5.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        AssertFalse(ft5.Equals(ft));
        FieldType ft6 = new FieldType();
        ft6.SetStored(true);
        AssertFalse(ft6.Equals(ft));
        FieldType ft7 = new FieldType();
        ft7.SetOmitNorms(true);
        AssertFalse(ft7.Equals(ft));
        FieldType ft10 = new FieldType();
        ft10.SetStoreTermVectors(true);
        AssertFalse(ft10.Equals(ft));
        FieldType ft11 = new FieldType();
        ft11.SetDimensions(1, 4);
        AssertFalse(ft11.Equals(ft));
    }

    public virtual void TestPointsToString()
    {
        FieldType ft = new FieldType();
        ft.SetDimensions(1, sizeof(int));
        AssertEquals("pointDimensionCount=1,pointIndexDimensionCount=1,pointNumBytes=4", ft.ToString());
    }

    /// <summary>
    /// FieldType's attribute map should not be modifiable/add after freeze
    /// </summary>
    public virtual void TestAttributeMapFrozen()
    {
        FieldType ft = new FieldType();
        ft.PutAttribute("dummy", "d");
        ft.Freeze();
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => ft.PutAttribute("dummy", "a")));
    }

    /// <summary>
    /// FieldType's attribute map can be changed if not frozen
    /// </summary>
    public virtual void TestAttributeMapNotFrozen()
    {
        FieldType ft = new FieldType();
        ft.PutAttribute("dummy", "d");
        ft.PutAttribute("dummy", "a");
        AssertEquals(ft.GetAttributes().Count, 1);
        AssertEquals(ft.GetAttributes()["dummy"], "a");
    }

    private static object RandomValue(Type clazz)
    {
        if (clazz.IsEnum)
        {
            return RandomPicks.RandomFrom(Random(), Enum.GetValues(clazz).Cast<object>().ToArray());
        }
        else if (clazz == typeof(bool))
        {
            return Random().NextBoolean();
        }
        else if (clazz == typeof(int))
        {
            return 1 + Random().NextInt(100);
        }

        throw new InvalidOperationException("Don't know how to generate a " + clazz);
    }

    private static FieldType RandomFieldType()
    {
        // setDimensions handled special as values must be in-bounds.
        MethodInfo setDimensionsMethodA = typeof(FieldType).GetMethod("SetDimensions", typeof(int), typeof(int));
        MethodInfo setDimensionsMethodB = typeof(FieldType).GetMethod("SetDimensions", typeof(int), typeof(int), typeof(int));
        FieldType ft = new FieldType();
        foreach (MethodInfo method in typeof(FieldType).GetMethods())
        {
            if (method.Name.StartsWith("Set"))
            {
                Type[] parameterTypes = method.GetParameters().Select(p=>p.ParameterType).ToArray();
                object[] args = new object[parameterTypes.Length];
                if (method.Equals(setDimensionsMethodA))
                {
                    args[0] = 1 + Random().NextInt(PointValues.MAX_INDEX_DIMENSIONS);
                    args[1] = 1 + Random().NextInt(PointValues.MAX_NUM_BYTES);
                }
                else if (method.Equals(setDimensionsMethodB))
                {
                    args[0] = 1 + Random().NextInt(PointValues.MAX_DIMENSIONS);
                    args[1] = 1 + Math.Min((int)(args[0]) - 1, Random().NextInt(PointValues.MAX_INDEX_DIMENSIONS));
                    args[2] = 1 + Random().NextInt(PointValues.MAX_NUM_BYTES);
                }
                else
                {
                    for (int i = 0; i < args.Length; ++i)
                    {
                        args[i] = RandomValue(parameterTypes[i]);
                    }
                }

                method.Invoke(ft, args);
            }
        }

        return ft;
    }

    public virtual void TestCopyConstructor()
    {
        int iters = 10;
        for (int iter = 0; iter < iters; ++iter)
        {
            FieldType ft = RandomFieldType();
            FieldType ft2 = new FieldType(ft);
            AssertEquals(ft, ft2);
        }
    }
}