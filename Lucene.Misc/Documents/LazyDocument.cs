using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Misc.Documents;

/// <summary>
/// Defers actually loading a field's value until you ask for it. You must not use the returned Field
/// instances after the provided reader has been closed.
/// </summary>
/// <remarks>See <c>GetField</c></remarks>
public class LazyDocument
{
    private readonly IndexReader reader;
    private readonly int docID;
    // null until first field is loaded
    private Document doc;
    private IntObjectHashMap<IList<LazyField>> fields = new IntObjectHashMap<IList<LazyField>>();
    private HashSet<string> fieldNames = new HashSet<string>();
    public LazyDocument(IndexReader reader, int docID)
    {
        this.reader = reader;
        this.docID = docID;
    }

    /// <summary>
    /// <para>
    /// Creates a StorableField whose value will be lazy loaded if and when it is used.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> This method must be called once for each value of the field name specified in
    /// sequence that the values exist. This method may not be used to generate multiple, lazy,
    /// StorableField instances referring to the same underlying StorableField instance.
    /// </para>
    /// <para>
    /// The lazy loading of field values from all instances of StorableField objects returned by
    /// this method are all backed by a single StoredDocument per LazyDocument instance.
    /// </para>
    /// </summary>
    public virtual IIndexableField GetField(FieldInfo fieldInfo)
    {
        fieldNames.Add(fieldInfo.name);
        IList<LazyField> values = fields[fieldInfo.number];
        if (null == values)
        {
            values = new List<LazyField>();
            fields.Put(fieldInfo.number, values);
        }

        LazyField value = new LazyField(this, fieldInfo.name, fieldInfo.number);
        values.Add(value);
        lock (this)
        {
            // edge case: if someone asks this LazyDoc for more LazyFields
            // after other LazyFields from the same LazyDoc have been
            // actuallized, we need to force the doc to be re-fetched
            // so the new LazyFields are also populated.
            doc = null;
        }

        return value;
    }

    /// <summary>
    /// non-private for test only access
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal virtual Document GetDocument()
    {
        lock (this)
        {
            if (doc == null)
            {
                try
                {
                    doc = reader.StoredFields().Document(docID, fieldNames);
                }
                catch (IOException ioe)
                {
                    throw new InvalidOperationException("unable to load document", ioe);
                }
            }

            return doc;
        }
    }

    // :TODO: synchronize to prevent redundant copying? (sync per field name?)
    private void FetchRealValues(string name, int fieldNum)
    {
        Document d = GetDocument();
        IList<LazyField> lazyValues = fields[fieldNum];
        IIndexableField[] realValues = d.GetFields(name);
        if (Asserts.Enabled && !(realValues.Length <= lazyValues.Count))
            throw new InvalidOperationException("More lazy values then real values for field: " + name);
        for (int i = 0; i < lazyValues.Count; i++)
        {
            LazyField f = lazyValues[i];
            if (null != f)
            {
                f.realValue = realValues[i];
            }
        }
    }

    /// <summary>
    /// Lazy-loaded field
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public class LazyField : IIndexableField
    {
        private string name;
        private int fieldNum;
        internal volatile IIndexableField realValue = null;
        internal LazyField(LazyDocument pclass, string name, int fieldNum)
        {
            this.pclass = pclass;
            this.name = name;
            this.fieldNum = fieldNum;
        }

        /// <summary>
        /// non-private for test only access
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        public virtual bool HasBeenLoaded()
        {
            return null != realValue;
        }

        private IIndexableField GetRealValue()
        {
            if (null == realValue)
            {
                this.pclass.FetchRealValues(name, fieldNum);
            }

            if (Asserts.Enabled && !HasBeenLoaded())
                throw new InvalidOperationException("field value was not lazy loaded");
            if (Asserts.Enabled && !realValue.Name().Equals(Name()))
                throw new InvalidOperationException("realvalue name != name: " + realValue.Name() + " != " + Name());
            return realValue;
        }

        public virtual string Name()
        {
            return name;
        }

        public virtual BytesRef BinaryValue()
        {
            return GetRealValue().BinaryValue();
        }

        public virtual string StringValue()
        {
            return GetRealValue().StringValue();
        }

        public virtual TextReader ReaderValue()
        {
            return GetRealValue().ReaderValue();
        }

        public virtual Number NumericValue()
        {
            return GetRealValue().NumericValue();
        }

        public virtual IIndexableFieldType FieldType()
        {
            return GetRealValue().FieldType();
        }

        public virtual TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return GetRealValue().TokenStream(analyzer, reuse);
        }

        public virtual StoredValue StoredValue()
        {
            return GetRealValue().StoredValue();
        }

        public virtual InvertableType? InvertableType()
        {
            return GetRealValue().InvertableType();
        }

        private readonly LazyDocument pclass;
    }
}
