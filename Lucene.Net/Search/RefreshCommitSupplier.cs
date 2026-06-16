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

namespace Lucene.Search;
public interface RefreshCommitSupplier
{
    /// <summary>
    /// Expert: Returns the index commit that searcher should refresh on. A null return value (default)
    /// indicates reader should refresh on the latest commit.
    /// </summary>
    /// <param name = "reader">DirectoryReader to refresh</param>
    IndexCommit GetSearcherRefreshCommit(Lucene.Index.DirectoryReader reader)
    {
        return null;
    }
}