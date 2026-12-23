using static Lucene.Document.StoredValue.Type;
using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Document.Column;
public sealed class ColumnValidation
{
    private ColumnValidation()
    {
    }

    /// <summary>
    /// Inverted-index feature ({@code indexOptions() != NONE}).
    /// </summary>
    internal static readonly int FEATURE_INVERSION = 1 << 0;
    /// <summary>
    /// Stored-fields feature ({@code stored()}).
    /// </summary>
    internal static readonly int FEATURE_STORED = 1 << 1;
    /// <summary>
    /// Doc-values feature ({@code docValuesType() != NONE}).
    /// </summary>
    internal static readonly int FEATURE_DOCVALUES = 1 << 2;
    /// <summary>
    /// Points feature ({@code pointDimensionCount() != 0}).
    /// </summary>
    internal static readonly int FEATURE_POINTS = 1 << 3;
    /// <summary>
    /// KNN-vector feature ({@code vectorDimension() != 0}).
    /// </summary>
    internal static readonly int FEATURE_VECTOR = 1 << 4;
    /// <summary>
    /// Returns a bitmask of the indexing features ({@code FEATURE_*}) declared by {@code fieldType}.
    /// Used by the column-batch path to enforce that, when several columns share a field name, each
    /// feature is carried by at most one column.
    /// </summary>
    public static int FeatureMask(IndexableFieldType fieldType)
    {
        int mask = 0;
        if (fieldType.IndexOptions != IndexOptions.NONE)
        {
            mask |= FEATURE_INVERSION;
        }

        if (fieldType.IsStored)
        {
            mask |= FEATURE_STORED;
        }

        if (fieldType.DocValuesType() != DocValuesType.NONE)
        {
            mask |= FEATURE_DOCVALUES;
        }

        if (fieldType.PointDimensionCount() != 0)
        {
            mask |= FEATURE_POINTS;
        }

        if (fieldType.VectorDimension() != 0)
        {
            mask |= FEATURE_VECTOR;
        }

        return mask;
    }

    /// <summary>
    /// Returns a human-readable comma-separated list of the feature names set in {@code mask}.
    /// </summary>
    public static string FeatureNames(int mask)
    {
        StringBuilder sb = new StringBuilder();
        if ((mask & FEATURE_INVERSION) != 0)
        {
            sb.Append("inversion");
        }

        if ((mask & FEATURE_STORED) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("stored");
        }

        if ((mask & FEATURE_DOCVALUES) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("doc values");
        }

        if ((mask & FEATURE_POINTS) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("points");
        }

        if ((mask & FEATURE_VECTOR) != 0)
        {
            if (!sb.IsEmpty())
                sb.Append(", ");
            sb.Append("vectors");
        }

        return "[" + sb + "]";
    }

    /// <summary>
    /// Throws {@link IllegalArgumentException} if {@code fieldType} declares no indexing feature (no
    /// doc values, no points, not stored, no index options, no vectors).
    /// </summary>
    public static void ValidateColumnHasIndexingFeature(string fieldName, IndexableFieldType fieldType)
    {
        if (fieldType.DocValuesType() == DocValuesType.NONE && fieldType.PointDimensionCount() == 0 && fieldType.IsStored == false && fieldType.IndexOptions == IndexOptions.NONE && fieldType.VectorDimension() == 0)
        {
            throw new ArgumentException("Column \"" + fieldName + "\" must have a non-NONE docValuesType, point dimensions, be stored," + " have index options, or have vector dimensions");
        }
    }

    /// <summary>
    /// Validates a {@link LongColumn} against the field type it will feed.
    /// </summary>
    public static void ValidateLongColumn(LongColumn column, IndexableFieldType fieldType)
    {
        int pointDims = fieldType.PointDimensionCount();
        if (pointDims != 0)
        {
            if (pointDims != 1)
            {
                throw new ArgumentException("LongColumn \"" + column.Name() + "\" only supports 1-dimensional point fields, got pointDimensionCount=" + pointDims);
            }

            int expectedPointBytes = (column.NumericKind() == LongColumn.NumericKindEnum.INT || column.NumericKind() == LongColumn.NumericKindEnum.FLOAT) ? sizeof(int) : sizeof(long) ;
            if (fieldType.PointNumBytes() != expectedPointBytes)
            {
                throw new ArgumentException("LongColumn \"" + column.Name() + "\" numericKind=" + column.NumericKind() + " requires pointNumBytes=" + expectedPointBytes + ", got " + fieldType.PointNumBytes());
            }
        }

        if (fieldType.IsStored)
        {
            StoredValue.Type storedType = column.StoredType();
            switch (storedType)
            {
                case INTEGER:
                case LONG:
                case FLOAT:
                case DOUBLE:
                {
                }

                    break;
                case STRING:
                case BINARY:
                    throw new ArgumentException("LongColumn \"" + column.Name() + "\" storedType=" + storedType + " is not supported; use a BinaryColumn for non-numeric stored data");
                case DATA_INPUT:
                    throw new ArgumentException("LongColumn \"" + column.Name() + "\" storedType DATA_INPUT is not supported for columns");
            }
        }
    }

    /// <summary>
    /// Validates a {@link BinaryColumn} against the field type it will feed.
    /// </summary>
    public static void ValidateBinaryColumn(BinaryColumn column, IndexableFieldType fieldType)
    {
        DocValuesType dvType = fieldType.DocValuesType();
        if (dvType == DocValuesType.NUMERIC || dvType == DocValuesType.SORTED_NUMERIC)
        {
            throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" cannot feed docValuesType=" + dvType + "; use a LongColumn");
        }

        if (fieldType.IsStored)
        {
            StoredValue.Type storedType = column.StoredType();
            switch (storedType)
            {
                case BINARY:
                case STRING:
                {
                }

                    break;
                case INTEGER:
                case LONG:
                case FLOAT:
                case DOUBLE:
                    throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" storedType=" + storedType + " is not supported; use a LongColumn for numeric stored data");
                case DATA_INPUT:
                    throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" storedType DATA_INPUT is not supported for columns");
            }
        }
    }

    /// <summary>
    /// Validates a {@link DictionaryColumn} against the field type it will feed.
    /// </summary>
    public static void ValidateDictionaryColumn(DictionaryColumn column, IndexableFieldType fieldType)
    {
        DocValuesType dv = fieldType.DocValuesType();
        if (dv == DocValuesType.NUMERIC || dv == DocValuesType.SORTED_NUMERIC)
        {
            throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" cannot feed docValuesType=" + dv + "; use a LongColumn");
        }

        if (dv == DocValuesType.BINARY)
        {
            throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" cannot feed docValuesType=BINARY (the writer does not dedup terms, so the" + " dictionary provides no benefit); use a BinaryColumn");
        }

        if (fieldType.PointDimensionCount() != 0)
        {
            throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" does not support points (pointDimensionCount must be 0)");
        }

        if (fieldType.IsStored)
        {
            StoredValue.Type storedType = column.StoredType();
            switch (storedType)
            {
                case BINARY:
                case STRING:
                {
                }

                    break;
                case INTEGER:
                case LONG:
                case FLOAT:
                case DOUBLE:
                    throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" storedType=" + storedType + " is not supported; use a LongColumn for numeric stored data");
                case DATA_INPUT:
                    throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" storedType DATA_INPUT is not supported for columns");
            }
        }
    }

    /// <summary>
    /// Validates a {@link TokenStreamColumn} against the field type it will feed.
    /// </summary>
    public static void ValidateTokenStreamColumn(TokenStreamColumn column, IndexableFieldType fieldType)
    {
        if (fieldType.IndexOptions == IndexOptions.NONE || fieldType.IsTokenized == false)
        {
            throw new ArgumentException("TokenStreamColumn \"" + column.Name() + "\" requires indexOptions != NONE and tokenized == true; got indexOptions=" + fieldType.IndexOptions + ", tokenized=" + fieldType.IsTokenized);
        }

        if (fieldType.IsStored || fieldType.DocValuesType() != DocValuesType.NONE || fieldType.PointDimensionCount() != 0 || fieldType.VectorDimension() != 0)
        {
            throw new ArgumentException("TokenStreamColumn \"" + column.Name() + "\" must be inverted-only: stored=false, docValuesType=NONE," + " pointDimensionCount=0, vectorDimension=0");
        }
    }

    /// <summary>
    /// Validates a {@link VectorColumn} against the field type it will feed.
    /// </summary>
    public static void ValidateVectorColumn(VectorColumn column, IndexableFieldType fieldType)
    {
        if (fieldType.VectorDimension() <= 0)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" requires fieldType.vectorDimension() > 0; got " + fieldType.VectorDimension());
        }

        if (fieldType.DocValuesType() != DocValuesType.NONE || fieldType.PointDimensionCount() != 0 || fieldType.IsStored || fieldType.IndexOptions != IndexOptions.NONE)
        {
            throw new ArgumentException("VectorColumn \"" + column.Name() + "\" must be vector-only: docValuesType=NONE, pointDimensionCount=0," + " stored=false, indexOptions=NONE");
        }
    }

    /// <summary>
    /// Throws if {@code batchDocID} is outside {@code [0, numDocs)}.
    /// </summary>
    public static void CheckDocID(Column column, int batchDocID, int numDocs)
    {
        if (batchDocID < 0 || batchDocID >= numDocs)
        {
            throw new ArgumentException("Column \"" + column.Name() + "\" returned batch doc-id " + batchDocID + " which is out of range [0, " + numDocs + ")");
        }
    }

    /// <summary>
    /// Throws if a dense column did not produce exactly {@code numDocs} values.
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
    /// Throws if a float vector has a non-finite component, or is a zero vector while {@code
    /// similarityFunction} is {@link VectorSimilarityFunction#COSINE COSINE}. Mirrors the checks done
    /// by {@link org.apache.lucene.document.KnnFloatVectorField}.
    /// </summary>
    public static void CheckFloatVectorValue(VectorColumn column, float[] vector, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        CheckFloatVectorValue(column, vector, 0, vector.Length, similarityFunction, batchDocID);
    }

    /// <summary>
    /// Like {@link #checkFloatVectorValue(VectorColumn, float[], VectorSimilarityFunction, int)}, for
    /// the vector stored in {@code data[offset, offset + dimension)}.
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

        if (isZero && similarityFunction == VectorSimilarityFunction.COSINE)
        {
            throw ZeroCosineVector(column, batchDocID);
        }
    }

    /// <summary>
    /// Throws if a byte vector is a zero vector while {@code similarityFunction} is {@link
    /// VectorSimilarityFunction#COSINE COSINE}. Mirrors the checks done by {@link
    /// org.apache.lucene.document.KnnByteVectorField}.
    /// </summary>
    public static void CheckByteVectorValue(VectorColumn column, byte[] vector, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        if (similarityFunction == VectorSimilarityFunction.COSINE && VectorUtil.IsZeroVector(vector))
        {
            throw ZeroCosineVector(column, batchDocID);
        }
    }

    /// <summary>
    /// Like {@link #checkByteVectorValue(VectorColumn, byte[], VectorSimilarityFunction, int)}, for
    /// the vector stored in {@code data[offset, offset + dimension)}.
    /// </summary>
    public static void CheckByteVectorValue(VectorColumn column, byte[] data, int offset, int dimension, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        if (similarityFunction != VectorSimilarityFunction.COSINE)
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
    /// Throws if a float16 vector, encoded as {@code short[]}, has a non-finite component, or is a
    /// zero vector while {@code similarityFunction} is {@link VectorSimilarityFunction#COSINE COSINE}.
    /// Mirrors the checks done by {@link org.apache.lucene.document.KnnFloat16VectorField}.
    /// </summary>
    public static void CheckFloat16VectorValue(VectorColumn column, short[] vector, VectorSimilarityFunction similarityFunction, int batchDocID)
    {
        CheckFloat16VectorValue(column, vector, 0, vector.Length, similarityFunction, batchDocID);
    }

    /// <summary>
    /// Like {@link #checkFloat16VectorValue(VectorColumn, short[], VectorSimilarityFunction, int)},
    /// for the vector stored in {@code data[offset, offset + dimension)}.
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

        if (isZero && similarityFunction == VectorSimilarityFunction.COSINE)
        {
            throw ZeroCosineVector(column, batchDocID);
        }
    }

    private static ArgumentException ZeroCosineVector(VectorColumn column, int batchDocID)
    {
        return new ArgumentException("VectorColumn \"" + column.Name() + "\" has a zero vector at batch doc " + batchDocID + ", which is not allowed with cosine similarity function");
    }
}