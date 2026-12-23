using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Search;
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
public class FloatKnnVectorFieldSource : ValueSource
{
    private readonly string fieldName;
    public FloatKnnVectorFieldSource(string fieldName)
    {
        this.fieldName = fieldName;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        LeafReader reader = readerContext.Reader();
        FloatVectorValues vectorValues = reader.GetFloatVectorValues(fieldName);
        if (vectorValues == null)
        {
            VectorFieldFunction.CheckField(reader, fieldName, VectorEncoding.FLOAT32);
            return new AnonymousVectorFieldFunction(this);
        }

        return new AnonymousVectorFieldFunction1(this, vectorValues);
    }

    private sealed class AnonymousVectorFieldFunction : VectorFieldFunction
    {
        private readonly DocIdSetIterator empty = DocIdSetIterator.Empty();

        public AnonymousVectorFieldFunction(ValueSource valueSource) : base(valueSource)
        {
        }

        public override float[] FloatVectorVal(int doc)
        {
            return null;
        }

        protected override DocIdSetIterator GetVectorIterator()
        {
            return empty;
        }
    }

    private sealed class AnonymousVectorFieldFunction1 : VectorFieldFunction
    {
        internal KnnVectorValues.DocIndexIterator iterator;
        public override float[] FloatVectorVal(int doc)
        {
            if (Exists(doc))
            {
                return vectorValues.VectorValue(iterator.Index());
            }
            else
            {
                return null;
            }
        }

        protected override DocIdSetIterator GetVectorIterator()
        {
            return iterator;
        }

        private readonly Lucene.Queries.Function.ValueSource valueSource;
        private readonly FloatVectorValues vectorValues;
        public AnonymousVectorFieldFunction1(Lucene.Queries.Function.ValueSource valueSource, FloatVectorValues vectorValues) : base(valueSource)
        {
            this.vectorValues = vectorValues;
            iterator = vectorValues.GetEnumerator();
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        FloatKnnVectorFieldSource other = (FloatKnnVectorFieldSource)(o);
        return Objects.Equals(fieldName, other.fieldName);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), fieldName?.GetHashCode() ?? 0);
    }

    public override string Description()
    {
        return "FloatKnnVectorFieldSource(" + fieldName + ")";
    }
}