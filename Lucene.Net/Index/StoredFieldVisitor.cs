using Lucene.Document;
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

namespace Lucene.Index;
public abstract class StoredFieldVisitor
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldVisitor()
    {
    }

    /// <summary>
    /// Expert: Process a binary field directly from the {@link StoredFieldDataInput}. Implementors of
    /// this method must read {@code StoredFieldDataInput#length} bytes from the given {@link
    /// StoredFieldDataInput}. The default implementation reads all bytes in a newly created byte array
    /// and calls {@link #binaryField(FieldInfo, byte[])}.
    /// </summary>
    /// <param name = "value">the stored field data input.</param>
    public virtual void BinaryField(FieldInfo fieldInfo, StoredFieldDataInput value)
    {
        int length = value.length();
        byte[] data = new byte[length];
        value.GetDataInput().ReadBytes(data, 0, value.GetLength());
        BinaryField(fieldInfo, data);
    }

    /// <summary>
    /// Process a binary field.
    /// </summary>
    /// <param name = "value">newly allocated byte array with the binary contents.</param>
    public virtual void BinaryField(FieldInfo fieldInfo, byte[] value)
    {
    }

    /// <summary>
    /// Process a string field.
    /// </summary>
    public virtual void StringField(FieldInfo fieldInfo, string value)
    {
    }

    /// <summary>
    /// Process an int numeric field.
    /// </summary>
    public virtual void IntField(FieldInfo fieldInfo, int value)
    {
    }

    /// <summary>
    /// Process a long numeric field.
    /// </summary>
    public virtual void LongField(FieldInfo fieldInfo, long value)
    {
    }

    /// <summary>
    /// Process a float numeric field.
    /// </summary>
    public virtual void FloatField(FieldInfo fieldInfo, float value)
    {
    }

    /// <summary>
    /// Process a double numeric field.
    /// </summary>
    public virtual void DoubleField(FieldInfo fieldInfo, double value)
    {
    }

    /// <summary>
    /// Hook before processing a field. Before a field is processed, this method is invoked so that
    /// subclasses can return a {@link Status} representing whether they need that particular field or
    /// not, or to stop processing entirely.
    /// </summary>
    public abstract Status NeedsField(FieldInfo fieldInfo);
    /// <summary>
    /// Enumeration of possible return values for {@link #needsField}.
    /// </summary>
    public enum Status
    {
        /// <summary>
        /// YES: the field should be visited.
        /// </summary>
        YES,
        /// <summary>
        /// NO: don't visit this field, but continue processing fields for this document.
        /// </summary>
        NO,
        /// <summary>
        /// STOP: don't visit this field and stop processing any other fields for this document.
        /// </summary>
        STOP
    }
}