using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Hnsw;
public abstract class FlatFieldVectorsWriter<T> : KnnFieldVectorsWriter<T>
{
    /// <summary>
    /// </summary>
    /// <returns>a list of vectors to be written</returns>
    public abstract IList<T> GetVectors();
    /// <summary>
    /// </summary>
    /// <returns>the docsWithFieldSet for the field writer</returns>
    public abstract DocsWithFieldSet GetDocsWithFieldSet();
    /// <summary>
    /// indicates that this writer is done and no new vectors are allowed to be added
    /// </summary>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public abstract void Finish();
    /// <summary>
    /// </summary>
    /// <returns>true if the writer is done and no new vectors are allowed to be added</returns>
    public abstract bool IsFinished();
}