using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// An implementation for retrieving <see cref="Lucene.Queries.Function.FunctionValues"/> instances for float16 knn vectors fields.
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
            VectorFieldFunction.CheckField(reader, fieldName, VectorEncoding.Float16);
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
