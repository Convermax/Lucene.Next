using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// Abstraction around a stored value.
/// </summary>
/// <seealso cref="IndexableField"/>
public sealed class StoredValue
{
    /// <summary>
    /// Type of a <see cref="StoredValue"/>.
    /// </summary>
    public enum Type
    {
        /// <summary>
        /// Type of integer values.
        /// </summary>
        INTEGER,
        /// <summary>
        /// Type of long values.
        /// </summary>
        LONG,
        /// <summary>
        /// Type of float values.
        /// </summary>
        FLOAT,
        /// <summary>
        /// Type of double values.
        /// </summary>
        DOUBLE,
        /// <summary>
        /// Type of binary values.
        /// </summary>
        BINARY,
        /// <summary>
        /// Type of data input values.
        /// </summary>
        DATA_INPUT,
        /// <summary>
        /// Type of string values.
        /// </summary>
        STRING
    }

    private readonly Type type;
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
        type = Type.INTEGER;
        intValue = value;
    }

    /// <summary>
    /// Ctor for long values.
    /// </summary>
    public StoredValue(long value)
    {
        type = Type.LONG;
        longValue = value;
    }

    /// <summary>
    /// Ctor for float values.
    /// </summary>
    public StoredValue(float value)
    {
        type = Type.FLOAT;
        floatValue = value;
    }

    /// <summary>
    /// Ctor for double values.
    /// </summary>
    public StoredValue(double value)
    {
        type = Type.DOUBLE;
        doubleValue = value;
    }

    /// <summary>
    /// Ctor for binary values.
    /// </summary>
    public StoredValue(BytesRef value)
    {
        type = Type.BINARY;
        binaryValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Ctor for data input values.
    /// </summary>
    public StoredValue(StoredFieldDataInput value)
    {
        type = Type.DATA_INPUT;
        dataInput = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Ctor for string values.
    /// </summary>
    public StoredValue(string value)
    {
        type = Type.STRING;
        stringValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Retrieve the type of the stored value.
    /// </summary>
    public new Type GetType()
    {
        return type;
    }

    /// <summary>
    /// Set an integer value.
    /// </summary>
    public void SetIntValue(int value)
    {
        if (type != Type.INTEGER)
        {
            throw new ArgumentException("Cannot set an integer on a " + type + " value");
        }

        intValue = value;
    }

    /// <summary>
    /// Set a long value.
    /// </summary>
    public void SetLongValue(long value)
    {
        if (type != Type.LONG)
        {
            throw new ArgumentException("Cannot set a long on a " + type + " value");
        }

        longValue = value;
    }

    /// <summary>
    /// Set a float value.
    /// </summary>
    public void SetFloatValue(float value)
    {
        if (type != Type.FLOAT)
        {
            throw new ArgumentException("Cannot set a float on a " + type + " value");
        }

        floatValue = value;
    }

    /// <summary>
    /// Set a double value.
    /// </summary>
    public void SetDoubleValue(double value)
    {
        if (type != Type.DOUBLE)
        {
            throw new ArgumentException("Cannot set a double on a " + type + " value");
        }

        doubleValue = value;
    }

    /// <summary>
    /// Set a binary value.
    /// </summary>
    public void SetBinaryValue(BytesRef value)
    {
        if (type != Type.BINARY)
        {
            throw new ArgumentException("Cannot set a binary value on a " + type + " value");
        }

        binaryValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Set a data input value.
    /// </summary>
    public void SetDataInputValue(StoredFieldDataInput value)
    {
        if (type != Type.DATA_INPUT)
        {
            throw new ArgumentException("Cannot set a data input value on a " + type + " value");
        }

        dataInput = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Set a string value.
    /// </summary>
    public void SetStringValue(string value)
    {
        if (type != Type.STRING)
        {
            throw new ArgumentException("Cannot set a string value on a " + type + " value");
        }

        stringValue = Objects.RequireNonNull(value);
    }

    /// <summary>
    /// Retrieve an integer value.
    /// </summary>
    public int GetIntValue()
    {
        if (type != Type.INTEGER)
        {
            throw new ArgumentException("Cannot get an integer on a " + type + " value");
        }

        return intValue;
    }

    /// <summary>
    /// Retrieve a long value.
    /// </summary>
    public long GetLongValue()
    {
        if (type != Type.LONG)
        {
            throw new ArgumentException("Cannot get a long on a " + type + " value");
        }

        return longValue;
    }

    /// <summary>
    /// Retrieve a float value.
    /// </summary>
    public float GetFloatValue()
    {
        if (type != Type.FLOAT)
        {
            throw new ArgumentException("Cannot get a float on a " + type + " value");
        }

        return floatValue;
    }

    /// <summary>
    /// Retrieve a double value.
    /// </summary>
    public double GetDoubleValue()
    {
        if (type != Type.DOUBLE)
        {
            throw new ArgumentException("Cannot get a double on a " + type + " value");
        }

        return doubleValue;
    }

    /// <summary>
    /// Retrieve a binary value.
    /// </summary>
    public BytesRef GetBinaryValue()
    {
        if (type != Type.BINARY)
        {
            throw new ArgumentException("Cannot get a binary value on a " + type + " value");
        }

        return binaryValue;
    }

    /// <summary>
    /// Retrieve a data input value.
    /// </summary>
    public StoredFieldDataInput GetDataInputValue()
    {
        if (type != Type.DATA_INPUT)
        {
            throw new ArgumentException("Cannot get a data input value on a " + type + " value");
        }

        return dataInput;
    }

    /// <summary>
    /// Retrieve a string value.
    /// </summary>
    public string GetStringValue()
    {
        if (type != Type.STRING)
        {
            throw new ArgumentException("Cannot get a string value on a " + type + " value");
        }

        return stringValue;
    }
}
