using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Codecs.Simpletext;
public class SimpleTextTermVectorsFormat : TermVectorsFormat
{
    public override TermVectorsReader VectorsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Lucene.Store.IOContext context)
    {
        return new SimpleTextTermVectorsReader(directory, segmentInfo, context);
    }

    public override TermVectorsWriter VectorsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, Lucene.Store.IOContext context)
    {
        return new SimpleTextTermVectorsWriter(directory, segmentInfo.name, context);
    }
}