using System.Collections;
using Lucene.Index;
// for javadoc
using Lucene.Util;
using System.Text;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Documents are the unit of indexing and search.
/// </para>
/// <para>
/// A Document is a set of fields. Each field has a name and a textual value. A field may be
/// stored with the document, in which
/// case it is returned with search hits on the document. Thus each document should typically contain
/// one or more stored fields which uniquely identify it.
/// </para>
/// <para>
/// Note that fields which are <i>not</i> stored are <i>not</i> available in documents
/// retrieved from the index, e.g. with <c>ScoreDoc.Doc</c> or <c>StoredFields.Document(int)</c>.
/// </para>
/// </summary>
public sealed class Document : IEnumerable<IIndexableField>
{
    private readonly List<IIndexableField> fields = new List<IIndexableField>();
    /// <summary>
    /// Constructs a new document with no fields.
    /// </summary>
    public Document()
    {
    }

    public IEnumerator<IIndexableField> GetEnumerator()
    {
        return fields.GetEnumerator();
    }

    /// <summary>
    /// <para>
    /// Adds a field to a document. Several fields may be added with the same name. In this case, if
    /// the fields are indexed, their text is treated as though appended for the purposes of search.
    /// </para>
    /// <para>
    /// Note that add like the removeField(s) methods only makes sense prior to adding a document to
    /// an index. These methods cannot be used to change the content of an existing index! In order to
    /// achieve this, a document has to be deleted from an index and a new changed version of that
    /// document has to be added.
    /// </para>
    /// </summary>
    public void Add(IIndexableField field)
    {
        fields.Add(field);
    }

    /// <summary>
    /// <para>
    /// Removes field with the specified name from the document. If multiple fields exist with this
    /// name, this method removes the first field that has been added. If there is no field with the
    /// specified name, the document remains unchanged.
    /// </para>
    /// <para>
    /// Note that the removeField(s) methods like the add method only make sense prior to adding a
    /// document to an index. These methods cannot be used to change the content of an existing index!
    /// In order to achieve this, a document has to be deleted from an index and a new changed version
    /// of that document has to be added.
    /// </para>
    /// </summary>
    public void RemoveField(string name)
    {
        IEnumerator<IIndexableField> it = fields.GetEnumerator();
        while (it.MoveNext())
        {
            IIndexableField field = it.Current;
            if (field.Name().Equals(name))
            {
                fields.Remove(field);
                //it.Remove();
                return;
            }
        }
    }

    /// <summary>
    /// <para>
    /// Removes all fields with the given name from the document. If there is no field with the
    /// specified name, the document remains unchanged.
    /// </para>
    /// <para>
    /// Note that the removeField(s) methods like the add method only make sense prior to adding a
    /// document to an index. These methods cannot be used to change the content of an existing index!
    /// In order to achieve this, a document has to be deleted from an index and a new changed version
    /// of that document has to be added.
    /// </para>
    /// </summary>
    public void RemoveFields(string name)
    {
        fields.RemoveIf<IIndexableField>((field) => field.Name().Equals(name));
    }

    /// <summary>
    /// Returns an array of byte arrays for of the fields that have the name specified as the method
    /// parameter. This method returns an empty array when there are no matching fields. It never
    /// returns null.
    /// </summary>
    /// <param name="name">the name of the field</param>
    /// <returns>a <c>BytesRef[]</c> of binary field values</returns>
    public BytesRef[] GetBinaryValues(string name)
    {
        IList<BytesRef> result = new List<BytesRef>();
        foreach (IIndexableField field in fields)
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

        return result.ToArray();
    }

    /// <summary>
    /// Returns an array of bytes for the first (or only) field that has the name specified as the
    /// method parameter. This method will return <c>null</c> if no binary fields with the
    /// specified name are available. There may be non-binary fields with the same name.
    /// </summary>
    /// <param name="name">the name of the field.</param>
    /// <returns>a <c>BytesRef</c> containing the binary field value or <c>null</c></returns>
    public BytesRef GetBinaryValue(string name)
    {
        foreach (IIndexableField field in fields)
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
    public IIndexableField GetField(string name)
    {
        foreach (IIndexableField field in fields)
        {
            if (field.Name().Equals(name))
            {
                return field;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns an array of <see cref="IIndexableField"/>s with the given name. This method returns an empty
    /// array when there are no matching fields. It never returns null.
    /// </summary>
    /// <param name="name">the name of the field</param>
    /// <returns>a <c>Field[]</c> array</returns>
    public IIndexableField[] GetFields(string name)
    {
        IList<IIndexableField> result = new List<IIndexableField>();
        foreach (IIndexableField field in fields)
        {
            if (field.Name().Equals(name))
            {
                result.Add(field);
            }
        }

        return result.ToArray();
    }

    /// <summary>
    /// <para>
    /// Returns a List of all the fields in a document.
    /// </para>
    /// <para>
    /// Note that fields which are <i>not</i> stored are <i>not</i> available in documents retrieved
    /// from the index, e.g. <c>StoredFields.Document(int)</c>.
    /// </para>
    /// </summary>
    /// <returns>an immutable <c>List&lt;Field&gt;</c></returns>
    public IList<IIndexableField> GetFields()
    {
        return Collections.UnmodifiableList(fields);
    }

    private static readonly string[] NO_STRINGS = new string[0];
    /// <summary>
    /// Returns an array of values of the field specified as the method parameter. This method returns
    /// an empty array when there are no matching fields. It never returns null. For a numeric <see cref="StoredField"/> it returns the string value of the number. If you want the actual numeric field
    /// instances back, use <see cref="GetFields()"/>.
    /// </summary>
    /// <param name="name">the name of the field</param>
    /// <returns>a <c>String[]</c> of field values</returns>
    public string[] GetValues(string name, StringComparison comparison = StringComparison.Ordinal)
    {
        IList<string> result = new List<string>();
        foreach (IIndexableField field in fields)
        {
            if (field.Name().Equals(name, comparison) && field.StringValue() != null)
            {
                result.Add(field.StringValue());
            }
        }

        if (result.Count == 0)
        {
            return NO_STRINGS;
        }

        return result.ToArray();
    }

    /// <summary>
    /// Returns the string value of the field with the given name if any exist in this document, or
    /// null. If multiple fields exist with this name, this method returns the first value added. If
    /// only binary fields with this name exist, returns null. For a numeric <see cref="StoredField"/> it
    /// returns the string value of the number. If you want the actual numeric field instance back, use
    /// <see cref="GetField"/>.
    /// </summary>
    public string Get(string name, StringComparison comparison = StringComparison.Ordinal)
    {
        foreach (IIndexableField field in fields)
        {
            if (field.Name().Equals(name, comparison) && field.StringValue() != null)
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
            IIndexableField field = fields[i];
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

    IEnumerator IEnumerable.GetEnumerator()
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
