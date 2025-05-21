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
public sealed class ClasspathResourceLoader : ResourceLoader
{
    private readonly Type clazz;
    private readonly ClassLoader loader;
    /// <summary>
    /// Creates an instance using the given classloader to load Resources and classes. Resource paths
    /// must be absolute.
    /// </summary>
    public ClasspathResourceLoader(ClassLoader loader) : this(null, loader)
    {
    }

    /// <summary>
    /// Creates an instance using the context classloader to load Resources and classes Resources are
    /// resolved relative to the given class, if path is not absolute.
    /// </summary>
    public ClasspathResourceLoader(Type clazz) : this(clazz, clazz.GetClassLoader())
    {
    }

    private ClasspathResourceLoader(Type clazz, ClassLoader loader)
    {
        this.clazz = clazz;
        this.loader = loader;
    }

    public System.IO.Stream OpenResource(string resource)
    {
        System.IO.Stream stream = (clazz != null) ? clazz.GetResourceAsStream(resource) : loader.GetResourceAsStream(resource);
        if (stream == null)
        {
            throw new System.IO.IOException("Resource not found (if you use Java Module System, make sure to open " + "module and package containing resources to 'org.apache.lucene.core' module): " + resource);
        }

        return stream;
    }

    public Type FindClass<T>(string cname, Type expectedType)
    {
        try
        {
            return Class.ForName(cname, true, loader).AsSubclass(expectedType);
        }
        catch (Exception e)
        {
            throw new Exception("Cannot load class: " + cname, e);
        }
    }
}