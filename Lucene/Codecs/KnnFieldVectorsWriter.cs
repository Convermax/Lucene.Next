using Lucene.Util;
using Lucene.Document.Column;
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

namespace Lucene.Codecs;
public abstract class KnnFieldVectorsWriter<T> : KnnFieldVectorsWriter, Accountable
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnFieldVectorsWriter()
    {
    }

    /// <summary>
    /// Add new docID with its vector value to the given field for indexing. Doc IDs must be added in
    /// increasing order.
    /// </summary>
    public abstract void AddValue(int docID, T vectorValue);

    /// <summary>
    /// Add {@code values.size()} vectors for the consecutive doc IDs {@code [firstDocID, firstDocID +
    /// values.size())}. {@code firstDocID} must be greater than every doc ID added so far, and every
    /// vector has exactly {@code values.dimension()} elements, which matches the field's dimension.
    /// Implementations must consume exactly {@code values.size()} vectors.
    ///
    /// <p>The cursor may throw while it is being consumed, for example when a vector fails validation.
    /// In that case the documents of the whole batch are marked as deleted, but the writer must remain
    /// in a consistent state: every doc ID it has recorded must have its vector. Validation runs after
    /// the copy, so when {@link VectorValuesCursor#fill} throws, the destination may already hold the
    /// rejected vectors; record doc IDs and vectors only after {@code fill} has returned.
    ///
    /// <p>The default implementation calls {@link #addValue} once per vector. Override for a more
    /// efficient bulk path. A writer that wraps another field writer should forward this method to it,
    /// otherwise the delegate's override is never reached.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual void AddDenseValues(int firstDocID, VectorValuesCursor<T> values)
    {
        int size = values.Size();
        for (int i = 0; i < size; i++)
        {
            AddValue(firstDocID + i, values.Next());
        }
    }

    /// <summary>
    /// Used to copy values being indexed to internal storage.
    /// </summary>
    /// <param name = "vectorValue">an array containing the vector value to add</param>
    /// <returns>a copy of the value; a new array</returns>
    public abstract T CopyValue(T vectorValue);
    public abstract long RamBytesUsed();
}

public interface KnnFieldVectorsWriter
{

}