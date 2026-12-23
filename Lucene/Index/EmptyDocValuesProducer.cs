using Lucene.Codecs;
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
public abstract class EmptyDocValuesProducer : DocValuesProducer
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected EmptyDocValuesProducer()
    {
    }

    public override NumericDocValues GetNumeric(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Closes this doc values producer.
    /// </summary>
    public override void Dispose()
    {
        throw new NotSupportedException();
    }
}