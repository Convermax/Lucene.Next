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
using System.Reflection;

namespace Lucene.Util;
public interface ResourceLoader
{
    /// <summary>
    /// Opens a named resource
    /// </summary>
    System.IO.Stream OpenResource(string resource);
    /// <summary>
    /// Finds class of the name and expected type
    /// </summary>
    Type FindClass<T>(string cname, Type expectedType);
    /// <summary>
    /// Creates an instance of the name and expected type
    /// </summary>
     // TODO: fix exception handling
    T NewInstance<T>(string cname, Type expectedType)
    {
        Type clazz = FindClass<T>(cname, expectedType);
        try
        {
            return clazz.GetConstructor().NewInstance<T>();
        }
        catch (Exception e)
        {
            throw new Exception("Cannot create instance: " + cname, e);
        }
    }
}