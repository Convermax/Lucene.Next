using Lucene.Queries.Function;
using Lucene.Index;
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
/// Function that returns a constant float16 vector value for every document.
/// </summary>
public class ConstKnnFloat16ValueSource : ValueSource
{
    private readonly short[] vector;

    public ConstKnnFloat16ValueSource(short[] constVector)
    {
        this.vector = Objects.RequireNonNull(constVector, "constVector");
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousFunctionValues(this);
    }

    private sealed class AnonymousFunctionValues(ConstKnnFloat16ValueSource pclass) : FunctionValues
    {
        public override short[] Float16VectorVal(int doc)
        {
            return pclass.vector;
        }

        public override string StrVal(int doc)
        {
            return DummyArrays.ToString(pclass.vector);
        }

        public override string ToString(int doc)
        {
            return pclass.Description() + '=' + StrVal(doc);
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        ConstKnnFloat16ValueSource other = (ConstKnnFloat16ValueSource)o;
        return DummyArrays.Equals(vector, other.vector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), DummyArrays.GetHashCode(vector));
    }

    public override string Description()
    {
        return "ConstKnnFloat16ValueSource(" + DummyArrays.ToString(vector) + ')';
    }
}
