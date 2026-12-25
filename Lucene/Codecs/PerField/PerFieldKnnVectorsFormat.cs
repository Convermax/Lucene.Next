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
    public static readonly string PER_FIELD_NAME = "PerFieldVectors90";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the format name for each field.
    /// </summary>
    public static readonly string PER_FIELD_FORMAT_KEY = typeof(PerFieldKnnVectorsFormat).GetSimpleName() + ".format";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the segment suffix name for each field.
    /// </summary>
    public static readonly string PER_FIELD_SUFFIX_KEY = typeof(PerFieldKnnVectorsFormat).GetSimpleName() + ".suffix";
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected PerFieldKnnVectorsFormat() : base(PER_FIELD_NAME)
    {
    }

    public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new FieldsWriterClass(this, state);
    }

    public override KnnVectorsReader FieldsReader(SegmentReadState state)
    {
        return new FieldsReaderClass(state);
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
    private class FieldsWriterClass : KnnVectorsWriter
    {
        private readonly PerFieldKnnVectorsFormat pclass;
        private readonly Dictionary<KnnVectorsFormat, WriterAndSuffix> formats;
        private readonly Dictionary<string, int> suffixes = new Dictionary<string, int>();
        private readonly SegmentWriteState segmentWriteState;
        internal FieldsWriterClass(PerFieldKnnVectorsFormat pclass, SegmentWriteState segmentWriteState)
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
                was.writer.Flush(maxDoc, sortMap);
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
                was.writer.Finish();
            }
        }

        public override void Dispose()
        {
            IOUtils.Dispose(formats.Values());
        }

        private KnnVectorsWriter GetInstance(FieldInfo field)
        {
            KnnVectorsFormat format = this.pclass.GetKnnVectorsFormatForField(field.name);
            if (format == null)
            {
                throw new InvalidOperationException("invalid null KnnVectorsFormat for field=\"" + field.name + "\"");
            }

            string formatName = format.GetName();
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
                string segmentSuffix = GetFullSegmentSuffix(segmentWriteState.segmentSuffix, GetSuffix(formatName, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
                writerAndSuffix = new WriterAndSuffix(format.FieldsWriter(new SegmentWriteState(segmentWriteState, segmentSuffix)), suffix.Value);
                formats.Put(format, writerAndSuffix);
            }
            else
            {
                // we've already seen this format, so just grab its suffix
                if (Asserts.Enabled && !suffixes.ContainsKey(formatName))
                    throw new InvalidOperationException("suffixes.ContainsKey(formatName)");
                suffix = writerAndSuffix.suffix;
            }

            field.PutAttributes(Map.Of(PER_FIELD_FORMAT_KEY, formatName, PER_FIELD_SUFFIX_KEY, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
            return writerAndSuffix.writer;
        }

        public override long RamBytesUsed()
        {
            long total = 0;
            foreach (WriterAndSuffix was in formats.Values())
            {
                total += was.writer.RamBytesUsed();
            }

            return total;
        }
    }

    /// <summary>
    /// VectorReader that can wrap multiple delegate readers, selected by field.
    /// </summary>
    public class FieldsReaderClass : KnnVectorsReader, IHnswGraphProvider
    {
        private readonly IntObjectHashMap<KnnVectorsReader> fields = new IntObjectHashMap<KnnVectorsReader>();
        private readonly FieldInfos fieldInfos;
        /// <summary>
        /// Create a FieldsReader over a segment, opening VectorReaders for each KnnVectorsFormat
        /// specified by the indexed numeric vector fields.
        /// </summary>
        /// <param name = "readState">defines the fields</param>
        /// <exception cref = "IOException">if one of the delegate readers throws</exception>
        public FieldsReaderClass(SegmentReadState readState)
        {
            this.fieldInfos = readState.fieldInfos;
            // Init each unique format:
            Dictionary<string, KnnVectorsReader> formats = new Dictionary<string, KnnVectorsReader>();
            try
            {
                // Read field name -> format name
                foreach (FieldInfo fi in readState.fieldInfos)
                {
                    if (fi.HasVectorValues())
                    {
                        string fieldName = fi.name;
                        string formatName = fi.GetAttribute(PER_FIELD_FORMAT_KEY);
                        if (formatName != null)
                        {
                            // null formatName means the field is in fieldInfos, but has no vectors!
                            string suffix = fi.GetAttribute(PER_FIELD_SUFFIX_KEY);
                            if (suffix == null)
                            {
                                throw new InvalidOperationException("missing attribute: " + PER_FIELD_SUFFIX_KEY + " for field: " + fieldName);
                            }

                            KnnVectorsFormat format = KnnVectorsFormat.ForName(formatName);
                            string segmentSuffix = GetFullSegmentSuffix(readState.segmentSuffix, GetSuffix(formatName, suffix));
                            if (!formats.ContainsKey(segmentSuffix))
                            {
                                formats.Put(segmentSuffix, format.FieldsReader(new SegmentReadState(readState, segmentSuffix)));
                            }

                            fields.Put(fi.number, formats[segmentSuffix]);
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

        private FieldsReaderClass(FieldsReaderClass fieldsReader)
        {
            this.fieldInfos = fieldsReader.fieldInfos;
            foreach (FieldInfo fi in this.fieldInfos)
            {
                if (fi.HasVectorValues() && fieldsReader.fields.ContainsKey(fi.number))
                {
                    this.fields.Put(fi.number, fieldsReader.fields[fi.number].GetMergeInstance());
                }
            }
        }

        public override KnnVectorsReader GetMergeInstance()
        {
            return new FieldsReaderClass(this);
        }

        public override void FinishMerge()
        {
            foreach (ObjectCursor<KnnVectorsReader> knnVectorReader in fields.Values())
            {
                knnVectorReader.value.FinishMerge();
            }
        }

        public override KnnVectorsReader UnwrapReaderForField(string field)
        {
            FieldInfo fi = fieldInfos.FieldInfo(field);
            return fi != null ? fields[fi.number] : this;
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (ObjectCursor<KnnVectorsReader> cursor in fields.Values())
            {
                cursor.value.CheckIntegrity(merge);
            }
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.number]) == null)
            {
                return null;
            }

            return reader.GetFloatVectorValues(field);
        }

        public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields.Get(info.number)) == null)
            {
                return null;
            }

            return reader.GetFloatVectorValues(field, access);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.number]) == null)
            {
                return null;
            }

            return reader.GetByteVectorValues(field);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields.Get(info.number)) == null)
            {
                return null;
            }

            return reader.GetFloat16VectorValues(field);
        }

        public override void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.number]) == null)
            {
                return;
            }

            reader.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields.Get(info.number)) == null)
            {
                return;
            }

            reader.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            KnnVectorsReader reader;
            if (info == null || (reader = fields[info.number]) == null)
            {
                return;
            }

            reader.Search(field, target, knnCollector, acceptDocs);
        }

        public virtual HnswGraph GetGraph(string field)
        {
            FieldInfo info = fieldInfos.FieldInfo(field);
            if (info == null)
            {
                return null;
            }

            KnnVectorsReader knnVectorsReader = fields[info.number];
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
            KnnVectorsReader knnVectorsReader = fields[fieldInfo.number];
            return knnVectorsReader.GetOffHeapByteSize(fieldInfo);
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            KnnVectorsReader knnVectorsReader = fields.Get(fieldInfo.number);
            if (knnVectorsReader == null)
            {
                throw new ArgumentException("field=\"" + fieldInfo.name + "\" not found");
            }

            return knnVectorsReader.GetVectorCount(fieldInfo);
        }

        public override void Dispose()
        {
            IList<KnnVectorsReader> readers = new List<KnnVectorsReader>(fields.Size());
            foreach (ObjectCursor<KnnVectorsReader> cursor in fields.Values())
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

    private record WriterAndSuffix(KnnVectorsWriter writer, int suffix) : IDisposable
    {
        public virtual void Dispose()
        {
            writer.Dispose();
        }
    }
}
