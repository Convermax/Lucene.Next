using Lucene.Util;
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

namespace Lucene.Analysis.Util;
public sealed class FilesystemResourceLoader : ResourceLoader
{
    private readonly System.IO.FileSystemInfo baseDirectory;
    private readonly ResourceLoader @delegate;
    /// <summary>
    /// Creates a resource loader that resolves resources against the given base directory. Files not
    /// found in file system and class lookups are delegated to {@link ClassLoader}.
    /// 
    /// <p>To use this constructor with the Java Module System, you must open all modules that contain
    /// resources to the {@code org.apache.lucene.core} module, otherwise resources can't be looked up.
    /// It is recommended to use {@link #FilesystemResourceLoader(Path, Module)} for such use cases as
    /// this would limit to certain modules.
    /// </summary>
    public FilesystemResourceLoader(System.IO.FileSystemInfo baseDirectory, ClassLoader @delegate) : this(baseDirectory, new ClasspathResourceLoader(@delegate))
    {
    }

    /// <summary>
    /// Creates a resource loader that resolves resources against the given base directory. Files not
    /// found in file system and class lookups are delegated to {@link ModuleResourceLoader}.
    /// 
    /// <p>To use this constructor, you must open the module to the {@code org.apache.lucene.core}
    /// module, otherwise resources can't be looked up.
    /// </summary>
    public FilesystemResourceLoader(System.IO.FileSystemInfo baseDirectory, Module @delegate) : this(baseDirectory, new ModuleResourceLoader(@delegate))
    {
    }

    /// <summary>
    /// Creates a resource loader that resolves resources against the given base directory. Files not
    /// found in file system and class lookups are delegated to the given delegate {@link
    /// ResourceLoader}.
    /// </summary>
    public FilesystemResourceLoader(System.IO.FileSystemInfo baseDirectory, ResourceLoader @delegate)
    {
        if (!Files.IsDirectory(Objects.RequireNonNull(baseDirectory)))
            throw new ArgumentException(baseDirectory + " is not a directory");
        if (@delegate == null)
            throw new ArgumentException("delegate ResourceLoader may not be null");
        this.baseDirectory = baseDirectory;
        this.@delegate = @delegate;
    }

    public System.IO.Stream OpenResource(string resource)
    {
        try
        {
            return Files.NewInputStream(baseDirectory.Resolve(resource));
        }
        catch (FileNotFoundException _)
        {
            return @delegate.OpenResource(resource);
        }
        catch (System.IO.FileNotFoundException _)
        {
            return @delegate.OpenResource(resource);
        }
    }

    public T NewInstance<T>(string cname, Type expectedType)
    {
        return @delegate.NewInstance<T>(cname, expectedType);
    }

    public Type FindClass<T>(string cname, Type expectedType)
    {
        return @delegate.FindClass<T>(cname, expectedType);
    }
}