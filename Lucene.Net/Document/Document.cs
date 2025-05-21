using Org.Apache.Lucene.Index;
// for javadoc
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Document;
public sealed class Document : IEnumerable<IndexableField>
{
    private readonly IList<IndexableField> fields = new List();
    /// <summary>
    /// Constructs a new document with no fields.
    /// </summary>
    public Document()
    {
    }

    public IEnumerator<IndexableField> GetEnumerator()
    {
        return fields.GetEnumerator();
    }

    /// <summary>
    /// Adds a field to a document. Several fields may be added with the same name. In this case, if
    /// the fields are indexed, their text is treated as though appended for the purposes of search.
    /// 
    /// <p>Note that add like the removeField(s) methods only makes sense prior to adding a document to
    /// an index. These methods cannot be used to change the content of an existing index! In order to
    /// achieve this, a document has to be deleted from an index and a new changed version of that
    /// document has to be added.
    /// </summary>
    public void Add(IndexableField field)
    {
        fields.Add(field);
    }

    /// <summary>
    /// Removes field with the specified name from the document. If multiple fields exist with this
    /// name, this method removes the first field that has been added. If there is no field with the
    /// specified name, the document remains unchanged.
    /// 
    /// <p>Note that the removeField(s) methods like the add method only make sense prior to adding a
    /// document to an index. These methods cannot be used to change the content of an existing index!
    /// In order to achieve this, a document has to be deleted from an index and a new changed version
    /// of that document has to be added.
    /// </summary>
    public void RemoveField(string name)
    {
        IEnumerator<IndexableField> it = fields.GetEnumerator();
        while (it.HasNext())
        {
            IndexableField field = it.Next();
            if (field.Name().Equals(name))
            {
                it.Remove();
                return;
            }
        }
    }

    /// <summary>
    /// Removes all fields with the given name from the document. If there is no field with the
    /// specified name, the document remains unchanged.
    /// 
    /// <p>Note that the removeField(s) methods like the add method only make sense prior to adding a
    /// document to an index. These methods cannot be used to change the content of an existing index!
    /// In order to achieve this, a document has to be deleted from an index and a new changed version
    /// of that document has to be added.
    /// </summary>
    public void RemoveFields(string name)
    {
        IEnumerator<IndexableField> it = fields.GetEnumerator();
        while (it.HasNext())
        {
            IndexableField field = it.Next();
            if (field.Name().Equals(name))
            {
                it.Remove();
            }
        }
    }

    /// <summary>
    /// Returns an array of byte arrays for of the fields that have the name specified as the method
    /// parameter. This method returns an empty array when there are no matching fields. It never
    /// returns null.
    /// </summary>
    /// <param name = "name">the name of the field</param>
    /// <returns>a <code>BytesRef[]</code> of binary field values</returns>
    public BytesRef[] GetBinaryValues(string name)
    {
        IList<BytesRef> result = new List();
        foreach (IndexableField field in fields)
        {
            if (field.Name().Equals(name))
            {
                BytesRef bytes = field.BinaryValue();
                if (bytes != null)
                {
                    result.Add(bytes);
                }
            }
        }

        return result.ToArray(new BytesRef[result.Count]);
    }

    /// <summary>
    /// Returns an array of bytes for the first (or only) field that has the name specified as the
    /// method parameter. This method will return <code>null</code> if no binary fields with the
    /// specified name are available. There may be non-binary fields with the same name.
    /// </summary>
    /// <param name = "name">the name of the field.</param>
    /// <returns>a <code>BytesRef</code> containing the binary field value or <code>null</code></returns>
    public BytesRef GetBinaryValue(string name)
    {
        foreach (IndexableField field in fields)
        {
            if (field.Name().Equals(name))
            {
                BytesRef bytes = field.BinaryValue();
                if (bytes != null)
                {
                    return bytes;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Returns a field with the given name if any exist in this document, or null. If multiple fields
    /// exists with this name, this method returns the first value added.
    /// </summary>
    public IndexableField GetField(string name)
    {
        foreach (IndexableField field in fields)
        {
            if (field.Name().Equals(name))
            {
                return field;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns an array of {@link IndexableField}s with the given name. This method returns an empty
    /// array when there are no matching fields. It never returns null.
    /// </summary>
    /// <param name = "name">the name of the field</param>
    /// <returns>a <code>Field[]</code> array</returns>
    public IndexableField[] GetFields(string name)
    {
        IList<IndexableField> result = new List();
        foreach (IndexableField field in fields)
        {
            if (field.Name().Equals(name))
            {
                result.Add(field);
            }
        }

        return result.ToArray(new IndexableField[result.Count]);
    }

    /// <summary>
    /// Returns a List of all the fields in a document.
    /// 
    /// <p>Note that fields which are <i>not</i> stored are <i>not</i> available in documents retrieved
    /// from the index, e.g. {@link StoredFields#document(int)}.
    /// </summary>
    /// <returns>an immutable <code>List&lt;Field&gt;</code></returns>
    public IList<IndexableField> GetFields()
    {
        return Collections.UnmodifiableList(fields);
    }

    private static readonly string[] NO_STRINGS = new string[0];
    /// <summary>
    /// Returns an array of values of the field specified as the method parameter. This method returns
    /// an empty array when there are no matching fields. It never returns null. For a numeric {@link
    /// StoredField} it returns the string value of the number. If you want the actual numeric field
    /// instances back, use {@link #getFields}.
    /// </summary>
    /// <param name = "name">the name of the field</param>
    /// <returns>a <code>String[]</code> of field values</returns>
    public string[] GetValues(string name)
    {
        IList<string> result = new List();
        foreach (IndexableField field in fields)
        {
            if (field.Name().Equals(name) && field.StringValue() != null)
            {
                result.Add(field.StringValue());
            }
        }

        if (result.Count == 0)
        {
            return NO_STRINGS;
        }

        return result.ToArray(new string[result.Count]);
    }

    /// <summary>
    /// Returns the string value of the field with the given name if any exist in this document, or
    /// null. If multiple fields exist with this name, this method returns the first value added. If
    /// only binary fields with this name exist, returns null. For a numeric {@link StoredField} it
    /// returns the string value of the number. If you want the actual numeric field instance back, use
    /// {@link #getField}.
    /// </summary>
    public string Get(string name)
    {
        foreach (IndexableField field in fields)
        {
            if (field.Name().Equals(name) && field.StringValue() != null)
            {
                return field.StringValue();
            }
        }

        return null;
    }

    /// <summary>
    /// Prints the fields of a document for human consumption.
    /// </summary>
    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("Document<");
        for (int i = 0; i < fields.Count; i++)
        {
            IndexableField field = fields[i];
            buffer.Append(field.ToString());
            if (i != fields.Count - 1)
            {
                buffer.Append(" ");
            }
        }

        buffer.Append(">");
        return buffer.ToString();
    }

    /// <summary>
    /// Removes all the fields from document.
    /// </summary>
    public void Clear()
    {
        fields.Clear();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public string this[string name]
    {
        get
        {
            return Get(name);
        }
    }
}