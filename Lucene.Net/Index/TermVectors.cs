using Org.Apache.Lucene.Analysis.Tokenattributes;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public abstract class TermVectors
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectors()
    {
    }

    /// <summary>
    /// Returns term vectors for this document, or null if term vectors were not indexed.
    /// 
    /// <p>The returned Fields instance acts like a single-document inverted index (the docID will be
    /// 0). If offsets are available they are in an {@link OffsetAttribute} available from the {@link
    /// PostingsEnum}.
    /// </summary>
    public abstract Fields Get(int doc);
    /// <summary>
    /// Retrieve term vector for this document and field, or null if term vectors were not indexed.
    /// 
    /// <p>The returned Terms instance acts like a single-document inverted index (the docID will be
    /// 0). If offsets are available they are in an {@link OffsetAttribute} available from the {@link
    /// PostingsEnum}.
    /// </summary>
    public Terms Get(int doc, string field)
    {
        Fields vectors = Get(doc);
        if (vectors == null)
        {
            return null;
        }

        return vectors.Terms(field);
    }

    /// <summary>
    /// Instance that never returns term vectors
    /// </summary>
    public static readonly TermVectors EMPTY = new AnonymousTermVectors();
    private sealed class AnonymousTermVectors : TermVectors
    {
        public override Fields Get(int doc)
        {
            return null;
        }
    }

    public Org.Apache.Lucene.Index.Fields this[int doc]
    {
        get
        {
            return Get(doc);
        }
    }
}