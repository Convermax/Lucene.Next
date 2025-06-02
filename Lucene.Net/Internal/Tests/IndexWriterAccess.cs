using Lucene.Index;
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

namespace Lucene.Internal.Tests;
public interface IndexWriterAccess
{
    string SegString(Lucene.Index.IndexWriter iw);
    int GetSegmentCount(Lucene.Index.IndexWriter iw);
    bool IsClosed(Lucene.Index.IndexWriter iw);
    Lucene.Index.DirectoryReader GetReader(Lucene.Index.IndexWriter iw, bool applyDeletions, bool writeAllDeletes);
    int GetDocWriterThreadPoolSize(Lucene.Index.IndexWriter iw);
    bool IsDeleterClosed(Lucene.Index.IndexWriter iw);
    SegmentCommitInfo NewestSegment(Lucene.Index.IndexWriter iw);
}