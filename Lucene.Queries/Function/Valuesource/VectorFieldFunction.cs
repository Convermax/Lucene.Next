using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Search;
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

namespace Lucene.Queries.Function.Valuesource;
public abstract class VectorFieldFunction : FunctionValues
{
    protected readonly ValueSource valueSource;
    internal int lastDocID;
    protected VectorFieldFunction(ValueSource valueSource)
    {
        this.valueSource = valueSource;
    }

    protected abstract DocIdSetIterator GetVectorIterator();
    public override string ToString(int doc)
    {
        return valueSource.Description() + StrVal(doc);
    }

    public override bool Exists(int doc)
    {
        if (doc < lastDocID)
        {
            throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
        }

        lastDocID = doc;
        int curDocID = GetVectorIterator().DocID();
        if (doc > curDocID)
        {
            curDocID = GetVectorIterator().Advance(doc);
        }

        return doc == curDocID;
    }

    /// <summary>
    /// Checks the Vector Encoding of a field
    /// </summary>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with vectors.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has vectors, but using a different encoding</exception>
    /// <remarks>
    /// @lucene.internal
    /// @lucene.experimental
    /// </remarks>
    internal static void CheckField(LeafReader @in, string field, VectorEncoding expectedEncoding)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null)
        {
            VectorEncoding? actual = fi.HasVectorValues() ? fi.GetVectorEncoding() : null;
            if (expectedEncoding != actual)
            {
                throw new InvalidOperationException("Unexpected vector encoding (" + actual + ") for field " + field + "(expected=" + expectedEncoding + ")");
            }
        }
    }
}