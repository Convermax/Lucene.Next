using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// An implementation for retrieving <see cref="Lucene.Queries.Function.FunctionValues"/> instances for float knn vectors fields.
/// </summary>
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

        private readonly FloatVectorValues vectorValues;
        public AnonymousVectorFieldFunction1(ValueSource valueSource, FloatVectorValues vectorValues) : base(valueSource)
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
        FloatKnnVectorFieldSource other = (FloatKnnVectorFieldSource)o;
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
