using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Compressing;
using Org.Apache.Lucene.Codecs.Lucene90.Compressing;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class Lucene90StoredFieldsFormat : StoredFieldsFormat
{
    /// <summary>
    /// Configuration option for stored fields.
    /// </summary>
    public enum Mode
    {
        /// <summary>
        /// Trade compression ratio for retrieval speed.
        /// </summary>
        BEST_SPEED,
        /// <summary>
        /// Trade retrieval speed for compression ratio.
        /// </summary>
        BEST_COMPRESSION
    }

    /// <summary>
    /// Attribute key for compression mode.
    /// </summary>
    public static readonly string MODE_KEY = typeof(Lucene90StoredFieldsFormat).GetSimpleName() + ".mode";
    internal readonly Mode mode;
    /// <summary>
    /// Stored fields format with default options
    /// </summary>
    public Lucene90StoredFieldsFormat() : this(Mode.BEST_SPEED)
    {
    }

    /// <summary>
    /// Stored fields format with specified mode
    /// </summary>
    public Lucene90StoredFieldsFormat(Mode mode)
    {
        this.mode = Objects.RequireNonNull(mode);
    }

    public override StoredFieldsReader FieldsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fn, Org.Apache.Lucene.Store.IOContext context)
    {
        string value = si.GetAttribute(MODE_KEY);
        if (value == null)
        {
            throw new InvalidOperationException("missing value for " + MODE_KEY + " for segment: " + si.name);
        }

        Mode mode = Mode.ValueOf(value);
        return Impl(mode).FieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter FieldsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        string previous = si.PutAttribute(MODE_KEY, mode.Name());
        if (previous != null && previous.Equals(mode.Name()) == false)
        {
            throw new InvalidOperationException("found existing value for " + MODE_KEY + " for segment: " + si.name + "old=" + previous + ", new=" + mode.Name());
        }

        return Impl(mode).FieldsWriter(directory, si, context);
    }

    internal virtual StoredFieldsFormat Impl(Mode mode)
    {
        switch (mode)
        {
            case BEST_SPEED:
                return new Lucene90CompressingStoredFieldsFormat("Lucene90StoredFieldsFastData", BEST_SPEED_MODE, BEST_SPEED_BLOCK_LENGTH, 1024, 10);
            case BEST_COMPRESSION:
                return new Lucene90CompressingStoredFieldsFormat("Lucene90StoredFieldsHighData", BEST_COMPRESSION_MODE, BEST_COMPRESSION_BLOCK_LENGTH, 4096, 10);
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    // Shoot for 10 sub blocks of 48kB each.
    private static readonly int BEST_COMPRESSION_BLOCK_LENGTH = 10 * 48 * 1024;
    /// <summary>
    /// Compression mode for {@link Mode#BEST_COMPRESSION}
    /// </summary>
    public static readonly CompressionMode BEST_COMPRESSION_MODE = new DeflateWithPresetDictCompressionMode();
    // Shoot for 10 sub blocks of 8kB each.
    private static readonly int BEST_SPEED_BLOCK_LENGTH = 10 * 8 * 1024;
    /// <summary>
    /// Compression mode for {@link Mode#BEST_SPEED}
    /// </summary>
    public static readonly CompressionMode BEST_SPEED_MODE = new LZ4WithPresetDictCompressionMode();
}