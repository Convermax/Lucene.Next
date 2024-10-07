using Lucene.Index;
// javadocs
using Lucene.Search;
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
public class StoredField : Lucene.Document.Field
{
    /// <summary>
    /// Type for a stored-only field.
    /// </summary>
    public static readonly FieldType TYPE;
    static StoredField()
    {
        TYPE = new FieldType();
        TYPE.SetStored(true);
        TYPE.Freeze();
    }

    /// <summary>
    /// Expert: allows you to customize the {@link FieldType}.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "type">custom {@link FieldType} for this field</param>
    /// <exception cref = "IllegalArgumentException">if the field name or type is null.</exception>
    protected StoredField(string name, FieldType type) : base(name, type)
    {
    }

    /// <summary>
    /// Expert: allows you to customize the {@link FieldType}.
    /// 
    /// <p>NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "bytes">byte array pointing to binary content (not copied)</param>
    /// <param name = "type">custom {@link FieldType} for this field</param>
    /// <exception cref = "IllegalArgumentException">if the field name, value or type is null.</exception>
    public StoredField(string name, BytesRef bytes, FieldType type) : base(name, bytes, type)
    {
    }

    /// <summary>
    /// Create a stored-only field with the given binary value.
    /// 
    /// <p>NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">byte array pointing to binary content (not copied)</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, byte[] value) : base(name, value, TYPE)
    {
    }

    /// <summary>
    /// Create a stored-only field with the given binary value.
    /// 
    /// <p>NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">byte array pointing to binary content (not copied)</param>
    /// <param name = "offset">starting position of the byte array</param>
    /// <param name = "length">valid length of the byte array</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, byte[] value, int offset, int length) : base(name, value, offset, length, TYPE)
    {
    }

    /// <summary>
    /// Create a stored-only field with the given binary value.
    /// 
    /// <p>NOTE: the provided BytesRef is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">BytesRef pointing to binary content (not copied)</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, BytesRef value) : base(name, value, TYPE)
    {
    }

    /// <summary>
    /// Create a stored-only field with the given data input value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">BytesRef pointing to binary content (not copied)</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, StoredFieldDataInput value) : base(name, TYPE)
    {
        if (value == null)
        {
            throw new ArgumentException("store field data input must not be null");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given string value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">string value</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StoredField(string name, string value) : base(name, CharBuffer.Wrap(value), TYPE)
    {
    }

    /// <summary>
    /// Expert: allows you to customize the {@link FieldType}.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">string value</param>
    /// <param name = "type">custom {@link FieldType} for this field</param>
    /// <exception cref = "IllegalArgumentException">if the field name, value or type is null.</exception>
    public StoredField(string name, string value, FieldType type) : base(name, CharBuffer.Wrap(value), type)
    {
    }

    /// <summary>
    /// Expert: allows you to customize the {@link FieldType}.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">CharSequence value</param>
    /// <param name = "type">custom {@link FieldType} for this field</param>
    /// <exception cref = "IllegalArgumentException">if the field name, value or type is null.</exception>
    public StoredField(string name, ICharSequence value, FieldType type) : base(name, value, type)
    {
    }

    // TODO: not great but maybe not a big problem?
    /// <summary>
    /// Create a stored-only field with the given integer value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">integer value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null.</exception>
    public StoredField(string name, int value) : base(name, TYPE)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given float value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">float value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null.</exception>
    public StoredField(string name, float value) : base(name, TYPE)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given long value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">long value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null.</exception>
    public StoredField(string name, long value) : base(name, TYPE)
    {
        fieldsData = value;
    }

    /// <summary>
    /// Create a stored-only field with the given double value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">double value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null.</exception>
    public StoredField(string name, double value) : base(name, TYPE)
    {
        fieldsData = value;
    }
}