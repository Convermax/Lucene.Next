using Lucene.Queries.Function;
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
public abstract class FieldCacheSource : ValueSource
{
    protected readonly string field;
    public FieldCacheSource(string field)
    {
        this.field = field;
    }

    public virtual string GetField()
    {
        return field;
    }

    public override string Description()
    {
        return field;
    }

    public override bool Equals(object o)
    {
        if (!(o is FieldCacheSource))
            return false;
        FieldCacheSource other = (FieldCacheSource)(o);
        return this.field.Equals(other.field);
    }

    public override int GetHashCode()
    {
        return field.GetHashCode();
    }
}