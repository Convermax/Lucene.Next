using Org.Apache.Lucene.Store;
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
public sealed class CommandLineUtil
{
    private CommandLineUtil()
    {
    }

    /// <summary>
    /// Creates a specific FSDirectory instance starting from its class name, using the default lock
    /// factory
    /// </summary>
    /// <param name = "clazzName">The name of the FSDirectory class to load</param>
    /// <param name = "path">The path to be used as parameter constructor</param>
    /// <returns>the new FSDirectory instance</returns>
    public static FSDirectory NewFSDirectory(string clazzName, System.IO.DirectoryInfo path)
    {
        return NewFSDirectory(clazzName, path, FSLockFactory.GetDefault());
    }

    /// <summary>
    /// Creates a specific FSDirectory instance starting from its class name
    /// </summary>
    /// <param name = "clazzName">The name of the FSDirectory class to load</param>
    /// <param name = "path">The path to be used as parameter constructor</param>
    /// <param name = "lf">The lock factory to be used</param>
    /// <returns>the new FSDirectory instance</returns>
    public static FSDirectory NewFSDirectory(string clazzName, System.IO.DirectoryInfo path, LockFactory lf)
    {
        try
        {
            Type clazz = LoadFSDirectoryClass(clazzName);
            return NewFSDirectory(clazz, path, lf);
        }
        catch (ClassNotFoundException e)
        {
            throw new ArgumentException(typeof(FSDirectory).GetSimpleName() + " implementation not found: " + clazzName, e);
        }
        catch (InvalidCastException e)
        {
            throw new ArgumentException(clazzName + " is not a " + typeof(FSDirectory).GetSimpleName() + " implementation", e);
        }
        catch (NoSuchMethodException e)
        {
            throw new ArgumentException(clazzName + " constructor with " + typeof(System.IO.DirectoryInfo).GetSimpleName() + " as parameter not found", e);
        }
        catch (Exception e)
        {
            throw new ArgumentException("Error creating " + clazzName + " instance", e);
        }
    }

    /// <summary>
    /// Loads a specific Directory implementation
    /// </summary>
    /// <param name = "clazzName">The name of the Directory class to load</param>
    /// <returns>The Directory class loaded</returns>
    /// <exception cref = "ClassNotFoundException">If the specified class cannot be found.</exception>
    public static Type LoadDirectoryClass(string clazzName)
    {
        return Class.ForName(AdjustDirectoryClassName(clazzName)).AsSubclass(typeof(Org.Apache.Lucene.Store.Directory));
    }

    /// <summary>
    /// Loads a specific FSDirectory implementation
    /// </summary>
    /// <param name = "clazzName">The name of the FSDirectory class to load</param>
    /// <returns>The FSDirectory class loaded</returns>
    /// <exception cref = "ClassNotFoundException">If the specified class cannot be found.</exception>
    public static Type LoadFSDirectoryClass(string clazzName)
    {
        return Class.ForName(AdjustDirectoryClassName(clazzName)).AsSubclass(typeof(FSDirectory));
    }

    private static string AdjustDirectoryClassName(string clazzName)
    {
        if (clazzName == null || clazzName.Trim().Length() == 0)
        {
            throw new ArgumentException("The " + typeof(FSDirectory).GetSimpleName() + " implementation must not be null or empty");
        }

        if (clazzName.IndexOf('.') == -1)
        {
            // if not fully qualified, assume .store
            clazzName = typeof(Org.Apache.Lucene.Store.Directory).GetPackage().GetName() + "." + clazzName;
        }

        return clazzName;
    }

    /// <summary>
    /// Creates a new specific FSDirectory instance
    /// </summary>
    /// <param name = "clazz">The class of the object to be created</param>
    /// <param name = "path">The file to be used as parameter constructor</param>
    /// <returns>The new FSDirectory instance</returns>
    /// <exception cref = "NoSuchMethodException">If the Directory does not have a constructor that takes <code>
    ///     Path</code>.</exception>
    /// <exception cref = "InstantiationException">If the class is abstract or an interface.</exception>
    /// <exception cref = "IllegalAccessException">If the constructor does not have public visibility.</exception>
    /// <exception cref = "InvocationTargetException">If the constructor throws an exception</exception>
    public static FSDirectory NewFSDirectory(Type clazz, System.IO.DirectoryInfo path)
    {
        return NewFSDirectory(clazz, path, FSLockFactory.GetDefault());
    }

    /// <summary>
    /// Creates a new specific FSDirectory instance
    /// </summary>
    /// <param name = "clazz">The class of the object to be created</param>
    /// <param name = "path">The file to be used as parameter constructor</param>
    /// <param name = "lf">The lock factory to be used</param>
    /// <returns>The new FSDirectory instance</returns>
    /// <exception cref = "NoSuchMethodException">If the Directory does not have a constructor that takes <code>
    ///     Path</code>.</exception>
    /// <exception cref = "InstantiationException">If the class is abstract or an interface.</exception>
    /// <exception cref = "IllegalAccessException">If the constructor does not have public visibility.</exception>
    /// <exception cref = "InvocationTargetException">If the constructor throws an exception</exception>
    public static FSDirectory NewFSDirectory(Type clazz, System.IO.DirectoryInfo path, LockFactory lf)
    {
        // Assuming every FSDirectory has a ctor(Path):
        Constructor<FSDirectory> ctor = clazz.GetConstructor(typeof(System.IO.DirectoryInfo), typeof(LockFactory));
        return ctor.NewInstance(path, lf);
    }
}