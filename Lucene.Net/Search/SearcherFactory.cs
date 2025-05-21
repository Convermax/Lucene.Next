using Org.Apache.Lucene.Index;
// javadocs
using Org.Apache.Lucene.Search.Similarities;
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

namespace Org.Apache.Lucene.Search;
public class SearcherFactory
{
    /// <summary>
    /// Returns a new IndexSearcher over the given reader.
    /// </summary>
    /// <param name = "reader">the reader to create a new searcher for</param>
    /// <param name = "previousReader">the reader previously used to create a new searcher. This can be <code>
    ///     null</code> if unknown or if the given reader is the initially opened reader. If this
    ///     reader is non-null it can be used to find newly opened segments compared to the new reader
    ///     to warm the searcher up before returning.</param>
    public virtual IndexSearcher NewSearcher(IndexReader reader, IndexReader previousReader)
    {
        return new IndexSearcher(reader);
    }
}