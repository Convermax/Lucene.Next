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

namespace Org.Apache.Lucene.Codecs;
public abstract class StoredFieldsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldsFormat()
    {
    }

    /// <summary>
    /// Returns a {@link StoredFieldsReader} to load stored fields.
    /// </summary>
    public abstract StoredFieldsReader FieldsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fn, Org.Apache.Lucene.Store.IOContext context);
    /// <summary>
    /// Returns a {@link StoredFieldsWriter} to write stored fields.
    /// </summary>
    public abstract StoredFieldsWriter FieldsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context);
}