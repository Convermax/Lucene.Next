using static Org.Apache.Lucene.Index.PointValues;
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

namespace Org.Apache.Lucene.Codecs;
public abstract class MutablePointTree : Org.Apache.Lucene.Index.PointValues.PointTree
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected MutablePointTree()
    {
    }

    /// <summary>
    /// Set {@code packedValue} with a reference to the packed bytes of the i-th value.
    /// </summary>
    public abstract void GetValue(int i, BytesRef packedValue);
    /// <summary>
    /// Get the k-th byte of the i-th value.
    /// </summary>
    public abstract byte GetByteAt(int i, int k);
    /// <summary>
    /// Return the doc ID of the i-th value.
    /// </summary>
    public abstract int GetDocID(int i);
    /// <summary>
    /// Swap the i-th and j-th values.
    /// </summary>
    public abstract void Swap(int i, int j);
    /// <summary>
    /// Save the i-th value into the j-th position in temporary storage.
    /// </summary>
    public abstract void Save(int i, int j);
    /// <summary>
    /// Restore values between i-th and j-th(excluding) in temporary storage into original storage.
    /// </summary>
    public abstract void Restore(int i, int j);
    public Org.Apache.Lucene.Index.PointValues.PointTree Clone()
    {
        throw new NotSupportedException();
    }

    public bool MoveToChild()
    {
        return false;
    }

    public bool MoveToSibling()
    {
        return false;
    }

    public bool MoveToParent()
    {
        return false;
    }

    public virtual byte[] GetMinPackedValue()
    {
        throw new NotSupportedException();
    }

    public virtual byte[] GetMaxPackedValue()
    {
        throw new NotSupportedException();
    }

    public virtual void VisitDocIDs(Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        throw new NotSupportedException();
    }

    public abstract long Size();
    public abstract void VisitDocValues(Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor);
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}