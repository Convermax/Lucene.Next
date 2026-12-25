using System.Globalization;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.PerField;

/// <summary>
/// <para>
/// Enables per field numeric vector support.
/// </para>
/// <para>
/// Note, when extending this class, the name (<c>GetName</c>) is written into the index. In
/// order for the field to be read, the name must resolve to your implementation via <c>ForName(string)</c>. This method uses Java's <see cref="ServiceLoader">Service Provider Interface</see> to
/// resolve format names.
/// </para>
/// <para>
/// Files written by each numeric vectors format have an additional suffix containing the format
/// name. For example, in a per-field configuration instead of <c>_1.dat</c> filenames would
/// look like <c>_1_Lucene40_0.dat</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ServiceLoader"/>
public abstract class PerFieldKnnVectorsFormat : KnnVectorsFormat
{
    /// <summary>
    /// Name of this <see cref="Lucene.Codecs.KnnVectorsFormat"/>.
    /// </summary>
    public static readonly string PerFieldName = "PerFieldVectors90";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the format name for each field.
    /// </summary>
    public static readonly string PerFieldFormatKey = typeof(PerFieldKnnVectorsFormat).GetSimpleName() + ".format";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the segment suffix name for each field.
    /// </summary>
    public static readonly string PerFieldSuffixKey = typeof(PerFieldKnnVectorsFormat).GetSimpleName() + ".suffix";
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected PerFieldKnnVectorsFormat() : base(PerFieldName)
    {
    }

    public override KnnVectorsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new FieldsWriter(this, state);
    }

    public override KnnVectorsReader GetFieldsReader(SegmentReadState state)
    {
        return new FieldsReader(state);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return GetKnnVectorsFormatForField(fieldName).GetMaxDimensions(fieldName);
    }

    /// <summary>
    /// <para>
    /// Returns the numeric vector format that should be used for writing new segments of <c>field</c>.
    /// </para>
    /// <para>
    /// The field to format mapping is written to the index, so this method is only invoked when
    /// writing, not when reading.
    /// </para>
    /// </summary>
    public abstract KnnVectorsFormat GetKnnVectorsFormatForField(string field);
    private class FieldsWriter : KnnVectorsWriter
    {
        private readonly PerFieldKnnVectorsFormat pclass;
        private readonly Dictionary<KnnVectorsFormat, WriterAndSuffix> formats;
        private readonly Dictionary<string, int> suffixes = new Dictionary<string, int>();
        private readonly SegmentWriteState segmentWriteState;
        internal FieldsWriter(PerFieldKnnVectorsFormat pclass, SegmentWriteState segmentWriteState)
        {
            this.pclass = pclass;
            this.segmentWriteState = segmentWriteState;
            formats = new Dictionary<KnnVectorsFormat, WriterAndSuffix>();
        }

        public override IKnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
        {
            KnnVectorsWriter writer = GetInstance(fieldInfo);
            return writer.AddField(fieldInfo);
        }

        public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
        {
            foreach (WriterAndSuffix was in formats.Values())
            {
                was.Writer.Flush(maxDoc, sortMap);
            }
        }

        public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
        {
            return GetInstance(fieldInfo).MergeOneField(fieldInfo, mergeState);
        }

        public override void Finish()
        {
            foreach (WriterAndSuffix was in formats.Values())
            {
                was.Writer.Finish();
            }
        }

        public override void Dispose()
        {
            IOUtils.Dispose(formats.Values());
        }

        private KnnVectorsWriter GetInstance(FieldInfo field)
        {
            KnnVectorsFormat format = this.pclass.GetKnnVectorsFormatForField(field.Name);
            if (format == null)
            {
                throw new InvalidOperationException("invalid null KnnVectorsFormat for field=\"" + field.Name + "\"");
            }

            string formatName = format.Name;
            int? suffix;
            WriterAndSuffix writerAndSuffix = formats.GetValueOrDefault(format);
            if (writerAndSuffix == null)
            {
                suffix = suffixes.GetValueOrDefaultNullable(formatName);
                if (suffix == null)
                {
                    suffix = 0;
                }
                else
                {
                    suffix = suffix + 1;
                }

                suffixes.Put(formatName, suffix.Value);
                string segmentSuffix = GetFullSegmentSuffix(segmentWriteState.SegmentSuffix, GetSuffix(formatName, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
                writerAndSuffix = new WriterAndSuffix(format.GetFieldsWriter(new SegmentWriteState(segmentWriteState, segmentSuffix)), suffix.Value);
                formats.Put(format, writerAndSuffix);
            }
            else
            {
                // we've already seen this format, so just grab its suffix
                if (Asserts.Enabled && !suffixes.ContainsKey(formatName))
                    throw new InvalidOperationException("suffixes.ContainsKey(formatName)");
                suffix = writerAndSuffix.Suffix;
            }

            field.PutAttributes(Map.Of(PerFieldFormatKey, formatName, PerFieldSuffixKey, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
            return writerAndSuffix.Writer;
        }

        public override long RamBytesUsed
        {
            get
            {
                long total = 0;
                foreach (WriterAndSuffix was in formats.Values())
                {
                    total += was.Writer.RamBytesUsed;
                }

                return total;
            }
        }
    }

    /// <summary>
    /// VectorReader that can wrap multiple delegate readers, selected by field.
    /// </summary>
    public class FieldsReader : KnnVectorsReader, IHnswGraphProvider
    {
        private readonly IntObjectHashMap<KnnVectorsReader> fields = new IntObjectHashMap<KnnVectorsReader>();
        private readonly FieldInfos fieldInfos;
        /// <summary>
        /// Create a FieldsReader over a segment, opening VectorReaders for each KnnVectorsFormat
        /// specified by the indexed numeric vector fields.
        /// </summary>
        /// <param name = "readState">defines the fields</param>
        /// <exception cref = "IOException">if one of the delegate readers throws</exception>
        public FieldsReader(SegmentReadState readState)
        {
            this.fieldInfos = readState.FieldInfos;
            // Init each unique format:
            Dictionary<string, KnnVectorsReader> formats = new Dictionary<string, KnnVectorsReader>();
            try
            {
                // Read field name -> format name
                foreach (FieldInfo fi in readState.FieldInfos)
                {
                    if (fi.HasVectorValues)
                    {
                        string fieldName = fi.Name;
                        string formatName = fi.GetAttribute(PerFieldFormatKey);
                        if (formatName != null)
                        {
                            // null formatName means the field is in fieldInfos, but has no vectors!
                            string suffix = fi.GetAttribute(PerFieldSuffixKey);
                            if (suffix == null)
                            {
                                throw new InvalidOperationException("missing attribute: " + PerFieldSuffixKey + " for field: " + fieldName);
                            }

                            KnnVectorsFormat format = KnnVectorsFormat.ForName(formatName);
                            string segmentSuffix = GetFullSegmentSuffix(readState.SegmentSuffix, GetSuffix(formatName, suffix));
                            if (!formats.ContainsKey(segmentSuffix))
                            {
                                formats.Put(segmentSuffix, format.GetFieldsReader(new SegmentReadState(readState, segmentSuffix)));
                            }

                            fields.Put(fi.Number, formats[segmentSuffix]);
                        }
                    }
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, formats.Values());
                throw;
            }
        }

        private FieldsReader(FieldsReader fieldsReader)
        {
            this.fieldInfos = fieldsReader.fieldInfos;
            foreach (FieldInfo fi in this.fieldInfos)
            {
                if (fi.HasVectorValues && fieldsReader.fields.ContainsKey(fi.Number))
                {
                    this.fields.Put(fi.Number, fieldsReader.fields[fi.Number].GetMergeInstance());
                }
            }
        }

        public override KnnVectorsReader GetMergeInstance()
        {
            return new FieldsReader(this);
        }

        public override void FinishMerge()
        {
            foreach (ObjectCursor<KnnVectorsReader> knnVectorReader in fields.Values)
            {
                knnVectorReader.value.FinishMerge();
            }
        }

        public override KnnVectorsReader UnwrapReaderForField(string field)
        {
            FieldInfo fi = fieldInfos.GetFieldInfo(field);
            return fi != null ? fields[fi.Number] : this;
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (ObjectCursor<KnnVectorsReader> cursor in fields.Values)
            {
                cursor.value.CheckIntegrity(merge);
            }
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.Number]) == null)
            {
                return null;
            }

            return reader.GetFloatVectorValues(field);
        }

        public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields.Get(info.Number)) == null)
            {
                return null;
            }

            return reader.GetFloatVectorValues(field, access);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.Number]) == null)
            {
                return null;
            }

            return reader.GetByteVectorValues(field);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields.Get(info.Number)) == null)
            {
                return null;
            }

            return reader.GetFloat16VectorValues(field);
        }

        public override void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.Number]) == null)
            {
                return;
            }

            reader.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields.Get(info.Number)) == null)
            {
                return;
            }

            reader.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.Number]) == null)
            {
                return;
            }

            reader.Search(field, target, knnCollector, acceptDocs);
        }

        public virtual HnswGraph GetGraph(string field)
        {
            FieldInfo info = fieldInfos.GetFieldInfo(field);
            if (info == null)
            {
                return null;
            }

            KnnVectorsReader knnVectorsReader = fields[info.Number];
            if (knnVectorsReader is IHnswGraphProvider hnswGraphProvider)
            {
                return hnswGraphProvider.GetGraph(field);
            }
            else
            {
                return null;
            }
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            KnnVectorsReader knnVectorsReader = fields[fieldInfo.Number];
            return knnVectorsReader.GetOffHeapByteSize(fieldInfo);
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            KnnVectorsReader knnVectorsReader = fields.Get(fieldInfo.Number);
            if (knnVectorsReader == null)
            {
                throw new ArgumentException("field=\"" + fieldInfo.Name + "\" not found");
            }

            return knnVectorsReader.GetVectorCount(fieldInfo);
        }

        public override void Dispose()
        {
            IList<KnnVectorsReader> readers = new List<KnnVectorsReader>(fields.Count);
            foreach (ObjectCursor<KnnVectorsReader> cursor in fields.Values)
            {
                readers.Add(cursor.value);
            }

            IOUtils.Dispose(readers);
        }
    }

    internal static string GetSuffix(string formatName, string suffix)
    {
        return formatName + "_" + suffix;
    }

    internal static string GetFullSegmentSuffix(string outerSegmentSuffix, string segmentSuffix)
    {
        if (outerSegmentSuffix.Length == 0)
        {
            return segmentSuffix;
        }
        else
        {
            return outerSegmentSuffix + "_" + segmentSuffix;
        }
    }

    private record WriterAndSuffix(KnnVectorsWriter Writer, int Suffix) : IDisposable
    {
        public virtual void Dispose()
        {
            Writer.Dispose();
        }
    }
}
