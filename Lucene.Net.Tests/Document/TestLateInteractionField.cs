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

namespace Lucene.Document;
public class TestLateInteractionField : LuceneTestCase
{
    public virtual void TestEncodeDecode()
    {
        float[][] value = new float[Random().NextInt(3, 12)][];
        int dim = 128;
        for (int i = 0; i < value.Length; i++)
        {
            value[i] = TestVectorUtil.RandomVector(dim);
        }

        LateInteractionField field = new LateInteractionField("test", value);
        BytesRef encoded = LateInteractionField.Encode(value);
        float[][] decoded = LateInteractionField.Decode(encoded);
        AssertEqualArrays(value, decoded);
        AssertEqualArrays(value, field.GetValue());
    }

    public virtual void TestSetterGetter()
    {
        int dim = 128;
        float[][] value = new float[Random().NextInt(3, 12)][];
        for (int i = 0; i < value.Length; i++)
        {
            value[i] = TestVectorUtil.RandomVector(dim);
        }

        LateInteractionField field = new LateInteractionField("test", value);
        float[][] value2 = new float[Random().NextInt(3, 12)][];
        for (int i = 0; i < value2.Length; i++)
        {
            value2[i] = TestVectorUtil.RandomVector(dim);
        }

        AssertEqualArrays(field.GetValue(), value);
        field.SetValue(value2);
        AssertEqualArrays(field.GetValue(), value2);
    }

    public virtual void TestInputValidation()
    {
        ExpectThrows(typeof(ArgumentException), (() => LateInteractionField.Encode(null)));
        ExpectThrows(typeof(ArgumentException), (() => new LateInteractionField("test", null)));
        ExpectThrows(typeof(ArgumentException), (() => LateInteractionField.Encode(new float[0][])));
        ExpectThrows(typeof(ArgumentException), (() => LateInteractionField.Encode(new float[3][])));
        float[][] emptyTokens = new float[1][];
        emptyTokens[0] = new float[0];
        ExpectThrows(typeof(ArgumentException), (() => LateInteractionField.Encode(emptyTokens)));
        int dim = 128;
        int numVectors = Random().NextInt(3, 12);
        float[][] value = new float[numVectors][];
        for (int i = 0; i < numVectors - 1; i++)
        {
            if (Random().NextBoolean())
            {
                value[i] = TestVectorUtil.RandomVector(dim);
            }
            else
            {
                value[i] = TestVectorUtil.RandomVector(dim + 1);
            }
        }

        value[numVectors - 1] = TestVectorUtil.RandomVector(dim + 2);
        ExpectThrows(typeof(ArgumentException), (() => LateInteractionField.Encode(value)));
    }

    private void AssertEqualArrays(float[][] a, float[][] b)
    {
        AssertEquals(a.Length, b.Length);
        for (int i = 0; i < a.Length; i++)
        {
            AssertEquals(a[i].Length, b[i].Length);
            for (int j = 0; j < a[i].Length; j++)
            {
                AssertEquals(a[i][j], b[i][j], 1E-5F);
            }
        }
    }
}