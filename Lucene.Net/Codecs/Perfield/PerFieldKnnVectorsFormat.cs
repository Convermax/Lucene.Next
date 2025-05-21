using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
public abstract class PerFieldKnnVectorsFormat : KnnVectorsFormat
{
    /// <summary>
    /// Name of this {@link KnnVectorsFormat}.
    /// </summary>
    public static readonly string PER_FIELD_NAME = "PerFieldVectors90";
    /// <summary>
    /// {@link FieldInfo} attribute name used to store the format name for each field.
    /// </summary>
    public static readonly string PER_FIELD_FORMAT_KEY = typeof(PerFieldKnnVectorsFormat).GetSimpleName() + ".format";
    /// <summary>
    /// {@link FieldInfo} attribute name used to store the segment suffix name for each field.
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
        return new FieldsWriter(state);
    }

    public override KnnVectorsReader FieldsReader(SegmentReadState state)
    {
        return new FieldsReader(state);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return GetKnnVectorsFormatForField(fieldName).GetMaxDimensions(fieldName);
    }

    /// <summary>
    /// Returns the numeric vector format that should be used for writing new segments of <code>field
    /// </code>.
    /// 
    /// <p>The field to format mapping is written to the index, so this method is only invoked when
    /// writing, not when reading.
    /// </summary>
    public abstract KnnVectorsFormat GetKnnVectorsFormatForField(string field);
    private class FieldsWriter : KnnVectorsWriter
    {
        private readonly Dictionary<KnnVectorsFormat, WriterAndSuffix> formats;
        private readonly Dictionary<string, int> suffixes = new Dictionary();
        private readonly SegmentWriteState segmentWriteState;
        internal FieldsWriter(SegmentWriteState segmentWriteState)
        {
            this.segmentWriteState = segmentWriteState;
            formats = new Dictionary();
        }

        public override KnnFieldVectorsWriter<object> AddField(FieldInfo fieldInfo)
        {
            KnnVectorsWriter writer = GetInstance(fieldInfo);
            return writer.AddField(fieldInfo);
        }

        public override void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
        {
            foreach (WriterAndSuffix was in formats.Values())
            {
                was.writer.Flush(maxDoc, sortMap);
            }
        }

        public override void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
        {
            GetInstance(fieldInfo).MergeOneField(fieldInfo, mergeState);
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
            field.PutAttribute(PER_FIELD_FORMAT_KEY, formatName);
            int suffix;
            WriterAndSuffix writerAndSuffix = formats[format];
            if (writerAndSuffix == null)
            {
                suffix = suffixes[formatName];
                if (suffix == null)
                {
                    suffix = 0;
                }
                else
                {
                    suffix = suffix + 1;
                }

                suffixes.Put(formatName, suffix);
                string segmentSuffix = GetFullSegmentSuffix(segmentWriteState.segmentSuffix, GetSuffix(formatName, Convert.ToString(suffix)));
                writerAndSuffix = new WriterAndSuffix(format.FieldsWriter(new SegmentWriteState(segmentWriteState, segmentSuffix)), suffix);
                formats.Put(format, writerAndSuffix);
            }
            else
            {
                // we've already seen this format, so just grab its suffix
                if (!(suffixes.ContainsKey(formatName)))
                    Debug.Fail("suffixes.ContainsKey(formatName)");
                suffix = writerAndSuffix.suffix;
            }

            field.PutAttribute(PER_FIELD_SUFFIX_KEY, Convert.ToString(suffix));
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
    public class FieldsReader : KnnVectorsReader
    {
        private readonly Dictionary<string, KnnVectorsReader> fields = new Dictionary();
        /// <summary>
        /// Create a FieldsReader over a segment, opening VectorReaders for each KnnVectorsFormat
        /// specified by the indexed numeric vector fields.
        /// </summary>
        /// <param name = "readState">defines the fields</param>
        /// <exception cref = "IOException">if one of the delegate readers throws</exception>
        public FieldsReader(SegmentReadState readState)
        {
            // Init each unique format:
            bool success = false;
            Dictionary<string, KnnVectorsReader> formats = new Dictionary();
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
        }

        /// <summary>
        /// Return the underlying VectorReader for the given field
        /// </summary>
        /// <param name = "field">the name of a numeric vector field</param>
        public virtual KnnVectorsReader GetFieldReader(string field)
        {
            return fields[field];
        }

        public override void CheckIntegrity()
        {
            foreach (KnnVectorsReader reader in fields.Values())
            {
                reader.CheckIntegrity();
            }
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            KnnVectorsReader knnVectorsReader = fields[field];
            if (knnVectorsReader == null)
            {
                return null;
            }
            else
            {
                return knnVectorsReader.GetFloatVectorValues(field);
            }
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            KnnVectorsReader knnVectorsReader = fields[field];
            if (knnVectorsReader == null)
            {
                return null;
            }
            else
            {
                return knnVectorsReader.GetByteVectorValues(field);
            }
        }

        public override void Search(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
            fields[field].Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
            fields[field].Search(field, target, knnCollector, acceptDocs);
        }

        public override void Dispose()
        {
            IOUtils.Dispose(fields.Values());
        }
    }

    internal static string GetSuffix(string formatName, string suffix)
    {
        return formatName + "_" + suffix;
    }

    internal static string GetFullSegmentSuffix(string outerSegmentSuffix, string segmentSuffix)
    {
        if (outerSegmentSuffix.Length() == 0)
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