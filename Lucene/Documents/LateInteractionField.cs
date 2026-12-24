using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A field for storing multi-vector values for late interaction models.
/// </para>
/// <para>
/// The value is stored as a binary payload, and can be retrieved using <see cref="LateInteractionField.Decode(BytesRef)"/>. Multi-vectors are expected to have the same dimension for
/// each composing token vector. This is stored along with the token vectors in the first 4 bytes of
/// the payload.
/// </para>
/// <para>
/// Note: This field does not ensure consistency in token vector dimensions for values across
/// documents.
/// </para>
/// </summary>
public class LateInteractionField : BinaryDocValuesField
{
    /// <summary>
    /// Creates a new <see cref="Lucene.Documents.LateInteractionField"/> from the provided multi-vector matrix.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">multi-vector value</param>
    public LateInteractionField(string name, float[][] value) : base(name, Encode(value))
    {
    }

    /// <summary>
    /// <para>
    /// Set multi-vector value for the field.
    /// </para>
    /// <para>
    /// Value should not be null or empty. Composing token vectors for provided multi-vector value
    /// should have the same dimension.
    /// </para>
    /// </summary>
    public virtual void SetValue(float[][] value)
    {
        this.fieldsData = Encode(value);
    }

    /// <summary>
    /// Returns the multi-vector value stored in this field
    /// </summary>
    public virtual float[][] GetValue()
    {
        return Decode((BytesRef)fieldsData);
    }

    /// <summary>
    /// <para>
    /// Encodes provided multi-vector matrix into a <see cref="BytesRef"/> that can be stored in the <see cref="Lucene.Documents.LateInteractionField"/>.
    /// </para>
    /// <para>
    /// Composing token vectors for the multi-vector are expected to have the same dimension, which
    /// is stored along with the token vectors in the first 4 bytes of the payload. Use <see cref="Lucene.Documents.LateInteractionField.Decode(BytesRef)"/> to retrieve the multi-vector.
    /// </para>
    /// </summary>
    /// <param name="value">Multi-Vector to encode</param>
    /// <returns>BytesRef representation for provided multi-vector</returns>
    public static BytesRef Encode(float[][] value)
    {
        if (value == null || value.Length == 0)
        {
            throw new ArgumentException("Value should not be null or empty");
        }

        if (value[0] == null || value[0].Length == 0)
        {
            throw new ArgumentException("Composing token vectors should not be null or empty");
        }

        int tokenVectorDimension = value[0].Length;
        byte[] buffer = new byte[sizeof(int) + value.Length * tokenVectorDimension * sizeof(float)];
        // TODO: Should we store dimension in FieldType to ensure consistency across all documents?
        BinaryPrimitives.WriteInt32LittleEndian(buffer, tokenVectorDimension);
        Span<float> floats = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(sizeof(int)));
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i].Length != tokenVectorDimension)
            {
                throw new ArgumentException("Composing token vectors should have the same dimension. " + "Mismatching dimensions detected between token[0] and token[" + i + "], " + value[0].Length + " != " + value[i].Length);
            }

            value[i].CopyTo(floats[(i * tokenVectorDimension)..]);
        }

        return new BytesRef(buffer);
    }

    /// <summary>
    /// <para>
    /// Decodes provided <see cref="BytesRef"/> into a multi-vector matrix.
    /// </para>
    /// <para>
    /// The token vectors are expected to have the same dimension, which is stored along with the
    /// token vectors in the first 4 bytes of the payload. Meant to be used as a counterpart to <see cref="Lucene.Documents.LateInteractionField.Encode(float[][])"/>
    /// </para>
    /// </summary>
    /// <param name="payload">to decode into multi-vector value</param>
    /// <returns>decoded multi-vector value</returns>
    public static float[][] Decode(BytesRef payload)
    {
        ReadOnlySpan<byte> buffer = payload.bytes.AsSpan(payload.offset, payload.length);
        int tokenVectorDimension = BinaryPrimitives.ReadInt32LittleEndian(buffer);
        int numVectors = (payload.length - sizeof(int)) / (tokenVectorDimension * sizeof(float));
        if (numVectors * tokenVectorDimension * sizeof(float) + sizeof(int) != payload.length)
        {
            throw new ArgumentException("Provided payload does not appear to have been encoded via LateInteractionField.encode. " + "Payload length should be equal to 4 + numVectors * tokenVectorDimension, " + "got " + payload.length + " != 4 + " + numVectors + " * " + tokenVectorDimension);
        }

        ReadOnlySpan<float> floats = MemoryMarshal.Cast<byte, float>(buffer[sizeof(int)..]);
        float[][] value = new float[numVectors][];
        for (int i = 0; i < numVectors; i++)
        {
            value[i] = floats.Slice(i * tokenVectorDimension, tokenVectorDimension).ToArray();
        }

        return value;
    }
}
