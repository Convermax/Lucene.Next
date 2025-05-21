using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
public abstract class StoredFields
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFields()
    {
    }

    /// <summary>
    /// Optional method: Give a hint to this {@link StoredFields} instance that the given document will
    /// be read in the near future. This typically delegates to {@link IndexInput#prefetch} and is
    /// useful to parallelize I/O across multiple documents.
    /// 
    /// <p>NOTE: This API is expected to be called on a small enough set of doc IDs that they could all
    /// fit in the page cache. If you plan on retrieving a very large number of documents, it may be a
    /// good idea to perform calls to {@link #prefetch} and {@link #document} in batches instead of
    /// prefetching all documents up-front.
    /// </summary>
    public virtual void Prefetch(int docID)
    {
    }

    // IndexableField
    public Org.Apache.Lucene.Document.Document Document(int docID)
    {
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor();
        Document(docID, visitor);
        return visitor.GetDocument();
    }

    /// <summary>
    /// Expert: visits the fields of a stored document, for custom processing/loading of each field. If
    /// you simply want to load all fields, use {@link #document(int)}. If you want to load a subset,
    /// use {@link DocumentStoredFieldVisitor}.
    /// </summary>
    public abstract void Document(int docID, StoredFieldVisitor visitor);
    /// <summary>
    /// Like {@link #document(int)} but only loads the specified fields. Note that this is simply sugar
    /// for {@link DocumentStoredFieldVisitor#DocumentStoredFieldVisitor(Set)}.
    /// </summary>
    public Org.Apache.Lucene.Document.Document Document(int docID, HashSet<string> fieldsToLoad)
    {
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor(fieldsToLoad);
        Document(docID, visitor);
        return visitor.GetDocument();
    }
}