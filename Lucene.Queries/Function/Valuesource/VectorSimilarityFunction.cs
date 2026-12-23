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
using System.Globalization;

namespace Lucene.Queries.Function.Valuesource;
public abstract class VectorSimilarityFunction : ValueSource
{
    protected readonly Lucene.Index.VectorSimilarityFunction similarityFunction;
    protected readonly ValueSource vector1;
    protected readonly ValueSource vector2;
    public VectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction similarityFunction, ValueSource vector1, ValueSource vector2)
    {
        this.similarityFunction = similarityFunction;
        this.vector1 = vector1;
        this.vector2 = vector2;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues vector1Vals = vector1.GetValues(context, readerContext);
        FunctionValues vector2Vals = vector2.GetValues(context, readerContext);
        return new AnonymousFunctionValues(this, vector1Vals, vector2Vals);
    }

    private sealed class AnonymousFunctionValues : FunctionValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.Func(doc, vector1Vals, vector2Vals);
        }

        public override double DoubleVal(int doc)
        {
            return FloatVal(doc);
        }

        public override string StrVal(int doc)
        {
            return Convert.ToString(FloatVal(doc), CultureInfo.InvariantCulture);
        }

        public override bool Exists(int doc)
        {
            return MultiFunction.AllExists(doc, vector1Vals, vector2Vals);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description() + " = " + StrVal(doc);
        }

        private readonly VectorSimilarityFunction pclass;
        private readonly FunctionValues vector1Vals;
        private readonly FunctionValues vector2Vals;
        public AnonymousFunctionValues(VectorSimilarityFunction pclass, FunctionValues vector1Vals, FunctionValues vector2Vals)
        {
            this.pclass = pclass;
            this.vector1Vals = vector1Vals;
            this.vector2Vals = vector2Vals;
        }
    }

    protected abstract float Func(int doc, FunctionValues f1, FunctionValues f2);
    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        return Objects.Equals(vector1, ((VectorSimilarityFunction)(o)).vector1) && Objects.Equals(vector2, ((VectorSimilarityFunction)(o)).vector2);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(similarityFunction.GetHashCode(), vector1?.GetHashCode() ?? 0, vector2?.GetHashCode() ?? 0);
    }

    public override string Description()
    {
        return similarityFunction.Name() + "(" + vector1.Description() + ", " + vector2.Description() + ")";
    }
}