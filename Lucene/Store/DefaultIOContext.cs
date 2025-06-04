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

namespace Lucene.Store;
record DefaultIOContext(HashSet<FileOpenHint> hints) : Lucene.Store.IOContext
{
    public DefaultIOContext(HashSet<FileOpenHint> hints)
    {
        this.hints = Set.CopyOf(Objects.RequireNonNull(hints));
        // there should only be one hint of each type in the IOContext
        Dictionary<Type, IList<FileOpenHint>> hintClasses = hints.Stream().Collect(Collectors.GroupingBy(IOContext.FileOpenHint.GetType()));
        foreach (var hintType in hintClasses.EntrySet())
        {
            if (hintType.GetValue().Count > 1)
            {
                throw new ArgumentException("Multiple hints of type " + hintType + " specified");
            }
        }
    }

    public DefaultIOContext(params FileOpenHint[] hints) : this(Set.Of(hints))
    {
    }

    public virtual Context Context()
    {
        return Context.DEFAULT;
    }

    public virtual MergeInfo MergeInfo()
    {
        return null;
    }

    public virtual FlushInfo FlushInfo()
    {
        return null;
    }

    public virtual Lucene.Store.IOContext WithHints(params FileOpenHint[] hints)
    {
        return new DefaultIOContext(hints);
    }

    public System.Collections.Generic.HashSet<Lucene.Store.IOContext.FileOpenHint> Hints()
    {
        throw new NotImplementedException();
    }

    public Lucene.Store.IOContext WithHints(Lucene.Store.IOContext.FileOpenHint hints)
    {
        throw new NotImplementedException();
    }

    Lucene.Store.IOContext.Context Lucene.Store.IOContext.Context()
    {
        return Context();
    }
}