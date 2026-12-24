using System.Globalization;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.PerField;

/// <summary>
/// <para>
/// Enables per field postings support.
/// </para>
/// <para>
/// Note, when extending this class, the name (<c>GetName</c>) is written into the index. In
/// order for the field to be read, the name must resolve to your implementation via <c>ForName(string)</c>. This method uses Java's <see cref="ServiceLoader">Service Provider Interface</see> to
/// resolve format names.
/// </para>
/// <para>
/// Files written by each posting format have an additional suffix containing the format name. For
/// example, in a per-field configuration instead of <c>_1.prx</c> filenames would look like
/// <c>_1_Lucene40_0.prx</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ServiceLoader"/>
public abstract class PerFieldPostingsFormat : PostingsFormat
{
    /// <summary>
    /// Name of this <see cref="Lucene.Codecs.PostingsFormat"/>.
    /// </summary>
    public static readonly string PER_FIELD_NAME = "PerField40";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the format name for each field.
    /// </summary>
    public static readonly string PER_FIELD_FORMAT_KEY = typeof(PerFieldPostingsFormat).GetSimpleName() + ".format";
    /// <summary>
    /// <see cref="FieldInfo"/> attribute name used to store the segment suffix name for each field.
    /// </summary>
    public static readonly string PER_FIELD_SUFFIX_KEY = typeof(PerFieldPostingsFormat).GetSimpleName() + ".suffix";
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected PerFieldPostingsFormat() : base(PER_FIELD_NAME)
    {
    }

    /// <summary>
    /// Group of fields written by one PostingsFormat
    /// </summary>
    /// <param name = "state">Custom SegmentWriteState for this group of fields, with the segmentSuffix
    ///     uniqueified for this PostingsFormat</param>
    record FieldsGroup(IList<string> fields, int suffix, SegmentWriteState state)
    {
        internal class Builder
        {
            internal readonly HashSet<string> fields;
            internal readonly int suffix;
            internal readonly SegmentWriteState state;
            internal Builder(int suffix, SegmentWriteState state)
            {
                this.suffix = suffix;
                this.state = state;
                fields = new HashSet<string>();
            }

            internal virtual Builder AddField(string field)
            {
                fields.Add(field);
                return this;
            }

            internal virtual FieldsGroup Build()
            {
                IList<string> fieldList = new List<string>(fields);
                fieldList.Sort(StringComparer.Ordinal);
                return new FieldsGroup(fieldList, suffix, state);
            }
        }
    }

    internal static string GetSuffix(string formatName, string suffix)
    {
        return formatName + "_" + suffix;
    }

    internal static string GetFullSegmentSuffix(string fieldName, string outerSegmentSuffix, string segmentSuffix)
    {
        if (outerSegmentSuffix.Length == 0)
        {
            return segmentSuffix;
        }
        else
        {
            // TODO: support embedding; I think it should work but
            // we need a test confirm to confirm
            // return outerSegmentSuffix + "_" + segmentSuffix;
            throw new InvalidOperationException("cannot embed PerFieldPostingsFormat inside itself (field \"" + fieldName + "\" returned PerFieldPostingsFormat)");
        }
    }

    private class FieldsWriter : FieldsConsumer
    {
        internal readonly SegmentWriteState writeState;
        internal readonly IList<IDisposable> toClose = new List<IDisposable>();
        public FieldsWriter(SegmentWriteState writeState, PerFieldPostingsFormat pclass)
        {
            this.pclass = pclass;
            this.writeState = writeState;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            Dictionary<PostingsFormat, FieldsGroup> formatToGroups = BuildFieldsGroupMapping(fields);
            // Write postings
            try
            {
                foreach (KeyValuePair<PostingsFormat, FieldsGroup> ent in formatToGroups.EntrySet())
                {
                    PostingsFormat format = ent.GetKey();
                    FieldsGroup group = ent.GetValue();
                    // Exposes only the fields from this group:
                    Fields maskedFields = new AnonymousFilterFields(fields, group);
                    FieldsConsumer consumer = format.FieldsConsumer(group.state);
                    toClose.Add(consumer);
                    consumer.Write(maskedFields, norms);
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, toClose);
                throw;
            }
        }

        private sealed class AnonymousFilterFields : FilterLeafReader.FilterFields
        {
            public override IEnumerator<string> GetEnumerator()
            {
                return group.fields.GetEnumerator();
            }

            private readonly FieldsGroup group;
            public AnonymousFilterFields(Fields fields, FieldsGroup group) : base(fields)
            {
                this.group = group;
            }
        }

        public override void Merge(MergeState mergeState, NormsProducer norms)
        {
            IEnumerable<string> indexedFieldNames = WrapperUtils.Create(() => new MergedIterator<string>(true, Arrays.Stream(mergeState.fieldsProducers).Filter(Objects.NonNull).Map(v => v.GetEnumerator().AsPeekable()).ToArray()));
            Dictionary<PostingsFormat, FieldsGroup> formatToGroups = BuildFieldsGroupMapping(indexedFieldNames);
            // Merge postings
            try
            {
                foreach (KeyValuePair<PostingsFormat, FieldsGroup> ent in formatToGroups.EntrySet())
                {
                    PostingsFormat format = ent.GetKey();
                    FieldsGroup group = ent.GetValue();
                    FieldsConsumer consumer = format.FieldsConsumer(group.state);
                    toClose.Add(consumer);
                    consumer.Merge(PerFieldMergeState.RestrictFields(mergeState, group.fields), norms);
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, toClose);
                throw;
            }
        }

        private Dictionary<PostingsFormat, FieldsGroup> BuildFieldsGroupMapping(IEnumerable<string> indexedFieldNames)
        {
            // Maps a PostingsFormat instance to the suffix it should use
            Dictionary<PostingsFormat, FieldsGroup.Builder> formatToGroupBuilders = new Dictionary<PostingsFormat, FieldsGroup.Builder>();
            // Holds last suffix of each PostingFormat name
            Dictionary<string, int> suffixes = new Dictionary<string, int>();
            // Assign field -> PostingsFormat
            foreach (string field in indexedFieldNames)
            {
                FieldInfo fieldInfo = writeState.fieldInfos.FieldInfo(field);
                // TODO: This should check current format from the field attribute?
                PostingsFormat format = this.pclass.GetPostingsFormatForField(field);
                if (format == null)
                {
                    throw new InvalidOperationException("invalid null PostingsFormat for field=\"" + field + "\"");
                }

                string formatName = format.GetName();
                FieldsGroup.Builder? groupBuilder = formatToGroupBuilders.GetValueOrDefault(format);
                if (groupBuilder == null)
                {
                    // First time we are seeing this format; create a new instance
                    // bump the suffix
                    int? suffix = suffixes.GetValueOrDefaultNullable(formatName);
                    if (suffix == null)
                    {
                        suffix = 0;
                    }
                    else
                    {
                        suffix = suffix + 1;
                    }

                    suffixes.Put(formatName, suffix.Value);
                    string segmentSuffix = GetFullSegmentSuffix(field, writeState.segmentSuffix, GetSuffix(formatName, Convert.ToString(suffix, CultureInfo.InvariantCulture)));
                    groupBuilder = new FieldsGroup.Builder(suffix.Value, new SegmentWriteState(writeState, segmentSuffix));
                    formatToGroupBuilders.Put(format, groupBuilder);
                }
                else
                {
                    // we've already seen this format, so just grab its suffix
                    if (!suffixes.ContainsKey(formatName))
                    {
                        throw new InvalidOperationException("no suffix for format name: " + formatName + ", expected: " + groupBuilder.suffix);
                    }
                }

                groupBuilder.AddField(field);
                fieldInfo.PutAttributes(Map.Of(PER_FIELD_FORMAT_KEY, formatName, PER_FIELD_SUFFIX_KEY, Convert.ToString(groupBuilder.suffix, CultureInfo.InvariantCulture)));
            }

            Dictionary<PostingsFormat, FieldsGroup> formatToGroups = CollectionUtil.NewHashMap<PostingsFormat, FieldsGroup>(formatToGroupBuilders.Count);
            formatToGroupBuilders.ForEach((postingsFormat, builder) => formatToGroups.Put(postingsFormat, builder.Build()));
            return formatToGroups;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(toClose);
        }

        private readonly PerFieldPostingsFormat pclass;
    }

    private class FieldsReader : FieldsProducer
    {
        private readonly IDictionary<string, FieldsProducer> fields = new TreeMap<string, FieldsProducer>();
        private readonly Dictionary<string, FieldsProducer> formats = new Dictionary<string, FieldsProducer>();
        private readonly string segment;
        // clone for merge
        internal FieldsReader(FieldsReader other)
        {
            Dictionary<FieldsProducer, FieldsProducer> oldToNew = new IdentityHashMap<FieldsProducer, FieldsProducer>();
            // First clone all formats
            foreach (KeyValuePair<string, FieldsProducer> ent in other.formats.EntrySet())
            {
                FieldsProducer values = ent.GetValue().GetMergeInstance();
                formats.Put(ent.GetKey(), values);
                oldToNew.Put(ent.GetValue(), values);
            }

            // Then rebuild fields:
            foreach (KeyValuePair<string, FieldsProducer> ent in other.fields.EntrySet())
            {
                FieldsProducer producer = oldToNew[ent.GetValue()];
                if (Asserts.Enabled && !(producer != null))
                    throw new InvalidOperationException("producer!=null");
                fields.Put(ent.GetKey(), producer);
            }

            segment = other.segment;
        }

        public FieldsReader(SegmentReadState readState)
        {
            // Read _X.per and init each format:
            try
            {
                // Read field name -> format name
                foreach (FieldInfo fi in readState.fieldInfos)
                {
                    if (fi.GetIndexOptions() != IndexOptions.NONE)
                    {
                        string fieldName = fi.name;
                        string formatName = fi.GetAttribute(PER_FIELD_FORMAT_KEY);
                        if (formatName != null)
                        {
                            // null formatName means the field is in fieldInfos, but has no postings!
                            string suffix = fi.GetAttribute(PER_FIELD_SUFFIX_KEY);
                            if (suffix == null)
                            {
                                throw new InvalidOperationException("missing attribute: " + PER_FIELD_SUFFIX_KEY + " for field: " + fieldName);
                            }

                            PostingsFormat format = PostingsFormat.ForName(formatName);
                            string segmentSuffix = GetSuffix(formatName, suffix);
                            if (!formats.ContainsKey(segmentSuffix))
                            {
                                formats.Put(segmentSuffix, format.FieldsProducer(new SegmentReadState(readState, segmentSuffix)));
                            }

                            fields.Put(fieldName, formats[segmentSuffix]);
                        }
                    }
                }
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, formats.Values());
                throw;
            }

            this.segment = readState.segmentInfo.name;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            FieldsProducer? fieldsProducer = fields.GetOrDefault(field, null);
            return fieldsProducer == null ? null : fieldsProducer.Terms(field);
        }

        public override int Size()
        {
            return fields.Count;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(formats.Values());
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (FieldsProducer producer in formats.Values())
            {
                producer.CheckIntegrity(merge);
            }
        }

        public override FieldsProducer GetMergeInstance()
        {
            return new FieldsReader(this);
        }

        public override string ToString()
        {
            return "PerFieldPostings(segment=" + segment + " formats=" + formats.Count + ")";
        }
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new FieldsWriter(state, this);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new FieldsReader(state);
    }

    /// <summary>
    /// <para>
    /// Returns the postings format that should be used for writing new segments of <c>field</c>.
    /// </para>
    /// <para>
    /// The field to format mapping is written to the index, so this method is only invoked when
    /// writing, not when reading.
    /// </para>
    /// </summary>
    public abstract PostingsFormat GetPostingsFormatForField(string field);
}
