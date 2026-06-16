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

namespace Lucene.Document.Column;
public abstract class ColumnBatch
{
    /// <summary>
    /// Returns the number of documents in this batch. All column doc-ids must be in the range [0,
    /// numDocs()).
    /// </summary>
    public abstract int NumDocs();
    /// <summary>
    /// Returns the columns in this batch. Each column covers one indexing feature (inversion, stored,
    /// doc values, points, or vectors) of a field across all documents in the batch.
    /// 
    /// <p>Multiple columns may share a field name to combine distinct features — for example, a stored
    /// {@link BinaryColumn} alongside a separate inverted column for the same field — but each feature
    /// must be carried by exactly one column. Multi-valued fields must use a single column whose tuple
    /// cursor emits multiple values per doc-id; a feature must not be split across columns.
    /// </summary>
    public abstract IEnumerable<Column> Columns();
}