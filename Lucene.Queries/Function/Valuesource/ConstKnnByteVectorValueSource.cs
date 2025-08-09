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
public class ConstKnnByteVectorValueSource : ValueSource
{
    private readonly byte[] vector;
    public ConstKnnByteVectorValueSource(byte[] constVector)
    {
        this.vector = Objects.RequireNonNull(constVector, "constVector");
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousFunctionValues(this);
    }

    private sealed class AnonymousFunctionValues : FunctionValues
    {
        public override byte[] ByteVectorVal(int doc)
        {
            return this.pclass.vector;
        }

        public override string StrVal(int doc)
        {
            return DummyArrays.ToString(this.pclass.vector);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description() + '=' + StrVal(doc);
        }

        private readonly ConstKnnByteVectorValueSource pclass;
        public AnonymousFunctionValues(ConstKnnByteVectorValueSource pclass)
        {
            this.pclass = pclass;
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        ConstKnnByteVectorValueSource other = (ConstKnnByteVectorValueSource)(o);
        return DummyArrays.Equals(vector, other.vector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), DummyArrays.GetHashCode(vector));
    }

    public override string Description()
    {
        return "ConstKnnByteVectorValueSource(" + DummyArrays.ToString(vector) + ')';
    }
}