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
public class FloatDocValuesField : NumericDocValuesField
{
    /// <summary>
    /// Creates a new DocValues field with the specified 32-bit float value
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">32-bit float value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public FloatDocValuesField(string name, float value) : base(name, Float.FloatToRawIntBits(value))
    {
    }

    public override void SetFloatValue(float value)
    {
        base.SetLongValue(Float.FloatToRawIntBits(value));
    }

    public override void SetLongValue(long value)
    {
        throw new ArgumentException("cannot change value type from Float to Long");
    }
}