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
using Number = System.DummyNumber;

namespace Lucene.Queries.Function.Valuesource;
public abstract class ConstNumberSource : ValueSource
{
    public abstract int GetInt();
    public abstract long GetLong();
    public abstract float GetFloat();
    public abstract double GetDouble();
    public abstract Number GetNumber();
    public abstract bool GetBool();
}