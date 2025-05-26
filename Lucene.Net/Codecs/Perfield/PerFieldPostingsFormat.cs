using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.FilterLeafReader;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Perfield;
public abstract class PerFieldPostingsFormat : PostingsFormat
{
    /// <summary>
    /// Name of this {@link PostingsFormat}.
    /// </summary>
    public static readonly string PER_FIELD_NAME = "PerField40";
    /// <summary>
    /// {@link FieldInfo} attribute name used to store the format name for each field.
    /// </summary>
    public static readonly string PER_FIELD_FORMAT_KEY = typeof(PerFieldPostingsFormat).GetSimpleName() + ".format";
    /// <summary>
    /// {@link FieldInfo} attribute name used to store the segment suffix name for each field.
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
                fields = new HashSet();
            }

            internal virtual Org.Apache.Lucene.Search.BooleanQuery.Builder AddField(string field)
            {
                fields.Add(field);
                return this;
            }

            internal virtual FieldsGroup Build()
            {
                IList<string> fieldList = new List(fields);
                fieldList.Sort(null);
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
        if (outerSegmentSuffix.Length() == 0)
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
        public FieldsWriter(SegmentWriteState writeState)
        {
            this.writeState = writeState;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            Dictionary<PostingsFormat, FieldsGroup> formatToGroups = BuildFieldsGroupMapping(fields);
            // Write postings
            bool success = false;
            try
            {
                foreach (KeyValuePair<PostingsFormat, FieldsGroup> ent in formatToGroups.EntrySet())
                {
                    PostingsFormat format = ent.GetKey();
                    FieldsGroup group = ent.GetValue();
                    // Exposes only the fields from this group:
                    Fields maskedFields = new AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterFields(fields, group);
                    FieldsConsumer consumer = format.FieldsConsumer(group.state);
                    toClose.Add(consumer);
                    consumer.Write(maskedFields, norms);
                }

                success = true;
            }
            finally
            {
                if (!success)
                {
                    IOUtils.CloseWhileHandlingException(toClose);
                }
            }
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterFields : Org.Apache.Lucene.Index.FilterLeafReader.FilterFields
        {
            public override IEnumerator<string> GetEnumerator()
            {
                return group.fields.GetEnumerator();
            }

            private readonly Org.Apache.Lucene.Index.Fields fields;
            private readonly FieldsGroup group;
            public AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterFields(Org.Apache.Lucene.Index.Fields fields, FieldsGroup group) : base(fields)
            {
                this.fields = fields;
                this.group = group;
            }
        }

        public override void Merge(MergeState mergeState, NormsProducer norms)
        {
            IEnumerable<string> indexedFieldNames = (() => new MergedIterator(true, DummyArrays.Stream(mergeState.fieldsProducers).Filter(Objects.NonNull()).Map(FieldsProducer.GetEnumerator()).ToArray<Iterator[]>()));
            Dictionary<PostingsFormat, FieldsGroup> formatToGroups = BuildFieldsGroupMapping(indexedFieldNames);
            // Merge postings
            bool success = false;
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

                success = true;
            }
            finally
            {
                if (!success)
                {
                    IOUtils.CloseWhileHandlingException(toClose);
                }
            }
        }

        private Dictionary<PostingsFormat, FieldsGroup> BuildFieldsGroupMapping(IEnumerable<string> indexedFieldNames)
        {
            // Maps a PostingsFormat instance to the suffix it should use
            Dictionary<PostingsFormat, FieldsGroup.Builder> formatToGroupBuilders = new Dictionary();
            // Holds last suffix of each PostingFormat name
            Dictionary<string, int> suffixes = new Dictionary();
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
                FieldsGroup.Builder groupBuilder = formatToGroupBuilders[format];
                if (groupBuilder == null)
                {
                    // First time we are seeing this format; create a new instance
                    // bump the suffix
                    int suffix = suffixes[formatName];
                    if (suffix == null)
                    {
                        suffix = 0;
                    }
                    else
                    {
                        suffix = suffix + 1;
                    }

                    suffixes.Put(formatName, suffix);
                    string segmentSuffix = GetFullSegmentSuffix(field, writeState.segmentSuffix, GetSuffix(formatName, Convert.ToString(suffix)));
                    groupBuilder = new FieldsGroup.Builder(suffix, new SegmentWriteState(writeState, segmentSuffix));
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
                fieldInfo.PutAttribute(PER_FIELD_FORMAT_KEY, formatName);
                fieldInfo.PutAttribute(PER_FIELD_SUFFIX_KEY, Convert.ToString(groupBuilder.suffix));
            }

            Dictionary<PostingsFormat, FieldsGroup> formatToGroups = CollectionUtil.NewHashMap(formatToGroupBuilders.Count);
            formatToGroupBuilders.ForEach(((postingsFormat, builder) => formatToGroups.Put(postingsFormat, builder.Build())));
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
        private readonly Dictionary<string, FieldsProducer> fields = new TreeMap();
        private readonly Dictionary<string, FieldsProducer> formats = new Dictionary();
        private readonly string segment;
        // clone for merge
        internal FieldsReader(FieldsReader other)
        {
            Dictionary<FieldsProducer, FieldsProducer> oldToNew = new IdentityHashMap();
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
                if (!(producer != null))
                    Debug.Fail("producer!=null");
                fields.Put(ent.GetKey(), producer);
            }

            segment = other.segment;
        }

        public FieldsReader(SegmentReadState readState)
        {
            // Read _X.per and init each format:
            bool success = false;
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

                success = true;
            }
            finally
            {
                if (!success)
                {
                    IOUtils.CloseWhileHandlingException(formats.Values());
                }
            }

            this.segment = readState.segmentInfo.name;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            FieldsProducer fieldsProducer = fields[field];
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

        public override void CheckIntegrity()
        {
            foreach (FieldsProducer producer in formats.Values())
            {
                producer.CheckIntegrity();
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
        return new FieldsWriter(state);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new FieldsReader(state);
    }

    /// <summary>
    /// Returns the postings format that should be used for writing new segments of <code>field</code>.
    /// 
    /// <p>The field to format mapping is written to the index, so this method is only invoked when
    /// writing, not when reading.
    /// </summary>
    public abstract PostingsFormat GetPostingsFormatForField(string field);
}