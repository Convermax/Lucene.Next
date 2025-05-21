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

namespace Org.Apache.Lucene.Tests.Util;
public class StringMockResourceLoader : ResourceLoader
{
    internal string text;
    public StringMockResourceLoader(string text)
    {
        this.text = text;
    }

    public virtual Type FindClass<T>(string cname, Type expectedType)
    {
        try
        {
            return Class.ForName(cname).AsSubclass(expectedType);
        }
        catch (Exception e)
        {
            throw new Exception("Cannot load class: " + cname, e);
        }
    }

    public virtual System.IO.Stream OpenResource(string resource)
    {
        return new System.IO.MemoryStream(text.GetBytes(StandardCharsets.UTF_8));
    }
}