using Org.Apache.Lucene.Index;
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
public class DocumentStoredFieldVisitor : StoredFieldVisitor
{
    private readonly Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
    private readonly HashSet<string> fieldsToAdd;
    /// <summary>
    /// Load only fields named in the provided <code>Set&lt;String&gt;</code>.
    /// </summary>
    /// <param name = "fieldsToAdd">Set of fields to load, or <code>null</code> (all fields).</param>
    public DocumentStoredFieldVisitor(HashSet<string> fieldsToAdd)
    {
        this.fieldsToAdd = fieldsToAdd;
    }

    /// <summary>
    /// Load only fields named in the provided fields.
    /// </summary>
    public DocumentStoredFieldVisitor(params string[] fields)
    {
        fieldsToAdd = new HashSet(Arrays.AsList(fields));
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
    /// <returns>{@link Document} populated with stored fields. Note that only the stored information in
    ///     the field instances is valid, data such as indexing options, term vector options, etc is
    ///     not set.</returns>
    public virtual Org.Apache.Lucene.Document.Document GetDocument()
    {
        return doc;
    }
}