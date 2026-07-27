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

namespace Lucene.Document;
public class LateInteractionField : BinaryDocValuesField
{
    /// <summary>
    /// Creates a new {@link LateInteractionField} from the provided multi-vector matrix.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">multi-vector value</param>
    public LateInteractionField(string name, float[][] value) : base(name, Encode(value))
    {
    }

    /// <summary>
    /// Set multi-vector value for the field.
    /// 
    /// <p>Value should not be null or empty. Composing token vectors for provided multi-vector value
    /// should have the same dimension.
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
        return Decode((BytesRef)(fieldsData));
    }

    /// <summary>
    /// Encodes provided multi-vector matrix into a {@link BytesRef} that can be stored in the {@link
    /// LateInteractionField}.
    /// 
    /// <p>Composing token vectors for the multi-vector are expected to have the same dimension, which
    /// is stored along with the token vectors in the first 4 bytes of the payload. Use {@link
    /// LateInteractionField#decode(BytesRef)} to retrieve the multi-vector.
    /// </summary>
    /// <param name = "value">Multi-Vector to encode</param>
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
        ByteBuffer buffer = ByteBuffer.Allocate(sizeof(int) + value.Length * tokenVectorDimension * sizeof(float)).Order(ByteOrder.LittleEndian);
        // TODO: Should we store dimension in FieldType to ensure consistency across all documents?
        buffer.PutInt32(tokenVectorDimension);
        SingleBuffer floatBuffer = buffer.AsSingleBuffer();
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i].Length != tokenVectorDimension)
            {
                throw new ArgumentException("Composing token vectors should have the same dimension. " + "Mismatching dimensions detected between token[0] and token[" + i + "], " + value[0].Length + " != " + value[i].Length);
            }

            floatBuffer.Put(value[i]);
        }

        return new BytesRef(buffer.Array);
    }

    /// <summary>
    /// Decodes provided {@link BytesRef} into a multi-vector matrix.
    /// 
    /// <p>The token vectors are expected to have the same dimension, which is stored along with the
    /// token vectors in the first 4 bytes of the payload. Meant to be used as a counterpart to {@link
    /// LateInteractionField#encode(float[][])}
    /// </summary>
    /// <param name = "payload">to decode into multi-vector value</param>
    /// <returns>decoded multi-vector value</returns>
    public static float[][] Decode(BytesRef payload)
    {
        ByteBuffer buffer = ByteBuffer.Wrap(payload.bytes, payload.offset, payload.length);
        buffer.Order(ByteOrder.LittleEndian);
        int tokenVectorDimension = buffer.GetInt32();
        int numVectors = (payload.length - sizeof(int)) / (tokenVectorDimension * sizeof(float));
        if (numVectors * tokenVectorDimension * sizeof(float) + sizeof(int) != payload.length)
        {
            throw new ArgumentException("Provided payload does not appear to have been encoded via LateInteractionField.encode. " + "Payload length should be equal to 4 + numVectors * tokenVectorDimension, " + "got " + payload.length + " != 4 + " + numVectors + " * " + tokenVectorDimension);
        }

        var floatBuffer = buffer.AsSingleBuffer();
        float[][] value = new float[numVectors][];
        for (int i = 0; i < numVectors; i++)
        {
            value[i] = new float[tokenVectorDimension];
            var dummy = floatBuffer.Get(value[i]);
        }

        return value;
    }
}