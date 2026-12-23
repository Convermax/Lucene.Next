using Lucene.Index;
using Lucene.Queries.Function;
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

namespace Lucene.Queries.Function.Valuesource;
/// <summary>
/// <code>Float16VectorSimilarityFunction</code> returns a similarity function between two knn
/// vectors with float16 elements.
/// </summary>
public class Float16VectorSimilarityFunction : VectorSimilarityFunction
{
    public Float16VectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction similarityFunction, ValueSource vector1, ValueSource vector2) : base(similarityFunction, vector1, vector2)
    {
    }

    protected override float Func(int doc, FunctionValues f1, FunctionValues f2)
    {
        var v1 = f1.Float16VectorVal(doc);
        var v2 = f2.Float16VectorVal(doc);

        if (v1 == null || v2 == null)
        {
            return 0.0F;
        }

        if (Asserts.Enabled && !(v1.Length == v2.Length))
            throw new InvalidOperationException("Vectors must have the same length");
        return similarityFunction.Compare(v1, v2);
    }
}
