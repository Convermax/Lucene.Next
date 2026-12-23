using static Lucene.Index.FieldInfo;
using Lucene.Internal.Hppc;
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

namespace Lucene.Index;
public class FieldInfos : IEnumerable<FieldInfo>
{
    /// <summary>
    /// An instance without any fields.
    /// </summary>
    public static readonly FieldInfos EMPTY = new FieldInfos(new FieldInfo[0]);
    private readonly bool hasFreq;
    private readonly bool hasPostings;
    private readonly bool hasProx;
    private readonly bool hasPayloads;
    private readonly bool hasOffsets;
    private readonly bool hasTermVectors;
    private readonly bool hasNorms;
    private readonly bool hasDocValues;
    private readonly bool hasPointValues;
    private readonly bool hasVectorValues;
    private readonly string softDeletesField;
    private readonly string parentField;
    // used only by fieldInfo(int)
    private readonly FieldInfo[] byNumber;
    private readonly Dictionary<string, FieldInfo> byName;
    /// <summary>
    /// Iterator in ascending order of field number.
    /// </summary>
    private readonly ICollection<FieldInfo> values;
    /// <summary>
    /// Constructs a new FieldInfos from an array of FieldInfo objects. The array can be used directly
    /// as the backing structure.
    /// </summary>
    public FieldInfos(FieldInfo[] infos)
    {
        bool hasTermVectors = false;
        bool hasPostings = false;
        bool hasProx = false;
        bool hasPayloads = false;
        bool hasOffsets = false;
        bool hasFreq = false;
        bool hasNorms = false;
        bool hasDocValues = false;
        bool hasPointValues = false;
        bool hasVectorValues = false;
        string softDeletesField = null;
        string parentField = null;
        byName = new Dictionary<string, FieldInfo>(infos.Length);
        int maxFieldNumber = -1;
        bool fieldNumberStrictlyAscending = true;
        foreach (FieldInfo info in infos)
        {
            int fieldNumber = info.number;
            if (fieldNumber < 0)
            {
                throw new ArgumentException("illegal field number: " + info.number + " for field " + info.name);
            }

            if (maxFieldNumber < fieldNumber)
            {
                maxFieldNumber = fieldNumber;
            }
            else
            {
                fieldNumberStrictlyAscending = false;
            }

            FieldInfo previous = byName.Put(info.name, info);
            if (previous != null)
            {
                throw new ArgumentException("duplicate field names: " + previous.number + " and " + info.number + " have: " + info.name);
            }

            hasTermVectors |= info.HasTermVectors();
            hasPostings |= info.GetIndexOptions() != IndexOptions.NONE;
            hasProx |= info.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            hasFreq |= info.GetIndexOptions() != IndexOptions.DOCS;
            hasOffsets |= info.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            hasNorms |= info.HasNorms();
            hasDocValues |= info.GetDocValuesType() != DocValuesType.NONE;
            hasPayloads |= info.HasPayloads();
            hasPointValues |= (info.GetPointDimensionCount() != 0);
            hasVectorValues |= (info.GetVectorDimension() != 0);
            if (info.IsSoftDeletesField())
            {
                if (softDeletesField != null && softDeletesField.Equals(info.name) == false)
                {
                    throw new ArgumentException("multiple soft-deletes fields [" + info.name + ", " + softDeletesField + "]");
                }

                softDeletesField = info.name;
            }

            if (info.IsParentField())
            {
                if (parentField != null && parentField.Equals(info.name) == false)
                {
                    throw new ArgumentException("multiple parent fields [" + info.name + ", " + parentField + "]");
                }

                parentField = info.name;
            }
        }

        this.hasTermVectors = hasTermVectors;
        this.hasPostings = hasPostings;
        this.hasProx = hasProx;
        this.hasPayloads = hasPayloads;
        this.hasOffsets = hasOffsets;
        this.hasFreq = hasFreq;
        this.hasNorms = hasNorms;
        this.hasDocValues = hasDocValues;
        this.hasPointValues = hasPointValues;
        this.hasVectorValues = hasVectorValues;
        this.softDeletesField = softDeletesField;
        this.parentField = parentField;
        if (fieldNumberStrictlyAscending && maxFieldNumber == infos.Length - 1)
        {
            // The input FieldInfo[] contains all fields numbered from 0 to infos.length - 1, and they are
            // sorted, use it directly. This is an optimization when reading a segment with all fields
            // since the FieldInfo[] is sorted.
            byNumber = infos;
            values = DummyArrays.AsList(byNumber);
        }
        else
        {
            byNumber = new FieldInfo[maxFieldNumber + 1];
            foreach (FieldInfo fieldInfo in infos)
            {
                FieldInfo existing = byNumber[fieldInfo.number];
                if (existing != null)
                {
                    throw new ArgumentException("duplicate field numbers: " + existing.name + " and " + fieldInfo.name + " have: " + fieldInfo.number);
                }

                byNumber[fieldInfo.number] = fieldInfo;
            }

            if (maxFieldNumber == infos.Length - 1)
            {
                // No fields are missing, use byNumber.
                values = DummyArrays.AsList(byNumber);
            }
            else
            {
                if (!fieldNumberStrictlyAscending)
                {
                    // The below code is faster than
                    // DummyArrays.stream(byNumber).filter(Objects::nonNull).toList(),
                    // mainly when the input FieldInfo[] is small compared to maxFieldNumber.
                    DummyArrays.Sort(infos, WrapperUtils.Create<FieldInfo>((fi1, fi2) => fi1.number.CompareTo(fi2.number)));
                }

                values = DummyArrays.AsList(infos);
            }
        }
    }

    /// <summary>
    /// Call this to get the (merged) FieldInfos for a composite reader.
    /// 
    /// <p>NOTE: the returned field numbers will likely not correspond to the actual field numbers in
    /// the underlying readers, and codec metadata ({@link FieldInfo#getAttribute(String)} will be
    /// unavailable.
    /// </summary>
    public static FieldInfos GetMergedFieldInfos(IndexReader reader)
    {
        IList<LeafReaderContext> leaves = reader.Leaves();
        if (leaves.IsEmpty())
        {
            return FieldInfos.EMPTY;
        }
        else if (leaves.Count == 1)
        {
            return leaves[0].Reader().GetFieldInfos();
        }
        else
        {
            string softDeletesField = leaves.Stream().Map(((l) => l.Reader().GetFieldInfos().GetSoftDeletesField())).Filter(Objects.NonNull).FindAny().OrElse(null);
            string parentField = GetAndValidateParentField(leaves);
            Builder builder = new Builder(new Lucene.Index.FieldInfos.FieldNumbers(softDeletesField, parentField));
            foreach (LeafReaderContext ctx in leaves)
            {
                foreach (FieldInfo fieldInfo in ctx.Reader().GetFieldInfos())
                {
                    builder.Add(fieldInfo);
                }
            }

            return builder.Finish();
        }
    }

    private static string GetAndValidateParentField(IList<LeafReaderContext> leaves)
    {
        bool set = false;
        string theField = null;
        foreach (LeafReaderContext ctx in leaves)
        {
            string field = ctx.Reader().GetFieldInfos().GetParentField();
            if (set && Objects.Equals(field, theField) == false)
            {
                throw new InvalidOperationException("expected parent doc field to be \"" + theField + " \" across all segments but found a segment with different field \"" + field + "\"");
            }
            else
            {
                theField = field;
                set = true;
            }
        }

        return theField;
    }

    /// <summary>
    /// Returns a set of names of fields that have a terms index. The order is undefined.
    /// </summary>
    public static ICollection<string> GetIndexedFields(IndexReader reader)
    {
        return reader.Leaves().Stream().FlatMap(((l) => StreamSupport.Stream(l.Reader().GetFieldInfos().Spliterator(), false).Filter(((fi) => fi.GetIndexOptions() != IndexOptions.NONE)))).Map(((fi) => fi.name)).Collect(Collectors.ToSet<string>());
    }

    /// <summary>
    /// Returns true if any fields have freqs
    /// </summary>
    public virtual bool HasFreq()
    {
        return hasFreq;
    }

    /// <summary>
    /// Returns true if any fields have postings
    /// </summary>
    public virtual bool HasPostings()
    {
        return hasPostings;
    }

    /// <summary>
    /// Returns true if any fields have positions
    /// </summary>
    public virtual bool HasProx()
    {
        return hasProx;
    }

    /// <summary>
    /// Returns true if any fields have payloads
    /// </summary>
    public virtual bool HasPayloads()
    {
        return hasPayloads;
    }

    /// <summary>
    /// Returns true if any fields have offsets
    /// </summary>
    public virtual bool HasOffsets()
    {
        return hasOffsets;
    }

    /// <summary>
    /// Returns true if any fields have term vectors
    /// </summary>
    public virtual bool HasTermVectors()
    {
        return hasTermVectors;
    }

    /// <summary>
    /// Returns true if any fields have norms
    /// </summary>
    public virtual bool HasNorms()
    {
        return hasNorms;
    }

    /// <summary>
    /// Returns true if any fields have DocValues
    /// </summary>
    public virtual bool HasDocValues()
    {
        return hasDocValues;
    }

    /// <summary>
    /// Returns true if any fields have PointValues
    /// </summary>
    public virtual bool HasPointValues()
    {
        return hasPointValues;
    }

    /// <summary>
    /// Returns true if any fields have vector values
    /// </summary>
    public virtual bool HasVectorValues()
    {
        return hasVectorValues;
    }

    /// <summary>
    /// Returns the soft-deletes field name if exists; otherwise returns null
    /// </summary>
    public virtual string GetSoftDeletesField()
    {
        return softDeletesField;
    }

    /// <summary>
    /// Returns the parent document field name if exists; otherwise returns null
    /// </summary>
    public virtual string GetParentField()
    {
        return parentField;
    }

    /// <summary>
    /// Returns the number of fields
    /// </summary>
    public virtual int Size()
    {
        return byName.Count;
    }

    /// <summary>
    /// Returns an iterator over all the fieldinfo objects present, ordered by ascending field number
    /// </summary>
     // TODO: what happens if in fact a different order is used?
    public virtual IEnumerator<FieldInfo> GetEnumerator()
    {
        return values.GetEnumerator();
    }

    /// <summary>
    /// Return the fieldinfo object referenced by the field name
    /// </summary>
    /// <returns>the FieldInfo object or null when the given fieldName doesn't exist.</returns>
    public virtual FieldInfo? FieldInfo(string fieldName)
    {
        if (fieldName is null)
            return null;
        return byName.GetValueOrDefault(fieldName);
    }

    /// <summary>
    /// Return the fieldinfo object referenced by the fieldNumber.
    /// </summary>
    /// <param name = "fieldNumber">field's number.</param>
    /// <returns>the FieldInfo object or null when the given fieldNumber doesn't exist.</returns>
    /// <exception cref = "IllegalArgumentException">if fieldNumber is negative</exception>
    public virtual FieldInfo FieldInfo(int fieldNumber)
    {
        if (fieldNumber < 0)
        {
            throw new ArgumentException("Illegal field number: " + fieldNumber);
        }

        return fieldNumber >= byNumber.Length ? null : byNumber[fieldNumber];
    }

    private record FieldDimensions(int dimensionCount, int indexDimensionCount, int dimensionNumBytes)
    {
    }

    private record FieldVectorProperties(int numDimensions, VectorEncoding vectorEncoding, VectorSimilarityFunction similarityFunction)
    {
    }

    private record IndexOptionsProperties(bool storeTermVectors, bool omitNorms)
    {
    }

    // We use this to enforce that a given field never
    // changes DV type, even across segments / IndexWriter
    // sessions:
    private record FieldProperties(int number, IndexOptions indexOptions, IndexOptionsProperties indexOptionsProperties, DocValuesType docValuesType, DocValuesSkipIndexType docValuesSkipIndex, FieldDimensions fieldDimensions, FieldVectorProperties fieldVectorProperties)
    {
    }

    internal sealed class FieldNumbers
    {
        private readonly IntObjectHashMap<string> numberToName;
        private readonly Dictionary<string, FieldProperties> fieldProperties;
        // TODO: we should similarly catch an attempt to turn
        // norms back on after they were already committed; today
        // we silently discard the norm but this is badly trappy
        private int lowestUnassignedFieldNumber = -1;
        // The soft-deletes field from IWC to enforce a single soft-deletes field
        internal readonly string softDeletesFieldName;
        // The parent document field from IWC to mark parent document when indexing
        internal readonly string parentFieldName;
        internal FieldNumbers(string softDeletesFieldName, string parentFieldName)
        {
            this.numberToName = new IntObjectHashMap<string>();
            this.fieldProperties = new Dictionary<string,FieldProperties>();
            this.softDeletesFieldName = softDeletesFieldName;
            this.parentFieldName = parentFieldName;
            if (softDeletesFieldName != null && parentFieldName != null && parentFieldName.Equals(softDeletesFieldName))
            {
                throw new ArgumentException("parent document and soft-deletes field can't be the same field \"" + parentFieldName + "\"");
            }
        }

        internal void VerifyFieldInfo(FieldInfo fi)
        {
            lock (this)
            {
                string fieldName = fi.GetName();
                VerifySoftDeletedFieldName(fieldName, fi.IsSoftDeletesField());
                VerifyParentFieldName(fieldName, fi.IsParentField());
                if (fieldProperties.ContainsKey(fieldName))
                {
                    VerifySameSchema(fi);
                }
            }
        }

        /// <summary>
        /// Returns the global field number for the given field name. If the name does not exist yet, it
        /// tries to add it with the given preferred field number assigned, if possible, otherwise the
        /// first unassigned field number is used as the field number.
        /// </summary>
        internal int AddOrGet(FieldInfo fi)
        {
            lock (this)
            {
                string fieldName = fi.GetName();
                VerifySoftDeletedFieldName(fieldName, fi.IsSoftDeletesField());
                VerifyParentFieldName(fieldName, fi.IsParentField());
                var fieldProperties = this.fieldProperties.GetValueOrDefault(fieldName);
                if (fieldProperties != null)
                {
                    VerifySameSchema(fi);
                }
                else
                {
                    // first time we see this field in this index
                    int fieldNumber;
                    if (fi.number != -1 && numberToName.ContainsKey(fi.number) == false)
                    {
                        // cool - we can use this number globally
                        fieldNumber = fi.number;
                    }
                    else
                    {
                        // find a new FieldNumber
                        while (numberToName.ContainsKey(++lowestUnassignedFieldNumber))
                        {
                        }

                        fieldNumber = lowestUnassignedFieldNumber;
                    }

                    if (Asserts.Enabled && !(fieldNumber >= 0))
                        throw new InvalidOperationException("fieldNumber>=0");
                    numberToName.Put(fieldNumber, fieldName);
                    fieldProperties = new FieldProperties(fieldNumber, fi.GetIndexOptions(), fi.GetIndexOptions() != IndexOptions.NONE ? new IndexOptionsProperties(fi.HasTermVectors(), fi.OmitsNorms()) : null, fi.GetDocValuesType(), fi.DocValuesSkipIndexType(), new FieldDimensions(fi.GetPointDimensionCount(), fi.GetPointIndexDimensionCount(), fi.GetPointNumBytes()), new FieldVectorProperties(fi.GetVectorDimension(), fi.GetVectorEncoding(), fi.GetVectorSimilarityFunction()));
                    this.fieldProperties.Put(fieldName, fieldProperties);
                }

                return fieldProperties.number;
            }
        }

        private void VerifySoftDeletedFieldName(string fieldName, bool isSoftDeletesField)
        {
            if (isSoftDeletesField)
            {
                if (softDeletesFieldName == null)
                {
                    throw new ArgumentException("this index has [" + fieldName + "] as soft-deletes already but soft-deletes field is not configured in IWC");
                }
                else if (fieldName.Equals(softDeletesFieldName) == false)
                {
                    throw new ArgumentException("cannot configure [" + softDeletesFieldName + "] as soft-deletes; this index uses [" + fieldName + "] as soft-deletes already");
                }
            }
            else if (fieldName.Equals(softDeletesFieldName))
            {
                throw new ArgumentException("cannot configure [" + softDeletesFieldName + "] as soft-deletes; this index uses [" + fieldName + "] as non-soft-deletes already");
            }
        }

        private void VerifyParentFieldName(string fieldName, bool isParentField)
        {
            if (isParentField)
            {
                if (parentFieldName == null)
                {
                    throw new ArgumentException("can't add field [" + fieldName + "] as parent document field; this IndexWriter has no parent document field configured");
                }
                else if (fieldName.Equals(parentFieldName) == false)
                {
                    throw new ArgumentException("can't add field [" + fieldName + "] as parent document field; this IndexWriter is configured with [" + parentFieldName + "] as parent document field");
                }
            }
            else if (fieldName.Equals(parentFieldName))
            {
                // isParent == false
                // this would be the case if the current index has a parent field that is
                // not a parent field in the incoming index (think addIndices)
                throw new ArgumentException("can't add [" + fieldName + "] as non parent document field; this IndexWriter is configured with [" + parentFieldName + "] as parent document field");
            }
        }

        private void VerifySameSchema(FieldInfo fi)
        {
            string fieldName = fi.GetName();
            FieldProperties fieldProperties = this.fieldProperties[fieldName];
            IndexOptions currentOpts = fieldProperties.indexOptions;
            VerifySameIndexOptions(fieldName, currentOpts, fi.GetIndexOptions());
            if (currentOpts != IndexOptions.NONE)
            {
                bool curStoreTermVector = fieldProperties.indexOptionsProperties.storeTermVectors;
                VerifySameStoreTermVectors(fieldName, curStoreTermVector, fi.HasTermVectors());
                bool curOmitNorms = fieldProperties.indexOptionsProperties.omitNorms;
                VerifySameOmitNorms(fieldName, curOmitNorms, fi.OmitsNorms());
            }

            DocValuesType currentDVType = fieldProperties.docValuesType;
            VerifySameDocValuesType(fieldName, currentDVType, fi.GetDocValuesType());
            DocValuesSkipIndexType currentDocValuesSkipIndex = fieldProperties.docValuesSkipIndex;
            VerifySameDocValuesSkipIndex(fieldName, currentDocValuesSkipIndex, fi.DocValuesSkipIndexType());
            FieldDimensions dims = fieldProperties.fieldDimensions;
            VerifySamePointsOptions(fieldName, dims.dimensionCount, dims.indexDimensionCount, dims.dimensionNumBytes, fi.GetPointDimensionCount(), fi.GetPointIndexDimensionCount(), fi.GetPointNumBytes());
            FieldVectorProperties props = fieldProperties.fieldVectorProperties;
            VerifySameVectorOptions(fieldName, props.numDimensions, props.vectorEncoding, props.similarityFunction, fi.GetVectorDimension(), fi.GetVectorEncoding(), fi.GetVectorSimilarityFunction());
        }

        /// <summary>
        /// This function is called from {@link IndexWriter} to verify if doc values of the field can be
        /// updated. If the field with this name already exists, we verify that it is a doc values-only
        /// field. If the field doesn't exist and the parameter fieldMustExist is false, we create a new
        /// field in the global field numbers.
        /// </summary>
        /// <param name = "fieldName">- name of the field</param>
        /// <param name = "dvType">- expected doc values type</param>
        /// <param name = "fieldMustExist">– if the field must exist.</param>
        /// <exception cref = "IllegalArgumentException">if the field must exist, but it doesn't, or if the field
        ///     exists, but it is not doc values only field with the provided doc values type.</exception>
        internal void VerifyOrCreateDvOnlyField(string fieldName, DocValuesType dvType, bool fieldMustExist)
        {
            lock (this)
            {
                if (fieldProperties.ContainsKey(fieldName) == false)
                {
                    if (fieldMustExist)
                    {
                        throw new ArgumentException("Can't update [" + dvType + "] doc values; the field [" + fieldName + "] doesn't exist.");
                    }
                    else
                    {
                        // create dv only field
                        FieldInfo fi = new FieldInfo(fieldName, -1, false, false, false, IndexOptions.NONE, dvType, DocValuesSkipIndexType.NONE, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, (softDeletesFieldName != null && softDeletesFieldName.Equals(fieldName)), (parentFieldName != null && parentFieldName.Equals(fieldName)));
                        AddOrGet(fi);
                    }
                }
                else
                {
                    // verify that field is doc values only field with the give doc values type
                    FieldProperties fieldProperties = this.fieldProperties[fieldName];
                    DocValuesType fieldDvType = fieldProperties.docValuesType;
                    if (dvType != fieldDvType)
                    {
                        throw new ArgumentException("Can't update [" + dvType + "] doc values; the field [" + fieldName + "] has inconsistent doc values' type of [" + fieldDvType + "].");
                    }

                    DocValuesSkipIndexType hasDocValuesSkipIndex = fieldProperties.docValuesSkipIndex;
                    if (hasDocValuesSkipIndex != DocValuesSkipIndexType.NONE)
                    {
                        throw new ArgumentException("Can't update [" + dvType + "] doc values; the field [" + fieldName + "] must be doc values only field, bit it has doc values skip index");
                    }

                    FieldDimensions fdimensions = fieldProperties.fieldDimensions;
                    if (fdimensions != null && fdimensions.dimensionCount != 0)
                    {
                        throw new ArgumentException("Can't update [" + dvType + "] doc values; the field [" + fieldName + "] must be doc values only field, but is also indexed with points.");
                    }

                    IndexOptions ioptions = fieldProperties.indexOptions;
                    if (ioptions != null && ioptions != IndexOptions.NONE)
                    {
                        throw new ArgumentException("Can't update [" + dvType + "] doc values; the field [" + fieldName + "] must be doc values only field, but is also indexed with postings.");
                    }

                    FieldVectorProperties fvp = fieldProperties.fieldVectorProperties;
                    if (fvp != null && fvp.numDimensions != 0)
                    {
                        throw new ArgumentException("Can't update [" + dvType + "] doc values; the field [" + fieldName + "] must be doc values only field, but is also indexed with vectors.");
                    }
                }
            }
        }

        /// <summary>
        /// Construct a new FieldInfo based on the options in global field numbers. This method is not
        /// synchronized as all the options it uses are not modifiable.
        /// </summary>
        /// <param name = "fieldName">name of the field</param>
        /// <param name = "dvType">doc values type</param>
        /// <param name = "newFieldNumber">a new field number</param>
        /// <returns>{@code null} if {@code fieldName} doesn't exist in the map or is not of the same
        ///     {@code dvType} returns a new FieldInfo based based on the options in global field numbers</returns>
        internal FieldInfo ConstructFieldInfo(string fieldName, DocValuesType dvType, int newFieldNumber)
        {
            FieldProperties fieldProperties;
            lock (this)
            {
                fieldProperties = this.fieldProperties.GetValueOrDefault(fieldName);
            }

            if (fieldProperties == null)
                return null;
            DocValuesType dvType0 = fieldProperties.docValuesType;
            if (dvType != dvType0)
                return null;
            bool isSoftDeletesField = fieldName.Equals(softDeletesFieldName);
            bool isParentField = fieldName.Equals(parentFieldName);
            return new FieldInfo(fieldName, newFieldNumber, false, false, false, IndexOptions.NONE, dvType, DocValuesSkipIndexType.NONE, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, isSoftDeletesField, isParentField);
        }

        internal ISet<string> GetFieldNames()
        {
            lock (this)
            {
                return Set.CopyOf(fieldProperties.KeySet());
            }
        }

        internal void Clear()
        {
            lock (this)
            {
                numberToName.Clear();
                fieldProperties.Clear();
                lowestUnassignedFieldNumber = -1;
            }
        }
    }

    internal sealed class Builder
    {
        private readonly Dictionary<string, FieldInfo> byName = new Dictionary<string, FieldInfo>();
        internal readonly Lucene.Index.FieldInfos.FieldNumbers globalFieldNumbers;
        private bool finished;
        /// <summary>
        /// Creates a new instance with the given {@link FieldNumbers}.
        /// </summary>
        internal Builder(Lucene.Index.FieldInfos.FieldNumbers globalFieldNumbers)
        {
            if (Asserts.Enabled && !(globalFieldNumbers != null))
                throw new InvalidOperationException("globalFieldNumbers!=null");
            this.globalFieldNumbers = globalFieldNumbers;
        }

        public string GetSoftDeletesFieldName()
        {
            return globalFieldNumbers.softDeletesFieldName;
        }

        /// <summary>
        /// Returns the name of the parent document field or <tt>null</tt> if no parent field is
        /// configured
        /// </summary>
        public string GetParentFieldName()
        {
            return globalFieldNumbers.parentFieldName;
        }

        /// <summary>
        /// Adds the provided FieldInfo to this Builder if this field doesn't exist in this Builder. Also
        /// adds a new field with its schema options to the global FieldNumbers if the field doesn't
        /// exist globally in the index. The field number is reused if possible for consistent field
        /// numbers across segments.
        /// 
        /// <p>If the field already exists: 1) the provided FieldInfo's schema is checked against the
        /// existing field and 2) the provided FieldInfo's attributes are added to the existing
        /// FieldInfo's attributes.
        /// </summary>
        /// <param name = "fi">– FieldInfo to add</param>
        /// <returns>The existing FieldInfo if the field with this name already exists in the builder, or
        ///     a new constructed FieldInfo with the same schema as provided and a consistent global
        ///     field number.</returns>
        /// <exception cref = "IllegalArgumentException">if there already exists field with this name in Builder but
        ///     with a different schema</exception>
        /// <exception cref = "IllegalArgumentException">if there already exists field with this name globally but
        ///     with a different schema.</exception>
        /// <exception cref = "IllegalStateException">if the Builder is already finished building and doesn't accept
        ///     new fields.</exception>
        public FieldInfo Add(FieldInfo fi)
        {
            return Add(fi, -1);
        }

        /// <summary>
        /// Adds the provided FieldInfo with the provided dvGen to this Builder if this field doesn't
        /// exist in this Builder. Also adds a new field with its schema options to the global
        /// FieldNumbers if the field doesn't exist globally in the index. The field number is reused if
        /// possible for consistent field numbers across segments.
        /// 
        /// <p>If the field already exists: 1) the provided FieldInfo's schema is checked against the
        /// existing field and 2) the provided FieldInfo's attributes are added to the existing
        /// FieldInfo's attributes.
        /// </summary>
        /// <param name = "fi">– FieldInfo to add</param>
        /// <param name = "dvGen">– doc values generation of the FieldInfo to add</param>
        /// <returns>The existing FieldInfo if the field with this name already exists in the builder, or
        ///     a new constructed FieldInfo with the same schema as provided and a consistent global
        ///     field number.</returns>
        /// <exception cref = "IllegalArgumentException">if there already exists field with this name in Builder but
        ///     with a different schema</exception>
        /// <exception cref = "IllegalArgumentException">if there already exists field with this name globally but
        ///     with a different schema.</exception>
        /// <exception cref = "IllegalStateException">if the Builder is already finished building and doesn't accept
        ///     new fields.</exception>
        internal FieldInfo Add(FieldInfo fi, long dvGen)
        {
            FieldInfo curFi = FieldInfo(fi.GetName());
            if (curFi != null)
            {
                curFi.VerifySameSchema(fi);
                if (fi.Attributes() != null)
                {
                    curFi.PutAttributes(fi.Attributes());
                }

                if (fi.HasPayloads())
                {
                    curFi.SetStorePayloads();
                }

                return curFi;
            }

            // This field wasn't yet added to this in-RAM segment's FieldInfo,
            // so now we get a global number for this field.
            // If the field was seen before then we'll get the same name and number,
            // else we'll allocate a new one
            if (Asserts.Enabled && !(AssertNotFinished()))
                throw new InvalidOperationException("AssertNotFinished()");
            int fieldNumber = globalFieldNumbers.AddOrGet(fi);
            FieldInfo fiNew = new FieldInfo(fi.GetName(), fieldNumber, fi.HasTermVectors(), fi.OmitsNorms(), fi.HasPayloads(), fi.GetIndexOptions(), fi.GetDocValuesType(), fi.DocValuesSkipIndexType(), dvGen, new Dictionary<string, string>(fi.Attributes()), fi.GetPointDimensionCount(), fi.GetPointIndexDimensionCount(), fi.GetPointNumBytes(), fi.GetVectorDimension(), fi.GetVectorEncoding(), fi.GetVectorSimilarityFunction(), fi.IsSoftDeletesField(), fi.IsParentField());
            byName.Put(fiNew.GetName(), fiNew);
            return fiNew;
        }

        public FieldInfo? FieldInfo(string fieldName)
        {
            return byName.GetValueOrDefault(fieldName);
        }

        /// <summary>
        /// Called only from assert
        /// </summary>
        private bool AssertNotFinished()
        {
            if (finished)
            {
                throw new InvalidOperationException("FieldInfos.Builder was already finished; cannot add new fields");
            }

            return true;
        }

        internal FieldInfos Finish()
        {
            finished = true;
            return new FieldInfos(byName.Values().ToArray());
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}