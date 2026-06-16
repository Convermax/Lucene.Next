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

namespace Lucene.Misc.Index;
public interface IndexReorderer
{
    /// <summary>
    /// Returns a mapping from old to new docids.
    /// </summary>
    /// <param name = "reader">the reader whose docs are to be reordered</param>
    /// <param name = "tempDir">temporary files may be stored here while reordering.</param>
    /// <param name = "executor">may be used to parallelize reordering work.</param>
    Lucene.Index.Sorter.DocMap ComputeDocMap(CodecReader reader, Lucene.Store.Directory tempDir, Executor executor);
}