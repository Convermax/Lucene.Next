using Lucene.Codecs;
using Lucene.Index;
using Lucene.Util.Bkd;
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

namespace Lucene.Codecs.Lucene90;
public sealed class Lucene90PointsFormat : PointsFormat
{
    internal static readonly string DATA_CODEC_NAME = "Lucene90PointsFormatData";
    internal static readonly string INDEX_CODEC_NAME = "Lucene90PointsFormatIndex";
    internal static readonly string META_CODEC_NAME = "Lucene90PointsFormatMeta";
    /// <summary>
    /// Filename extension for the leaf blocks
    /// </summary>
    public static readonly string DATA_EXTENSION = "kdd";
    /// <summary>
    /// Filename extension for the index per field
    /// </summary>
    public static readonly string INDEX_EXTENSION = "kdi";
    /// <summary>
    /// Filename extension for the meta per field
    /// </summary>
    public static readonly string META_EXTENSION = "kdm";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_BKD_VECTORIZED_BPV24 = 1;
    internal static readonly int VERSION_CURRENT = VERSION_BKD_VECTORIZED_BPV24;
    private static readonly Dictionary<int, int> VERSION_TO_BKD_VERSION = Map.Of(VERSION_START, BKDWriter.VERSION_META_FILE, VERSION_BKD_VECTORIZED_BPV24, BKDWriter.VERSION_VECTORIZE_BPV24_AND_INTRODUCE_BPV21);
    private readonly int version;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene90PointsFormat() : this(VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructor that takes a version. This is used for testing with older versions.
    /// </summary>
    internal Lucene90PointsFormat(int version)
    {
        if (VERSION_TO_BKD_VERSION.ContainsKey(version) == false)
        {
            throw new ArgumentException("Invalid version: " + version);
        }

        this.version = version;
    }

    public override PointsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene90PointsWriter(state, version);
    }

    public override PointsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene90PointsReader(state);
    }

    internal static int BkdVersion(int version)
    {
        return VERSION_TO_BKD_VERSION[version];
    }
}