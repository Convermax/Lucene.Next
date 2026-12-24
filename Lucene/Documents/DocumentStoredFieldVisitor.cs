using Lucene.Index;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A <see cref="StoredFieldVisitor"/> that creates a <see cref="Document"/> from stored fields.
/// </para>
/// <para>
/// This visitor supports loading all stored fields, or only specific requested fields provided
/// from a <see cref="ISet{T}"/>.
/// </para>
/// <para>
/// This is used by <c>StoredFields.Document(int)</c> to load a document.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DocumentStoredFieldVisitor : StoredFieldVisitor
{
    private readonly Document doc = new Document();
    private readonly ISet<string> fieldsToAdd;
    /// <summary>
    /// Load only fields named in the provided <c>Set&lt;String&gt;</c>.
    /// </summary>
    /// <param name="fieldsToAdd">Set of fields to load, or <c>null</c> (all fields).</param>
    public DocumentStoredFieldVisitor(ISet<string> fieldsToAdd)
    {
        this.fieldsToAdd = fieldsToAdd;
    }

    /// <summary>
    /// Load only fields named in the provided fields.
    /// </summary>
    public DocumentStoredFieldVisitor(params string[] fields)
    {
        fieldsToAdd = new HashSet<string>(Arrays.AsList(fields));
    }

    /// <summary>
    /// Load all stored fields.
    /// </summary>
    public DocumentStoredFieldVisitor()
    {
        this.fieldsToAdd = null;
    }

    public override void BinaryField(FieldInfo fieldInfo, byte[] value)
    {
        doc.Add(new StoredField(fieldInfo.name, value));
    }

    public override void StringField(FieldInfo fieldInfo, string value)
    {
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.SetStoreTermVectors(fieldInfo.HasTermVectors());
        ft.SetOmitNorms(fieldInfo.OmitsNorms());
        ft.SetIndexOptions(fieldInfo.GetIndexOptions());
        doc.Add(new StoredField(fieldInfo.name, Objects.RequireNonNull(value, "String value should not be null"), ft));
    }

    public override void IntField(FieldInfo fieldInfo, int value)
    {
        doc.Add(new StoredField(fieldInfo.name, value));
    }

    public override void LongField(FieldInfo fieldInfo, long value)
    {
        doc.Add(new StoredField(fieldInfo.name, value));
    }

    public override void FloatField(FieldInfo fieldInfo, float value)
    {
        doc.Add(new StoredField(fieldInfo.name, value));
    }

    public override void DoubleField(FieldInfo fieldInfo, double value)
    {
        doc.Add(new StoredField(fieldInfo.name, value));
    }

    public override Status NeedsField(FieldInfo fieldInfo)
    {
        return fieldsToAdd == null || fieldsToAdd.Contains(fieldInfo.name) ? Status.YES : Status.NO;
    }

    /// <summary>
    /// Retrieve the visited document.
    /// </summary>
    /// <returns><see cref="Document"/> populated with stored fields. Note that only the stored information in
    ///     the field instances is valid, data such as indexing options, term vector options, etc is
    ///     not set.</returns>
    public virtual Document GetDocument()
    {
        return doc;
    }
}
