using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// An <see cref="LeafReader"/> which reads multiple, parallel indexes. Each index added must have the same
/// number of documents, but typically each contains different fields. Deletions are taken from the
/// first reader. Each document contains the union of the fields of all documents with the same
/// document number. When searching, matches for a query term are from the first index added that has
/// the field.
/// </para>
/// <para>
/// This is useful, e.g., with collections that have large fields which change rarely and small
/// fields that change more frequently. The smaller fields may be re-indexed in a new index and both
/// indexes may be searched together.
/// </para>
/// <para>
/// <b>Warning:</b> It is up to you to make sure all indexes are created and modified
/// the same way. For example, if you add documents to one index, you need to add the same documents
/// in the same order to the other indexes. <i>Failure to do so will result in undefined
/// behavior</i>.
/// </para>
/// </summary>
public class ParallelLeafReader : LeafReader
{
    private readonly FieldInfos fieldInfos;
    private readonly LeafReader[] parallelReaders, storedFieldsReaders;
    private readonly HashSet<LeafReader> completeReaderSet = Collections.NewSetFromMap<LeafReader, bool>(new IdentityHashMap<LeafReader, bool>());
    private readonly bool closeSubReaders;
    private readonly int maxDoc, numDocs;
    private readonly bool hasDeletions;
    private readonly LeafMetaData metaData;
    private readonly SortedDictionary<string, LeafReader> tvFieldToReader = new TreeMap<string, LeafReader>();
    // TODO needn't sort?
    private readonly SortedDictionary<string, LeafReader> fieldToReader = new TreeMap<string, LeafReader>();
    private readonly Dictionary<string, LeafReader> termsFieldToReader = new Dictionary<string, LeafReader>();
    /// <summary>
    /// Create a ParallelLeafReader based on the provided readers; auto-closes the given readers on
    /// <c>Dispose()</c>.
    /// </summary>
    public ParallelLeafReader(params LeafReader[] readers) : this(true, readers)
    {
    }

    /// <summary>
    /// Create a ParallelLeafReader based on the provided readers.
    /// </summary>
    public ParallelLeafReader(bool closeSubReaders, params LeafReader[] readers) : this(closeSubReaders, readers, readers)
    {
    }

    /// <summary>
    /// Expert: create a ParallelLeafReader based on the provided readers and storedFieldReaders; when
    /// a document is loaded, only storedFieldsReaders will be used.
    /// </summary>
    public ParallelLeafReader(bool closeSubReaders, LeafReader[] readers, LeafReader[] storedFieldsReaders)
    {
        this.closeSubReaders = closeSubReaders;
        if (readers.Length == 0 && storedFieldsReaders.Length > 0)
            throw new ArgumentException("There must be at least one main reader if storedFieldsReaders are used.");
        this.parallelReaders = (LeafReader[])readers.Clone();
        this.storedFieldsReaders = (LeafReader[])storedFieldsReaders.Clone();
        if (parallelReaders.Length > 0)
        {
            LeafReader first = parallelReaders[0];
            this.maxDoc = first.MaxDoc;
            this.numDocs = first.NumDocs;
            this.hasDeletions = first.HasDeletions;
        }
        else
        {
            this.maxDoc = this.numDocs = 0;
            this.hasDeletions = false;
        }

        Collections.AddAll(completeReaderSet, this.parallelReaders);
        Collections.AddAll(completeReaderSet, this.storedFieldsReaders);
        // check compatibility:
        foreach (LeafReader reader in completeReaderSet)
        {
            if (reader.MaxDoc != maxDoc)
            {
                throw new ArgumentException("All readers must have same maxDoc: " + maxDoc + "!=" + reader.MaxDoc);
            }
        }

        string softDeletesField = completeReaderSet.Stream().Map((r) => r.FieldInfos.SoftDeletesField).Filter(Objects.NonNull).FindAny().OrElse(null);
        string parentField = completeReaderSet.Stream().Map((r) => r.FieldInfos.ParentField).Filter(Objects.NonNull).FindAny().OrElse(null);
        // TODO: make this read-only in a cleaner way?
        FieldInfos.Builder builder = new FieldInfos.Builder(new FieldInfos.FieldNumbers(softDeletesField, parentField));
        Sort indexSort = null;
        int createdVersionMajor = -1;
        // build FieldInfos and fieldToReader map:
        foreach (LeafReader reader in this.parallelReaders)
        {
            LeafMetaData leafMetaData = reader.MetaData;
            Sort leafIndexSort = leafMetaData.Sort;
            if (indexSort == null)
            {
                indexSort = leafIndexSort;
            }
            else if (leafIndexSort != null && indexSort.Equals(leafIndexSort) == false)
            {
                throw new ArgumentException("cannot combine LeafReaders that have different index sorts: saw both sort=" + indexSort + " and " + leafIndexSort);
            }

            if (createdVersionMajor == -1)
            {
                createdVersionMajor = leafMetaData.CreatedVersionMajor;
            }
            else if (createdVersionMajor != leafMetaData.CreatedVersionMajor)
            {
                throw new ArgumentException("cannot combine LeafReaders that have different creation versions: saw both version=" + createdVersionMajor + " and " + leafMetaData.CreatedVersionMajor);
            }

            FieldInfos readerFieldInfos = reader.FieldInfos;
            foreach (FieldInfo fieldInfo in readerFieldInfos)
            {
                // NOTE: first reader having a given field "wins":
                if (!fieldToReader.ContainsKey(fieldInfo.Name))
                {
                    builder.Add(fieldInfo, fieldInfo.DocValuesGen);
                    fieldToReader.Put(fieldInfo.Name, reader);
                    // only add these if the reader responsible for that field name is the current:
                    // TODO consider populating 1st leaf with vectors even if the field name has been seen on
                    // a previous leaf
                    if (fieldInfo.HasTermVectors)
                    {
                        tvFieldToReader.Put(fieldInfo.Name, reader);
                    }

                    // TODO consider populating 1st leaf with terms even if the field name has been seen on a
                    // previous leaf
                    if (fieldInfo.IndexOptions != IndexOptions.None)
                    {
                        termsFieldToReader.Put(fieldInfo.Name, reader);
                    }
                }
            }
        }

        if (createdVersionMajor == -1)
        {
            // empty reader
            createdVersionMajor = Version.Latest.Major;
        }

        Version minVersion = Version.Latest;
        bool hasBlocks = false;
        foreach (LeafReader reader in this.parallelReaders)
        {
            Version leafVersion = reader.MetaData.MinVersion;
            hasBlocks |= reader.MetaData.HasBlocks;
            if (leafVersion == null)
            {
                minVersion = null;
                break;
            }
            else if (minVersion.OnOrAfter(leafVersion))
            {
                minVersion = leafVersion;
            }
        }

        fieldInfos = builder.Finish();
        this.metaData = new LeafMetaData(createdVersionMajor, minVersion, indexSort, hasBlocks);
        // do this finally so any Exceptions occurred before don't affect refcounts:
        foreach (LeafReader reader in completeReaderSet)
        {
            if (!closeSubReaders)
            {
                reader.IncRef();
            }
        }
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder("ParallelLeafReader(");
        buffer.AppendJoin(", ", completeReaderSet);
        //for (IEnumerator<LeafReader> iter = completeReaderSet.GetEnumerator(); iter.HasNext();)
        //{
        //    buffer.Append(iter.Next());
        //    if (iter.HasNext())
        //        buffer.Append(", ");
        //}

        return buffer.Append(')').ToString();
    }

    // Single instance of this, per ParallelReader instance
    private sealed class ParallelFields : Fields
    {
        internal readonly SortedDictionary<string, Terms> fields = new TreeMap<string, Terms>();
        internal ParallelFields()
        {
        }

        internal void AddField(string fieldName, Terms terms)
        {
            fields.Put(fieldName, terms);
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
        }

        public override Terms GetTerms(string field)
        {
            return fields.GetValueOrDefault(field);
        }

        public override int Count => fields.Count;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// NOTE: the returned field numbers will likely not correspond to the actual field numbers in
    /// the underlying readers, and codec metadata (<see cref="FieldInfo.GetAttribute(string)"/> will be
    /// unavailable.
    /// </para>
    /// </summary>
    public override FieldInfos FieldInfos => fieldInfos;

    public override IBits LiveDocs
    {
        get
        {
            EnsureOpen();
            return hasDeletions ? parallelReaders[0].LiveDocs : null;
        }
    }

    public override Terms GetTerms(string field)
    {
        EnsureOpen();
        LeafReader? leafReader = termsFieldToReader.GetValueOrDefault(field);
        return leafReader == null ? null : leafReader.GetTerms(field);
    }

    public override int NumDocs
    {
        get
        {
            // Don't call ensureOpen() here (it could affect performance)
            return numDocs;
        }
    }

    public override int MaxDoc
    {
        get
        {
            // Don't call ensureOpen() here (it could affect performance)
            return maxDoc;
        }
    }

    public override StoredFields GetStoredFields()
    {
        EnsureOpen();
        StoredFields[] fields = new StoredFields[storedFieldsReaders.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            fields[i] = storedFieldsReaders[i].GetStoredFields();
        }

        return new AnonymousStoredFields(fields);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Prefetch(int docID)
        {
            foreach (StoredFields reader in fields)
            {
                reader.Prefetch(docID);
            }
        }

        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
            foreach (StoredFields reader in fields)
            {
                reader.VisitDocument(docID, visitor);
            }
        }

        private readonly StoredFields[] fields;
        public AnonymousStoredFields(StoredFields[] fields)
        {
            this.fields = fields;
        }
    }

    public override ICacheHelper CoreCacheHelper
    {
        get
        {
            // ParallelReader instances can be short-lived, which would make caching trappy
            // so we do not cache on them, unless they wrap a single reader in which
            // case we delegate
            if (parallelReaders.Length == 1 && storedFieldsReaders.Length == 1 && parallelReaders[0] == storedFieldsReaders[0])
            {
                return parallelReaders[0].CoreCacheHelper;
            }

            return null;
        }
    }

    public override ICacheHelper ReaderCacheHelper
    {
        get
        {
            // ParallelReader instances can be short-lived, which would make caching trappy
            // so we do not cache on them, unless they wrap a single reader in which
            // case we delegate
            if (parallelReaders.Length == 1 && storedFieldsReaders.Length == 1 && parallelReaders[0] == storedFieldsReaders[0])
            {
                return parallelReaders[0].ReaderCacheHelper;
            }

            return null;
        }
    }

    public override TermVectors GetTermVectors()
    {
        EnsureOpen();
        Dictionary<LeafReader, TermVectors> readerToTermVectors = new IdentityHashMap<LeafReader, TermVectors>();
        foreach (LeafReader reader in parallelReaders)
        {
            if (reader.FieldInfos.HasTermVectors)
            {
                TermVectors termVectors = reader.GetTermVectors();
                readerToTermVectors.Put(reader, termVectors);
            }
        }

        return new AnonymousTermVectors(readerToTermVectors);
    }

    private sealed class AnonymousTermVectors : TermVectors
    {
        public override void Prefetch(int docID)
        {
            // Prefetch all vectors. Note that this may be wasteful if the consumer doesn't need to read
            // all the fields but we have no way to know what fields the consumer needs.
            foreach (TermVectors termVectors in readerToTermVectors.Values())
            {
                termVectors.Prefetch(docID);
            }
        }

        public override Fields Get(int docID)
        {
            ParallelFields fields = null;
            // Step 2: Fetch all term vectors once per reader
            foreach (KeyValuePair<LeafReader, TermVectors> entry in readerToTermVectors.GetEntrySet())
            {
                TermVectors termVectors = entry.GetValue();
                // Fetch all fields at once
                Fields docFields = termVectors[docID];
                if (docFields != null)
                {
                    if (fields == null)
                    {
                        fields = new ParallelFields();
                    }

                    // Step 3: Aggregate only required fields
                    foreach (string fieldName in docFields)
                    {
                        Terms vector = docFields.GetTerms(fieldName);
                        if (vector != null)
                        {
                            fields.AddField(fieldName, vector);
                        }
                    }
                }
            }

            return fields;
        }

        private readonly Dictionary<LeafReader, TermVectors> readerToTermVectors;
        public AnonymousTermVectors(Dictionary<LeafReader, TermVectors> readerToTermVectors)
        {
            this.readerToTermVectors = readerToTermVectors;
        }
    }

    protected internal override void DoClose()
    {
        lock (this)
        {
            IOException ioe = null;
            foreach (LeafReader reader in completeReaderSet)
            {
                try
                {
                    if (closeSubReaders)
                    {
                        reader.Dispose();
                    }
                    else
                    {
                        reader.DecRef();
                    }
                }
                catch (IOException e)
                {
                    if (ioe == null)
                        ioe = e;
                }
            }

            // throw the first exception
            if (ioe != null)
                throw ioe;
        }
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetNumericDocValues(field);
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetBinaryDocValues(field);
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetSortedDocValues(field);
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        EnsureOpen();
        LeafReader? reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetSortedNumericDocValues(field);
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        EnsureOpen();
        LeafReader? reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetSortedSetDocValues(field);
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetDocValuesSkipper(field);
    }

    public override NumericDocValues GetNormValues(string field)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        NumericDocValues values = reader == null ? null : reader.GetNormValues(field);
        return values;
    }

    public override PointValues GetPointValues(string fieldName)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(fieldName);
        return reader == null ? null : reader.GetPointValues(fieldName);
    }

    public override FloatVectorValues GetFloatVectorValues(string fieldName)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(fieldName);
        return reader == null ? null : reader.GetFloatVectorValues(fieldName);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        return reader == null ? null : reader.GetFloat16VectorValues(field);
    }

    public override ByteVectorValues GetByteVectorValues(string fieldName)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(fieldName);
        return reader == null ? null : reader.GetByteVectorValues(fieldName);
    }

    public override void SearchNearestVectors(string fieldName, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(fieldName);
        if (reader != null)
        {
            reader.SearchNearestVectors(fieldName, target, knnCollector, acceptDocs);
        }
    }

    public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(field);
        if (reader != null)
        {
            reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        }
    }

    public override void SearchNearestVectors(string fieldName, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        LeafReader reader = fieldToReader.GetValueOrDefault(fieldName);
        if (reader != null)
        {
            reader.SearchNearestVectors(fieldName, target, knnCollector, acceptDocs);
        }
    }

    public override void CheckIntegrity()
    {
        EnsureOpen();
        foreach (LeafReader reader in completeReaderSet)
        {
            reader.CheckIntegrity();
        }
    }

    /// <summary>
    /// Returns the <see cref="Lucene.Index.LeafReader"/>s that were passed on init.
    /// </summary>
    public virtual LeafReader[] ParallelReaders
    {
        get
        {
            EnsureOpen();
            return parallelReaders;
        }
    }

    public override LeafMetaData MetaData => metaData;
}
