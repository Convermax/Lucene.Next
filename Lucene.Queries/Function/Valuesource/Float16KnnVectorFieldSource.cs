using Lucene.Queries.Function;
using Lucene.Index;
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
/// <summary>
/// An implementation for retrieving {@link FunctionValues} instances for float16 knn vectors fields.
/// </summary>
public class Float16KnnVectorFieldSource : ValueSource
{
    private readonly string fieldName;

    public Float16KnnVectorFieldSource(string fieldName)
    {
        this.fieldName = fieldName;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        LeafReader reader = readerContext.Reader();
        Float16VectorValues vectorValues = reader.GetFloat16VectorValues(fieldName);

        if (vectorValues == null)
        {
            VectorFieldFunction.CheckField(reader, fieldName, VectorEncoding.FLOAT16);
            return new AnonymousVectorFieldFunction(this);
        }

        return new AnonymousVectorFieldFunction1(this, vectorValues);
    }

    private sealed class AnonymousVectorFieldFunction(Float16KnnVectorFieldSource pclass) : VectorFieldFunction(pclass)
    {
        private readonly DocIdSetIterator empty = DocIdSetIterator.Empty();

        public override short[] Float16VectorVal(int doc)
        {
            return null;
        }

        protected override DocIdSetIterator GetVectorIterator()
        {
            return empty;
        }
    }

    private sealed class AnonymousVectorFieldFunction1(Float16KnnVectorFieldSource pclass, Float16VectorValues vectorValues) : VectorFieldFunction(pclass)
    {
        internal KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();

        public override short[] Float16VectorVal(int doc)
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
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        Float16KnnVectorFieldSource other = (Float16KnnVectorFieldSource)o;
        return Objects.Equals(fieldName, other.fieldName);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), fieldName);
    }

    public override string Description()
    {
        return "Float16KnnVectorFieldSource(" + fieldName + ")";
    }
}
