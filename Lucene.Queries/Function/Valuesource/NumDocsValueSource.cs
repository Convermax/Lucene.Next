using Lucene.Index;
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
public class NumDocsValueSource : ValueSource
{
    public virtual string Name()
    {
        return "numdocs";
    }

    public override string Description()
    {
        return Name() + "()";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        // Searcher has no numdocs so we must use the reader instead
        return new DocFreqValueSource.ConstIntDocValues(ReaderUtil.GetTopLevelContext(readerContext).Reader().NumDocs(), this);
    }

    public override bool Equals(object o)
    {
        return this.GetType() == o.GetType();
    }

    public override int GetHashCode()
    {
        return this.GetType().GetHashCode();
    }
}