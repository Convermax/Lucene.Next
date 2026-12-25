using Lucene.Documents;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs;

/// <summary>
/// Codec API for writing stored fields:
///
/// <list type="number">
/// <item><description>For every document, <c>StartDocument()</c> is called, informing the Codec that a new
///       document has started.</description></item>
/// <item><description><c>writeField</c> is called for each field in the document.</description></item>
/// <item><description>After all documents have been written, <c>Finish(int)</c> is called for
///       verification/sanity-checks.</description></item>
/// <item><description>Finally the writer is closed (<c>Dispose()</c>)</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class StoredFieldsWriter : IDisposable, IAccountable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldsWriter()
    {
    }

    /// <summary>
    /// Called before writing the stored fields of the document. <c>writeField</c> will be called for
    /// each stored field. Note that this is called even if the document has no stored fields.
    /// </summary>
    public abstract void StartDocument();
    /// <summary>
    /// Called when a document and all its fields have been added.
    /// </summary>
    public virtual void FinishDocument()
    {
    }

    /// <summary>
    /// Writes a stored int value.
    /// </summary>
    public abstract void WriteField(FieldInfo info, int value);
    /// <summary>
    /// Writes a stored long value.
    /// </summary>
    public abstract void WriteField(FieldInfo info, long value);
    /// <summary>
    /// Writes a stored float value.
    /// </summary>
    public abstract void WriteField(FieldInfo info, float value);
    /// <summary>
    /// Writes a stored double value.
    /// </summary>
    public abstract void WriteField(FieldInfo info, double value);
    /// <summary>
    /// Writes a stored binary value from a <see cref="StoredFieldDataInput"/>.
    /// </summary>
    public virtual void WriteField(FieldInfo info, StoredFieldDataInput value)
    {
        int length = value.Length;
        byte[] bytes = new byte[length];
        value.GetDataInput().ReadBytes(bytes, 0, length);
        WriteField(info, new BytesRef(bytes, 0, length));
    }

    /// <summary>
    /// Writes a stored binary value.
    /// </summary>
    public abstract void WriteField(FieldInfo info, BytesRef value);
    /// <summary>
    /// Writes a stored String value.
    /// </summary>
    public abstract void WriteField(FieldInfo info, string value);
    /// <summary>
    /// Called before <see cref="Dispose()"/>, passing in the number of documents that were written. Note that
    /// this is intentionally redundant (equivalent to the number of calls to <see cref="StartDocument()"/>,
    /// but a Codec should check that this is the case to detect the JRE bug described in LUCENE-1282.
    /// </summary>
    public abstract void Finish(int numDocs);
    private class StoredFieldsMergeSub : DocIDMerger<StoredFieldsMergeSub>.Sub
    {
        internal readonly StoredFieldsReader reader;
        private readonly int maxDoc;
        internal readonly MergeVisitor visitor;
        internal int docID = -1;
        public StoredFieldsMergeSub(MergeVisitor visitor, MergeState.DocMap docMap, StoredFieldsReader reader, int maxDoc) : base(docMap)
        {
            this.maxDoc = maxDoc;
            this.reader = reader;
            this.visitor = visitor;
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == maxDoc)
            {
                return NoMoreDocs;
            }
            else
            {
                return docID;
            }
        }
    }

    /// <summary>
    /// Merges in the stored fields from the readers in <c>mergeState</c>. The default
    /// implementation skips over deleted documents, and uses <see cref="StartDocument()"/>, <c>writeField</c>, and <see cref="Finish(int)"/>, returning the number of documents that were written.
    /// Implementations can override this method for more sophisticated merging (bulk-byte copying,
    /// etc).
    /// </summary>
    public virtual int Merge(MergeState mergeState)
    {
        IList<StoredFieldsMergeSub> subs = new List<StoredFieldsMergeSub>();
        for (int i = 0; i < mergeState.StoredFieldsReaders.Length; i++)
        {
            StoredFieldsReader storedFieldsReader = mergeState.StoredFieldsReaders[i];
            mergeState.CheckAborted();
            storedFieldsReader.CheckIntegrity(mergeState.OneMerge);
            subs.Add(new StoredFieldsMergeSub(new MergeVisitor(this, mergeState, i), mergeState.DocMaps[i], storedFieldsReader, mergeState.MaxDocs[i]));
        }

        DocIDMerger<StoredFieldsMergeSub> docIDMerger = DocIDMerger<StoredFieldsMergeSub>.Of(subs, mergeState.NeedsIndexSort);
        int docCount = 0;
        while (true)
        {
            StoredFieldsMergeSub sub = docIDMerger.Next();
            if (sub == null)
            {
                break;
            }

            if (Asserts.Enabled && !(sub.MappedDocID == docCount))
                throw new InvalidOperationException("sub.mappedDocID==docCount");
            StartDocument();
            sub.reader.VisitDocument(sub.docID, sub.visitor);
            FinishDocument();
            docCount++;
        }

        Finish(docCount);
        return docCount;
    }

    /// <summary>
    /// <para>
    /// A visitor that adds every field it sees.
    /// </para>
    /// <para>
    /// Use like this:
    /// </para>
    /// <code>
    /// MergeVisitor visitor = new MergeVisitor(mergeState, readerIndex);
    /// for (...) {
    ///   startDocument();
    ///   storedFieldsReader.document(docID, visitor);
    ///   finishDocument();
    /// }
    /// </code>
    /// </summary>
    protected class MergeVisitor : StoredFieldVisitor
    {
        internal StoredValue storedValue;
        internal FieldInfo currentField;
        internal FieldInfos remapper;
        /// <summary>
        /// Create new merge visitor.
        /// </summary>
        public MergeVisitor(StoredFieldsWriter pclass, MergeState mergeState, int readerIndex)
        {
            // if field numbers are aligned, we can save hash lookups
            // on every field access. Otherwise, we need to lookup
            this.pclass = pclass;
            // fieldname each time, and remap to a new number.
            foreach (FieldInfo fi in mergeState.FieldInfos[readerIndex])
            {
                FieldInfo other = mergeState.MergeFieldInfos.GetFieldInfo(fi.Number);
                if (other == null || !other.Name.Equals(fi.Name))
                {
                    remapper = mergeState.MergeFieldInfos;
                    break;
                }
            }
        }

        public override void BinaryField(FieldInfo fieldInfo, StoredFieldDataInput value)
        {
            this.pclass.WriteField(Remap(fieldInfo), value);
        }

        public override void BinaryField(FieldInfo fieldInfo, byte[] value)
        {
            this.pclass.// TODO: can we avoid new BR here?
            WriteField(Remap(fieldInfo), new BytesRef(value));
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            this.pclass.WriteField(Remap(fieldInfo), Objects.RequireNonNull(value, "String value should not be null"));
        }

        public override void IntField(FieldInfo fieldInfo, int value)
        {
            this.pclass.WriteField(Remap(fieldInfo), value);
        }

        public override void LongField(FieldInfo fieldInfo, long value)
        {
            this.pclass.WriteField(Remap(fieldInfo), value);
        }

        public override void FloatField(FieldInfo fieldInfo, float value)
        {
            this.pclass.WriteField(Remap(fieldInfo), value);
        }

        public override void DoubleField(FieldInfo fieldInfo, double value)
        {
            this.pclass.WriteField(Remap(fieldInfo), value);
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            return Status.Yes;
        }

        private FieldInfo Remap(FieldInfo field)
        {
            if (remapper != null)
            {
                // field numbers are not aligned, we need to remap to the new field number
                return remapper.GetFieldInfo(field.Name);
            }
            else
            {
                return field;
            }
        }

        private readonly StoredFieldsWriter pclass;
    }

    public abstract void Dispose();
    public abstract long RamBytesUsed { get; }
}
