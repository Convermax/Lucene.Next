using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Internal.Hppc;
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
using Number = System.DummyNumber;

namespace Lucene.Misc.Document;
public class LazyDocument
{
    private readonly IndexReader reader;
    private readonly int docID;
    // null until first field is loaded
    private Lucene.Document.Document doc;
    private IntObjectHashMap<IList<LazyField>> fields = new IntObjectHashMap<IList<LazyField>>();
    private HashSet<string> fieldNames = new HashSet<string>();
    public LazyDocument(IndexReader reader, int docID)
    {
        this.reader = reader;
        this.docID = docID;
    }

    /// <summary>
    /// Creates a StorableField whose value will be lazy loaded if and when it is used.
    /// 
    /// <p><b>NOTE:</b> This method must be called once for each value of the field name specified in
    /// sequence that the values exist. This method may not be used to generate multiple, lazy,
    /// StorableField instances referring to the same underlying StorableField instance.
    /// 
    /// <p>The lazy loading of field values from all instances of StorableField objects returned by
    /// this method are all backed by a single StoredDocument per LazyDocument instance.
    /// </summary>
    public virtual IndexableField GetField(FieldInfo fieldInfo)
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
    /// <remarks>@lucene.internal</remarks>
    internal virtual Lucene.Document.Document GetDocument()
    {
        lock (this)
        {
            if (doc == null)
            {
                try
                {
                    doc = reader.StoredFields().Document(docID, fieldNames);
                }
                catch (System.IO.IOException ioe)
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
        Lucene.Document.Document d = GetDocument();
        IList<LazyField> lazyValues = fields[fieldNum];
        IndexableField[] realValues = d.GetFields(name);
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
    /// <remarks>@lucene.internal</remarks>
    public class LazyField : IndexableField
    {
        private string name;
        private int fieldNum;
        internal volatile IndexableField realValue = null;
        public LazyField(LazyDocument pclass, string name, int fieldNum)
        {
            this.pclass = pclass;
            this.name = name;
            this.fieldNum = fieldNum;
        }

        /// <summary>
        /// non-private for test only access
        /// </summary>
        /// <remarks>@lucene.internal</remarks>
        public virtual bool HasBeenLoaded()
        {
            return null != realValue;
        }

        private IndexableField GetRealValue()
        {
            if (null == realValue)
            {
                this.pclass.FetchRealValues(name, fieldNum);
            }

            if (Asserts.Enabled && !(HasBeenLoaded()))
                throw new InvalidOperationException("field value was not lazy loaded");
            if (Asserts.Enabled && !(realValue.Name().Equals(Name())))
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

        public virtual System.IO.TextReader ReaderValue()
        {
            return GetRealValue().ReaderValue();
        }

        public virtual Number NumericValue()
        {
            return GetRealValue().NumericValue();
        }

        public virtual IndexableFieldType FieldType()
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