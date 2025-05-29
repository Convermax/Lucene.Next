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

namespace Org.Apache.Lucene.Search;
public interface BoostAttribute : Org.Apache.Lucene.Util.Attribute
{
    internal float DEFAULT_BOOST = 1.0F;
    /// <summary>
    /// Sets the boost in this attribute
    /// </summary>
    void SetBoost(float boost);
    /// <summary>
    /// Retrieves the boost, default is {@code 1.0f}.
    /// </summary>
    float GetBoost();
}