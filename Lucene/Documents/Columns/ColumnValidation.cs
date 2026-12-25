using System.Text;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents.Columns;

/// <summary>
/// Static validation and bounds-checking helpers for the columnar indexing path. These helpers are
/// pure functions over the public column API and <see cref="IIndexableFieldType"/>; they do not touch any
/// indexing-chain state.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class ColumnValidation
{
    private ColumnValidation()
    {
    }

    /// <summary>
    /// Inverted-index feature (<c>indexOptions() != NONE</c>).
    /// </summary>
    internal static readonly int FeatureInversion = 1 << 0;
    /// <summary>
    /// Stored-fields feature (<c>stored()</c>).
    /// </summary>
    internal static readonly int FeatureStored = 1 << 1;
    /// <summary>
    /// Doc-values feature (<c>docValuesType() != NONE</c>).
    /// </summary>
    internal static readonly int FeatureDocvalues = 1 << 2;
    /// <summary>
    /// Points feature (<c>pointDimensionCount() != 0</c>).
    /// </summary>
    internal static readonly int FeaturePoints = 1 << 3;
    /// <summary>
    /// KNN-vector feature (<c>vectorDimension() != 0</c>).
    /// </summary>
    internal static readonly int FeatureVector = 1 << 4;
    /// <summary>
    /// Returns a bitmask of the indexing features (<c>FEATURE_*</c>) declared by <c>fieldType</c>.
    /// Used by the column-batch path to enforce that, when several columns share a field name, each
    /// feature is carried by at most one column.
    /// </summary>
    public static int FeatureMask(IIndexableFieldType fieldType)
    {
        int mask = 0;
        if (fieldType.IndexOptions != IndexOptions.None)
        {
            mask |= FeatureInversion;
        }

        if (fieldType.IsStored)
        {
            mask |= FeatureStored;
        }

        if (fieldType.DocValuesType() != DocValuesType.None)
        {
            mask |= FeatureDocvalues;
        }

        if (fieldType.PointDimensionCount() != 0)
        {
            mask |= FeaturePoints;
        }

        if (fieldType.VectorDimension() != 0)
        {
            mask |= FeatureVector;
        }

        return mask;
    }

    /// <summary>
    /// Returns a human-readable comma-separated list of the feature names set in <c>mask</c>.
    /// </summary>
    public static string FeatureNames(int mask)
    {
        StringBuilder sb = new StringBuilder();
        if ((mask & FeatureInversion) != 0)
        {
            sb.Append("inversion");
        }

        if ((mask & FeatureStored) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("stored");
        }

        if ((mask & FeatureDocvalues) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("doc values");
        }

        if ((mask & FeaturePoints) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("points");
        }

        if ((mask & FeatureVector) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("vectors");
        }

        return "[" + sb + "]";
    }

    /// <summary>
    /// Throws <see cref="ArgumentException"/> if <c>fieldType</c> declares no indexing feature (no
    /// doc values, no points, not stored, no index options, no vectors).
    /// </summary>
    public static void ValidateColumnHasIndexingFeature(string fieldName, IIndexableFieldType fieldType)
    {
        if (fieldType.DocValuesType() == DocValuesType.None && fieldType.PointDimensionCount() == 0 && fieldType.IsStored == false && fieldType.IndexOptions == IndexOptions.None && fieldType.VectorDimension() == 0)
        {
            throw new ArgumentException("Column \"" + fieldName + "\" must have a non-NONE docValuesType, point dimensions, be stored," + " have index options, or have vector dimensions");
        }
    }

    /// <summary>
    /// Validates a <see cref="LongColumn"/> against the field type it will feed.
    /// </summary>
    public static void ValidateLongColumn(LongColumn column, IIndexableFieldType fieldType)
    {
        int pointDims = fieldType.PointDimensionCount();
        if (pointDims != 0)
        {
            if (pointDims != 1)
            {
                throw new ArgumentException("LongColumn \"" + column.Name() + "\" only supports 1-dimensional point fields, got pointDimensionCount=" + pointDims);
            }

            int expectedPointBytes = (column.NumericKind() == LongColumn.NumericKindEnum.Int || column.NumericKind() == LongColumn.NumericKindEnum.Float) ? sizeof(int) : sizeof(long);
            if (fieldType.PointNumBytes() != expectedPointBytes)
            {
                throw new ArgumentException("LongColumn \"" + column.Name() + "\" numericKind=" + column.NumericKind().Name() + " requires pointNumBytes=" + expectedPointBytes + ", got " + fieldType.PointNumBytes());
            }
        }

        if (fieldType.IsStored)
        {
            StoredValueType storedType = column.StoredType();
            switch (storedType)
            {
                case StoredValueType.Integer:
                case StoredValueType.Long:
                case StoredValueType.Float:
                case StoredValueType.Double:
                    {
                    }

                    break;
                case StoredValueType.String:
                case StoredValueType.Binary:
                    throw new ArgumentException("LongColumn \"" + column.Name() + "\" storedType=" + storedType.Name() + " is not supported; use a BinaryColumn for non-numeric stored data");
                case StoredValueType.DataInput:
                    throw new ArgumentException("LongColumn \"" + column.Name() + "\" storedType DATA_INPUT is not supported for columns");
            }
        }
    }

    /// <summary>
    /// Validates a <see cref="BinaryColumn"/> against the field type it will feed.
    /// </summary>
    public static void ValidateBinaryColumn(BinaryColumn column, IIndexableFieldType fieldType)
    {
        DocValuesType dvType = fieldType.DocValuesType();
        if (dvType == DocValuesType.Numeric || dvType == DocValuesType.SortedNumeric)
        {
            throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" cannot feed docValuesType=" + dvType.Name() + "; use a LongColumn");
        }

        if (fieldType.IsStored)
        {
            StoredValueType storedType = column.StoredType();
            switch (storedType)
            {
                case StoredValueType.Binary:
                case StoredValueType.String:
                    {
                    }

                    break;
                case StoredValueType.Integer:
                case StoredValueType.Long:
                case StoredValueType.Float:
                case StoredValueType.Double:
                    throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" storedType=" + storedType.Name() + " is not supported; use a LongColumn for numeric stored data");
                case StoredValueType.DataInput:
                    throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" storedType DATA_INPUT is not supported for columns");
            }
        }
    }

    /// <summary>
    /// Validates a <see cref="DictionaryColumn"/> against the field type it will feed.
    /// </summary>
    public static void ValidateDictionaryColumn(DictionaryColumn column, IIndexableFieldType fieldType)
    {
        DocValuesType dv = fieldType.DocValuesType();
        if (dv == DocValuesType.Numeric || dv == DocValuesType.SortedNumeric)
        {
            throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" cannot feed docValuesType=" + dv.Name() + "; use a LongColumn");
        }

        if (dv == DocValuesType.Binary)
        {
            throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" cannot feed docValuesType=BINARY (the writer does not dedup terms, so the" + " dictionary provides no benefit); use a BinaryColumn");
        }

        if (fieldType.PointDimensionCount() != 0)
        {
            throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" does not support points (pointDimensionCount must be 0)");
        }

        if (fieldType.IsStored)
        {
            StoredValueType storedType = column.StoredType();
            switch (storedType)
            {
                case StoredValueType.Binary:
                case StoredValueType.String:
                    {
                    }

                    break;
                case StoredValueType.Integer:
                case StoredValueType.Long:
                case StoredValueType.Float:
                case StoredValueType.Double:
                    throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" storedType=" + storedType.Name() + " is not supported; use a LongColumn for numeric stored data");
                case StoredValueType.DataInput:
                    throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" storedType DATA_INPUT is not supported for columns");
            }
        }
    }

    /// <summary>
    /// Validates a <see cref="TokenStreamColumn"/> against the field type it will feed.
    /// </summary>
    public static void ValidateTokenStreamColumn(TokenStreamColumn column, IIndexableFieldType fieldType)
    {
        if (fieldType.IndexOptions == IndexOptions.None || fieldType.IsTokenized == false)
        {
            throw new ArgumentException("TokenStreamColumn \"" + column.Name() + "\" requires indexOptions != NONE and tokenized == true; got indexOptions=" + fieldType.IndexOptions.Name() + ", tokenized=" + fieldType.IsTokenized);
        }

        if (fieldType.IsStored || fieldType.DocValuesType() != DocValuesType.None || fieldType.PointDimensionCount() != 0 || fieldType.VectorDimension() != 0)
        {
            throw new ArgumentException("TokenStreamColumn \"" + column.Name() + "\" must be inverted-only: stored=false, docValuesType=NONE," + " pointDimensionCount=0, vectorDimension=0");
        }
    }

    /// <summary>
    /// Validates a <c>VectorColumn</c> against the field type it will feed.
    /// </summary>
    public static void ValidateVectorColumn(VectorColumn column, IIndexableFieldType fieldType)
    {
        if (fieldType.VectorDimension() <= 0)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" requires fieldType.vectorDimension() > 0; got " + fieldType.VectorDimension());
        }

        if (fieldType.DocValuesType() != DocValuesType.None || fieldType.PointDimensionCount() != 0 || fieldType.IsStored || fieldType.IndexOptions != IndexOptions.None)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" must be vector-only: docValuesType=NONE, pointDimensionCount=0," + " stored=false, indexOptions=NONE");
        }
    }

    /// <summary>
    /// Throws if <c>batchDocID</c> is outside <c>[0, numDocs)</c>.
    /// </summary>
    public static void CheckDocID(Column column, int batchDocID, int numDocs)
    {
        if (batchDocID < 0 || batchDocID >= numDocs)
        {
            throw new ArgumentException("Column \"" + column.Name() + "\" returned batch doc-id " + batchDocID + " which is out of range [0, " + numDocs + ")");
        }
    }

    /// <summary>
    /// Throws if a dense column did not produce exactly <c>numDocs</c> values.
    /// </summary>
    public static void CheckDenseCount(Column column, int consumed, int numDocs)
    {
        if (consumed != numDocs)
        {
            throw new ArgumentException("Dense column \"" + column.Name() + "\" provided " + consumed + " values but batch has " + numDocs + " documents");
        }
    }

    /// <summary>
    /// Throws if a vector cursor doc-id is not strictly greater than the previous one.
    /// </summary>
    public static void CheckVectorDocIDStrictlyIncreasing(VectorColumn column, int batchDocID, int prevBatchDocID)
    {
        if (batchDocID <= prevBatchDocID)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" must yield strictly increasing batch doc-ids; got " + batchDocID + " after " + prevBatchDocID);
        }
    }

    /// <summary>
    /// Throws if a vector value's length does not match the field's declared dimension.
    /// </summary>
    public static void CheckVectorDimension(VectorColumn column, int actual, int expected, int batchDocID)
    {
        if (actual != expected)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" expected dimension " + expected + " but got vector of length " + actual + " at batch doc " + batchDocID);
        }
    }

    /// <summary>
    /// Throws if a vector values cursor's dimension does not match the field's declared dimension.
    /// </summary>
    public static void CheckVectorCursorDimension(VectorColumn column, int actual, int expected)
    {
        if (actual != expected)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" expected dimension " + expected + " but values cursor has dimension " + actual);
        }
    }

    /// <summary>
    /// Throws if a float vector has a non-finite component, or is a zero vector while <c>similarityFunction</c> is COSINE. Mirrors the checks done
    /// by <c>Lucene.Documents.KnnFloatVectorField</c>.
    /// </summary>
    public static void CheckFloatVectorValue(VectorColumn column, float[] vector, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        CheckFloatVectorValue(column, vector, 0, vector.Length, similarityFunction, batchDocID);
    }

    /// <summary>
    /// Like <see cref="CheckFloatVectorValue(VectorColumn, float[], VectorSimilarityFunction, int)"/>, for
    /// the vector stored in <c>data[offset, offset + dimension)</c>.
    /// </summary>
    public static void CheckFloatVectorValue(VectorColumn column, float[] data, int offset, int dimension, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        bool isZero = true;
        for (int i = 0; i < dimension; i++)
        {
            float value = data[offset + i];
            if (float.IsFinite(value) == false)
            {
                throw new ArgumentException("VectorColumn \"" + column.Name() + "\" has non-finite value at vector[" + i + "]=" + JavaText.Format(value) + " at batch doc " + batchDocID);
            }

            isZero = isZero & (value == 0);
        }

        if (isZero && similarityFunction == VectorSimilarityFunction.Cosine)
        {
            throw ZeroCosineVector(column, batchDocID);
        }
    }

    /// <summary>
    /// Throws if a byte vector is a zero vector while <c>similarityFunction</c> is COSINE. Mirrors the checks done by <c>Lucene.Documents.KnnByteVectorField</c>.
    /// </summary>
    public static void CheckByteVectorValue(VectorColumn column, byte[] vector, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        if (similarityFunction == VectorSimilarityFunction.Cosine && VectorUtil.IsZeroVector(vector))
        {
            throw ZeroCosineVector(column, batchDocID);
        }
    }

    /// <summary>
    /// Like <see cref="CheckByteVectorValue(VectorColumn, byte[], VectorSimilarityFunction, int)"/>, for
    /// the vector stored in <c>data[offset, offset + dimension)</c>.
    /// </summary>
    public static void CheckByteVectorValue(VectorColumn column, byte[] data, int offset, int dimension, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        if (similarityFunction != VectorSimilarityFunction.Cosine)
        {
            return;
        }

        for (int i = 0; i < dimension; i++)
        {
            if (data[offset + i] != 0)
            {
                return;
            }
        }

        throw ZeroCosineVector(column, batchDocID);
    }

    /// <summary>
    /// Throws if a float16 vector, encoded as <c>short[]</c>, has a non-finite component, or is a
    /// zero vector while <c>similarityFunction</c> is COSINE.
    /// Mirrors the checks done by <c>Lucene.Documents.KnnFloat16VectorField</c>.
    /// </summary>
    public static void CheckFloat16VectorValue(VectorColumn column, short[] vector, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        CheckFloat16VectorValue(column, vector, 0, vector.Length, similarityFunction, batchDocID);
    }

    /// <summary>
    /// Like <see cref="CheckFloat16VectorValue(VectorColumn, short[], VectorSimilarityFunction, int)"/>,
    /// for the vector stored in <c>data[offset, offset + dimension)</c>.
    /// </summary>
    public static void CheckFloat16VectorValue(VectorColumn column, short[] data, int offset, int dimension, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        bool isZero = true;
        for (int i = 0; i < dimension; i++)
        {
            short value = data[offset + i];
            if ((value & 0x7C00) == 0x7C00)
            {
                throw new ArgumentException("VectorColumn \"" + column.Name() + "\" has non-finite float16 value at vector[" + i + "]=" + FloatUtils.Float16ToFloat(value) + " at batch doc " + batchDocID);
            }

            isZero = isZero & ((value & 0x7FFF) == 0);
        }

        if (isZero && similarityFunction == VectorSimilarityFunction.Cosine)
        {
            throw ZeroCosineVector(column, batchDocID);
        }
    }

    private static ArgumentException ZeroCosineVector(VectorColumn column, int batchDocID)
    {
        return new ArgumentException("VectorColumn \"" + column.Name() + "\" has a zero vector at batch doc " + batchDocID + ", which is not allowed with cosine similarity function");
    }
}
