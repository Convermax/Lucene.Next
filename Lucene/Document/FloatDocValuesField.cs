using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Microsoft.VisualBasic.FileIO;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Document;
public class FloatDocValuesField : NumericDocValuesField
{
    /// <summary>
    /// Creates a new DocValues field with the specified 32-bit float value
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">32-bit float value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    public FloatDocValuesField(string name, float value) : base(name, FloatUtils.FloatToRawIntBits(value))
    {
    }
    public FloatDocValuesField(string name, float value,  FieldType type) : base(name, FloatUtils.FloatToRawIntBits(value), type)
    {
    }

    public override void SetFloatValue(float value)
    {
        base.SetLongValue(FloatUtils.FloatToRawIntBits(value));
    }

    public override void SetLongValue(long value)
    {
        throw new ArgumentException("cannot change value type from Float to Long");
    }
}