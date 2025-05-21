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

namespace Org.Apache.Lucene.Util;
public interface AttributeReflector
{
    /// <summary>
    /// This method gets called for every property in an {@link AttributeImpl}/{@link AttributeSource}
    /// passing the class name of the {@link Attribute}, a key and the actual value. E.g., an
    /// invocation of {@link
    /// org.apache.lucene.analysis.tokenattributes.CharTermAttributeImpl#reflectWith} would call this
    /// method once using {@code org.apache.lucene.analysis.tokenattributes.CharTermAttribute.class} as
    /// attribute class, {@code "term"} as key and the actual value as a String.
    /// </summary>
    void Reflect(Type attClass, string key, object value);
}