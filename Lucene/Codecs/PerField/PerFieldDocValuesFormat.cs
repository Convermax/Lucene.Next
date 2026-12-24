using System.Globalization;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Codecs.PerField;

/// <summary>
/// <para>
/// Enables per field docvalues support.
/// </para>
/// <para>
/// Note, when extending this class, the name (<c>GetName</c>) is written into the index. In
/// order for the field to be read, the name must resolve to your implementation via <c>ForName(string)</c>. This method uses Java's <see cref="ServiceLoader">Service Provider Interface</see> to
/// resolve format names.
/// </para>
/// <para>
/// Files written by each docvalues format have an additional suffix containing the format name.
/// For example, in a per-field configuration instead of <c>_1.dat</c> filenames would look
/// like <c>_1_Lucene40_0.dat</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ServiceLoader"/>
public abstract class PerFieldDocValuesFormat : DocValuesFormat
{
    /// <summary>
    /// Name of this <see cref="Lucene.Codecs.DocValuesFormat"/>.
    /// </summary>
    public static readonly string PER_FIELD_NAME = "PerFieldDV40";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the format name for each field.
    /// </summary>
    public static readonly string PER_FIELD_FORMAT_KEY = typeof(PerFieldDocValuesFormat).GetSimpleName() + ".format";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the segment suffix name for each field.
    /// </summary>
    public static readonly string PER_FIELD_SUFFIX_KEY = typeof(PerFieldDocValuesFormat).GetSimpleName() + ".suffix";
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected PerFieldDocValuesFormat() : base(PER_FIELD_NAME)
    {
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new FieldsWriter(this, state);
    }

    record ConsumerAndSuffix(DocValuesConsumer consumer, int? suffix) : IDisposable
    {
        public virtual void Dispose()
        {
            consumer.Dispose();
        }
    }

    private class FieldsWriter : DocValuesConsumer
    {
        private readonly PerFieldDocValuesFormat pclass;
        private readonly Dictionary<DocValuesFormat, ConsumerAndSuffix> formats = new Dictionary<DocValuesFormat, ConsumerAndSuffix>();
        private readonly Dictionary<string, int> suffixes = new Dictionary<string, int>();
        private readonly SegmentWriteState segmentWriteState;
        public FieldsWriter(PerFieldDocValuesFormat pclass, SegmentWriteState state)
        {
            this.pclass = pclass;
            segmentWriteState = state;
        }

        public override void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            GetInstance(field).AddNumericField(field, valuesProducer);
        }

        public override void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            GetInstance(field).AddBinaryField(field, valuesProducer);
        }

        public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            GetInstance(field).AddSortedField(field, valuesProducer);
        }

        public override void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            GetInstance(field).AddSortedNumericField(field, valuesProducer);
        }

        public override void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            GetInstance(field).AddSortedSetField(field, valuesProducer);
        }

        public override void Merge(MergeState mergeState)
        {
            Dictionary<DocValuesConsumer, ICollection<string>> consumersToField = new IdentityHashMap<DocValuesConsumer, ICollection<string>>();
            // Group each consumer by the fields it handles
            foreach (FieldInfo fi in mergeState.mergeFieldInfos)
            {
                if (fi.GetDocValuesType() == DocValuesType.NONE)
                {
                    continue;
                }

                // merge should ignore current format for the fields being merged
                DocValuesConsumer consumer = GetInstance(fi, true);
                ICollection<string>? fieldsForConsumer = consumersToField.GetValueOrDefault(consumer);
                if (fieldsForConsumer == null)
                {
                    fieldsForConsumer = new List<string>();
                    consumersToField.Put(consumer, fieldsForConsumer);
                }

                fieldsForConsumer.Add(fi.name);
            }

            // Delegate the merge to the appropriate consumer
            foreach (KeyValuePair<DocValuesConsumer, ICollection<string>> e in consumersToField.EntrySet())
            {
                e.GetKey().Merge(PerFieldMergeState.RestrictFields(mergeState, e.GetValue()));
            }
        }

        private DocValuesConsumer GetInstance(FieldInfo field)
        {
            return GetInstance(field, false);
        }

        /// <summary>
        /// DocValuesConsumer for the given field.
        /// </summary>
        /// <param name = "field">- FieldInfo object.</param>
        /// <param name = "ignoreCurrentFormat">- ignore the existing format attributes.</param>
        /// <returns>DocValuesConsumer for the field.</returns>
        /// <exception cref = "IOException">if there is a low-level IO error</exception>
        private DocValuesConsumer GetInstance(FieldInfo field, bool ignoreCurrentFormat)
        {
            DocValuesFormat format = null;
            if (field.GetDocValuesGen() != -1)
            {
                string docformatName = null;
                if (ignoreCurrentFormat == false)
                {
                    docformatName = field.GetAttribute(PER_FIELD_FORMAT_KEY);
                }

                // this means the field never existed in that segment, yet is applied updates
                if (docformatName != null)
                {
                    format = DocValuesFormat.ForName(docformatName);
                }
            }

            if (format == null)
            {
                format = this.pclass.GetDocValuesFormatForField(field.name);
            }

            if (format == null)
            {
                throw new InvalidOperationException("invalid null DocValuesFormat for field=\"" + field.name + "\"");
            }

            string formatName = format.GetName();
            int? suffix = null;
            ConsumerAndSuffix consumer = formats.GetValueOrDefault(format);
            if (consumer == null)
            {
                if (field.GetDocValuesGen() != -1)
                {
                    string suffixAtt = null;
                    if (!ignoreCurrentFormat)
                    {
                        suffixAtt = field.GetAttribute(PER_FIELD_SUFFIX_KEY);
                    }

                    // even when dvGen is != -1, it can still be a new field, that never
                    // existed in the segment, and therefore doesn't have the recorded
                    // attributes yet.
                    if (suffixAtt != null)
                    {
                        suffix = int.Parse(suffixAtt, CultureInfo.InvariantCulture);
                    }
                }

                if (suffix == null)
                {
                    // bump the suffix
                    suffix = suffixes.GetValueOrDefaultNullable(formatName, null);
                    if (suffix == null)
                    {
                        suffix = 0;
                    }
                    else
                    {
                        suffix = suffix + 1;
                    }
                }

                suffixes.Put(formatName, suffix.Value);
                string segmentSuffix = GetFullSegmentSuffix(segmentWriteState.segmentSuffix, GetSuffix(formatName, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
                consumer = new ConsumerAndSuffix(format.FieldsConsumer(new SegmentWriteState(segmentWriteState, segmentSuffix)), suffix);
                formats.Put(format, consumer);
            }
            else
            {
                // we've already seen this format, so just grab its suffix
                if (Asserts.Enabled && !suffixes.ContainsKey(formatName))
                    throw new InvalidOperationException("suffixes.ContainsKey(formatName)");
                suffix = consumer.suffix;
            }

            field.PutAttributes(Map.Of(PER_FIELD_FORMAT_KEY, formatName, PER_FIELD_SUFFIX_KEY, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
            // TODO: we should only provide the "slice" of FIS
            // that this DVF actually sees ...
            return consumer.consumer;
        }

        public override void Dispose()
        {
            // Close all subs
            IOUtils.Dispose(formats.Values());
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

    private class FieldsReader : DocValuesProducer
    {
        private readonly IntObjectHashMap<DocValuesProducer> fields = new IntObjectHashMap<DocValuesProducer>();
        private readonly Dictionary<string, DocValuesProducer> formats = new Dictionary<string, DocValuesProducer>();
        // clone for merge
        internal FieldsReader(FieldsReader other)
        {
            Dictionary<DocValuesProducer, DocValuesProducer> oldToNew = new IdentityHashMap<DocValuesProducer, DocValuesProducer>();
            // First clone all formats
            foreach (KeyValuePair<string, DocValuesProducer> ent in other.formats.EntrySet())
            {
                DocValuesProducer values = ent.GetValue().GetMergeInstance();
                formats.Put(ent.GetKey(), values);
                oldToNew.Put(ent.GetValue(), values);
            }

            // Then rebuild fields:
            foreach (IntObjectHashMap<DocValuesProducer>.IntObjectCursor<DocValuesProducer> ent in other.fields)
            {
                DocValuesProducer producer = oldToNew[ent.value];
                if (Asserts.Enabled && !(producer != null))
                    throw new InvalidOperationException("producer!=null");
                fields.Put(ent.key, producer);
            }
        }

        public FieldsReader(SegmentReadState readState)
        {
            // Init each unique format:
            try
            {
                // Read field name -> format name
                foreach (FieldInfo fi in readState.fieldInfos)
                {
                    if (fi.GetDocValuesType() != DocValuesType.NONE)
                    {
                        string fieldName = fi.name;
                        string formatName = fi.GetAttribute(PER_FIELD_FORMAT_KEY);
                        if (formatName != null)
                        {
                            // null formatName means the field is in fieldInfos, but has no docvalues!
                            string suffix = fi.GetAttribute(PER_FIELD_SUFFIX_KEY);
                            if (suffix == null)
                            {
                                throw new InvalidOperationException("missing attribute: " + PER_FIELD_SUFFIX_KEY + " for field: " + fieldName);
                            }

                            DocValuesFormat format = DocValuesFormat.ForName(formatName);
                            string segmentSuffix = GetFullSegmentSuffix(readState.segmentSuffix, GetSuffix(formatName, suffix));
                            if (!formats.ContainsKey(segmentSuffix))
                            {
                                formats.Put(segmentSuffix, format.FieldsProducer(new SegmentReadState(readState, segmentSuffix)));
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

        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            DocValuesProducer producer = fields[field.number];
            return producer == null ? null : producer.GetNumeric(field);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            DocValuesProducer producer = fields[field.number];
            return producer == null ? null : producer.GetBinary(field);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            DocValuesProducer producer = fields[field.number];
            return producer == null ? null : producer.GetSorted(field);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            DocValuesProducer producer = fields[field.number];
            return producer == null ? null : producer.GetSortedNumeric(field);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            DocValuesProducer producer = fields[field.number];
            return producer == null ? null : producer.GetSortedSet(field);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            DocValuesProducer producer = fields[field.number];
            return producer == null ? null : producer.GetSkipper(field);
        }

        public override void Dispose()
        {
            IOUtils.Dispose(formats.Values());
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (DocValuesProducer format in formats.Values())
            {
                format.CheckIntegrity(merge);
            }
        }

        public override DocValuesProducer GetMergeInstance()
        {
            return new FieldsReader(this);
        }

        public override string ToString()
        {
            return "PerFieldDocValues(formats=" + formats.Count + ")";
        }
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        return new FieldsReader(state);
    }

    /// <summary>
    /// <para>
    /// Returns the doc values format that should be used for writing new segments of <c>field</c>.
    /// </para>
    /// <para>
    /// The field to format mapping is written to the index, so this method is only invoked when
    /// writing, not when reading.
    /// </para>
    /// </summary>
    public abstract DocValuesFormat GetDocValuesFormatForField(string field);
}
