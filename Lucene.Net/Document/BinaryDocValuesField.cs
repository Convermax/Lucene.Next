using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Document;
public class BinaryDocValuesField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// Type for straight bytes DocValues.
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    static BinaryDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.BINARY);
        TYPE.Freeze();
    }

    /// <summary>
    /// Create a new binary DocValues field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">binary content</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public BinaryDocValuesField(string name, BytesRef value) : base(name, TYPE)
    {
        fieldsData = value;
    }
}