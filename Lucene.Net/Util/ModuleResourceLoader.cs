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
public sealed class ModuleResourceLoader : ResourceLoader
{
    private readonly Module module;
    /// <summary>
    /// Creates an instance using the given Java Module to load resources and classes.
    /// </summary>
    public ModuleResourceLoader(Module module)
    {
        this.module = module;
    }

    public System.IO.Stream OpenResource(string resource)
    {
        var stream = module.GetResourceAsStream(resource);
        if (stream == null)
            throw new System.IO.IOException("Resource not found: " + resource);
        return stream;
    }

    public Type FindClass<T>(string cname, Type expectedType)
    {
        try
        {
            var clazz = Class.ForName(module, cname);
            if (clazz == null)
                throw new ClassNotFoundException(cname);
            return clazz.AsSubclass(expectedType);
        }
        catch (Exception e)
        {
            throw new Exception("Cannot load class: " + cname, e);
        }
    }
}