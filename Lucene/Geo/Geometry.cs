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

namespace Lucene.Geo;
public abstract class Geometry: IEquatable<object>
{
    /// <summary>
    /// get a Component2D from the geometry object
    /// </summary>
    public abstract Component2D ToComponent2D();
    public abstract override bool Equals(object other);
    public abstract override int GetHashCode();
}