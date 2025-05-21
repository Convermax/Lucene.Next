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

namespace Org.Apache.Lucene.Index;
public enum MergeTrigger
{
    /// <summary>
    /// Merge was triggered by a segment flush.
    /// </summary>
    SEGMENT_FLUSH,
    /// <summary>
    /// Merge was triggered by a full flush. Full flushes can be caused by a commit, NRT reader reopen
    /// or a close call on the index writer.
    /// </summary>
    FULL_FLUSH,
    /// <summary>
    /// Merge has been triggered explicitly by the user.
    /// </summary>
    EXPLICIT,
    /// <summary>
    /// Merge was triggered by a successfully finished merge.
    /// </summary>
    MERGE_FINISHED,
    /// <summary>
    /// Merge was triggered by a closing IndexWriter.
    /// </summary>
    CLOSING,
    /// <summary>
    /// Merge was triggered on commit.
    /// </summary>
    COMMIT,
    /// <summary>
    /// Merge was triggered on opening NRT readers.
    /// </summary>
    GET_READER,
    /// <summary>
    /// Merge was triggered by an {@link IndexWriter#addIndexes(CodecReader...)} operation
    /// </summary>
    ADD_INDEXES
}