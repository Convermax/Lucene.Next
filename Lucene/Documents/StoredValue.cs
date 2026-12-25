using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// Abstraction around a stored value.
/// </summary>
/// <seealso cref="IIndexableField"/>
public sealed class StoredValue
{
    private readonly StoredValueType type;
    private int intValue;
    private long longValue;
    private float floatValue;
    private double doubleValue;
    private StoredFieldDataInput dataInput;
    private BytesRef binaryValue;
    private string stringValue;
    /// <summary>
    /// Ctor for integer values.
    /// </summary>
    public StoredValue(int value)
    {
        type = StoredValueType.Integer;
        intValue = value;
    }

    /// <summary>
    /// Ctor for long values.
    /// </summary>
    public StoredValue(long value)
    {
        type = StoredValueType.Long;
        longValue = value;
    }

    /// <summary>
    /// Ctor for float values.
    /// </summary>
    public StoredValue(float value)
    {
        type = StoredValueType.Float;
        floatValue = value;
    }

    /// <summary>
    /// Ctor for double values.
    /// </summary>
    public StoredValue(double value)
    {
        type = StoredValueType.Double;
        doubleValue = value;
    }

    /// <summary>
    /// Ctor for binary values.
    /// </summary>
    public StoredValue(BytesRef value)
    {
        type = StoredValueType.Binary;
        binaryValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Ctor for data input values.
    /// </summary>
    public StoredValue(StoredFieldDataInput value)
    {
        type = StoredValueType.DataInput;
        dataInput = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Ctor for string values.
    /// </summary>
    public StoredValue(string value)
    {
        type = StoredValueType.String;
        stringValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Retrieve the type of the stored value.
    /// </summary>
    public new StoredValueType GetType()
    {
        return type;
    }

    /// <summary>
    /// Set an integer value.
    /// </summary>
    public void SetIntValue(int value)
    {
        if (type != StoredValueType.Integer)
        {
            throw new ArgumentException("Cannot set an integer on a " + type.Name() + " value");
        }

        intValue = value;
    }

    /// <summary>
    /// Set a long value.
    /// </summary>
    public void SetLongValue(long value)
    {
        if (type != StoredValueType.Long)
        {
            throw new ArgumentException("Cannot set a long on a " + type.Name() + " value");
        }

        longValue = value;
    }

    /// <summary>
    /// Set a float value.
    /// </summary>
    public void SetFloatValue(float value)
    {
        if (type != StoredValueType.Float)
        {
            throw new ArgumentException("Cannot set a float on a " + type.Name() + " value");
        }

        floatValue = value;
    }

    /// <summary>
    /// Set a double value.
    /// </summary>
    public void SetDoubleValue(double value)
    {
        if (type != StoredValueType.Double)
        {
            throw new ArgumentException("Cannot set a double on a " + type.Name() + " value");
        }

        doubleValue = value;
    }

    /// <summary>
    /// Set a binary value.
    /// </summary>
    public void SetBinaryValue(BytesRef value)
    {
        if (type != StoredValueType.Binary)
        {
            throw new ArgumentException("Cannot set a binary value on a " + type.Name() + " value");
        }

        binaryValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Set a data input value.
    /// </summary>
    public void SetDataInputValue(StoredFieldDataInput value)
    {
        if (type != StoredValueType.DataInput)
        {
            throw new ArgumentException("Cannot set a data input value on a " + type.Name() + " value");
        }

        dataInput = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Set a string value.
    /// </summary>
    public void SetStringValue(string value)
    {
        if (type != StoredValueType.String)
        {
            throw new ArgumentException("Cannot set a string value on a " + type.Name() + " value");
        }

        stringValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Retrieve an integer value.
    /// </summary>
    public int GetIntValue()
    {
        if (type != StoredValueType.Integer)
        {
            throw new ArgumentException("Cannot get an integer on a " + type.Name() + " value");
        }

        return intValue;
    }

    /// <summary>
    /// Retrieve a long value.
    /// </summary>
    public long GetLongValue()
    {
        if (type != StoredValueType.Long)
        {
            throw new ArgumentException("Cannot get a long on a " + type.Name() + " value");
        }

        return longValue;
    }

    /// <summary>
    /// Retrieve a float value.
    /// </summary>
    public float GetFloatValue()
    {
        if (type != StoredValueType.Float)
        {
            throw new ArgumentException("Cannot get a float on a " + type.Name() + " value");
        }

        return floatValue;
    }

    /// <summary>
    /// Retrieve a double value.
    /// </summary>
    public double GetDoubleValue()
    {
        if (type != StoredValueType.Double)
        {
            throw new ArgumentException("Cannot get a double on a " + type.Name() + " value");
        }

        return doubleValue;
    }

    /// <summary>
    /// Retrieve a binary value.
    /// </summary>
    public BytesRef GetBinaryValue()
    {
        if (type != StoredValueType.Binary)
        {
            throw new ArgumentException("Cannot get a binary value on a " + type.Name() + " value");
        }

        return binaryValue;
    }

    /// <summary>
    /// Retrieve a data input value.
    /// </summary>
    public StoredFieldDataInput GetDataInputValue()
    {
        if (type != StoredValueType.DataInput)
        {
            throw new ArgumentException("Cannot get a data input value on a " + type.Name() + " value");
        }

        return dataInput;
    }

    /// <summary>
    /// Retrieve a string value.
    /// </summary>
    public string GetStringValue()
    {
        if (type != StoredValueType.String)
        {
            throw new ArgumentException("Cannot get a string value on a " + type.Name() + " value");
        }

        return stringValue;
    }
}

/// <summary>
/// Type of a <see cref="StoredValue"/>.
/// </summary>
public enum StoredValueType
{
    /// <summary>
    /// Type of integer values.
    /// </summary>
    Integer,
    /// <summary>
    /// Type of long values.
    /// </summary>
    Long,
    /// <summary>
    /// Type of float values.
    /// </summary>
    Float,
    /// <summary>
    /// Type of double values.
    /// </summary>
    Double,
    /// <summary>
    /// Type of binary values.
    /// </summary>
    Binary,
    /// <summary>
    /// Type of data input values.
    /// </summary>
    DataInput,
    /// <summary>
    /// Type of string values.
    /// </summary>
    String
}
