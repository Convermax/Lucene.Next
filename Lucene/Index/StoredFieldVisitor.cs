namespace Lucene.Index;

/// <summary>
/// <para>
/// Expert: provides a low-level means of accessing the stored field values in an index. See <see cref="StoredFields.VisitDocument(int, StoredFieldVisitor)"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: a <c>StoredFieldVisitor</c> implementation should not try to load or visit other
/// stored documents in the same reader because the implementation of stored fields for most codecs
/// is not reentrant and you will see strange exceptions as a result.
/// </para>
/// <para>
/// See <see cref="Lucene.Documents.DocumentStoredFieldVisitor"/>, which is a <c>StoredFieldVisitor</c> that builds
/// the <see cref="Lucene.Documents.Document"/> containing all stored fields. This is used by <see cref="StoredFields.GetDocument(int)"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class StoredFieldVisitor
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldVisitor()
    {
    }

    /// <summary>
    /// Expert: Process a binary field directly from the <see cref="StoredFieldDataInput"/>. Implementors of
    /// this method must read <c>StoredFieldDataInput#length</c> bytes from the given <see cref="StoredFieldDataInput"/>. The default implementation reads all bytes in a newly created byte array
    /// and calls <see cref="BinaryField(FieldInfo, byte[])"/>.
    /// </summary>
    /// <param name="value">the stored field data input.</param>
    public virtual void BinaryField(FieldInfo fieldInfo, StoredFieldDataInput value)
    {
        int length = value.Length;
        byte[] data = new byte[length];
        value.GetDataInput().ReadBytes(data, 0, value.Length);
        BinaryField(fieldInfo, data);
    }

    /// <summary>
    /// Process a binary field.
    /// </summary>
    /// <param name = "value">newly allocated byte array with the binary contents.</param>
    public virtual void BinaryField(FieldInfo fieldInfo, byte[] value)
    {
    }

    /// <summary>
    /// Process a string field.
    /// </summary>
    public virtual void StringField(FieldInfo fieldInfo, string value)
    {
    }

    /// <summary>
    /// Process an int numeric field.
    /// </summary>
    public virtual void IntField(FieldInfo fieldInfo, int value)
    {
    }

    /// <summary>
    /// Process a long numeric field.
    /// </summary>
    public virtual void LongField(FieldInfo fieldInfo, long value)
    {
    }

    /// <summary>
    /// Process a float numeric field.
    /// </summary>
    public virtual void FloatField(FieldInfo fieldInfo, float value)
    {
    }

    /// <summary>
    /// Process a double numeric field.
    /// </summary>
    public virtual void DoubleField(FieldInfo fieldInfo, double value)
    {
    }

    /// <summary>
    /// Hook before processing a field. Before a field is processed, this method is invoked so that
    /// subclasses can return a <see cref="Status"/> representing whether they need that particular field or
    /// not, or to stop processing entirely.
    /// </summary>
    public abstract Status NeedsField(FieldInfo fieldInfo);
    /// <summary>
    /// Enumeration of possible return values for <see cref="NeedsField"/>.
    /// </summary>
    public enum Status
    {
        /// <summary>
        /// YES: the field should be visited.
        /// </summary>
        Yes,
        /// <summary>
        /// NO: don't visit this field, but continue processing fields for this document.
        /// </summary>
        No,
        /// <summary>
        /// STOP: don't visit this field and stop processing any other fields for this document.
        /// </summary>
        Stop
    }
}
