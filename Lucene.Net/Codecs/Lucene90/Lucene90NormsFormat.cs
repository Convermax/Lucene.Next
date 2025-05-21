using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
public class Lucene90NormsFormat : NormsFormat
{
    /// <summary>
    /// Sole Constructor
    /// </summary>
    public Lucene90NormsFormat()
    {
    }

    public override NormsConsumer NormsConsumer(SegmentWriteState state)
    {
        return new Lucene90NormsConsumer(state, DATA_CODEC, DATA_EXTENSION, METADATA_CODEC, METADATA_EXTENSION);
    }

    public override NormsProducer NormsProducer(SegmentReadState state)
    {
        return new Lucene90NormsProducer(state, DATA_CODEC, DATA_EXTENSION, METADATA_CODEC, METADATA_EXTENSION);
    }

    private static readonly string DATA_CODEC = "Lucene90NormsData";
    private static readonly string DATA_EXTENSION = "nvd";
    private static readonly string METADATA_CODEC = "Lucene90NormsMetadata";
    private static readonly string METADATA_EXTENSION = "nvm";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
}