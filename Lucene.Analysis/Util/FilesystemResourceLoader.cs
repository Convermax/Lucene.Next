using Lucene.Util;

namespace Lucene.Analysis.Util;

/// <summary>
/// <para>
/// Simple <see cref="IResourceLoader"/> that opens resource files from the local file system, optionally
/// resolving against a base directory.
/// </para>
/// <para>
/// This loader wraps a delegate <see cref="IResourceLoader"/> that is used to resolve all files, the
/// current base directory does not contain. <c>NewInstance</c> is always resolved against the
/// delegate, as a <see cref="ClassLoader"/> is needed.
/// </para>
/// <para>
/// You can chain several <c>FilesystemResourceLoader</c>s to allow lookup of files in more than
/// one base directory.
/// </para>
/// </summary>
public sealed class FilesystemResourceLoader : IResourceLoader
{
    private readonly FileSystemInfo baseDirectory;
    private readonly IResourceLoader @delegate;
    /// <summary>
    /// <para>
    /// Creates a resource loader that resolves resources against the given base directory. Files not
    /// found in file system and class lookups are delegated to <see cref="ClassLoader"/>.
    /// </para>
    /// <para>
    /// To use this constructor with the Java Module System, you must open all modules that contain
    /// resources to the <c>org.apache.lucene.core</c> module, otherwise resources can't be looked up.
    /// It is recommended to use <see cref="FilesystemResourceLoader(FileSystemInfo, Module)"/> for such use cases as
    /// this would limit to certain modules.
    /// </para>
    /// </summary>
    public FilesystemResourceLoader(FileSystemInfo baseDirectory, ClassLoader @delegate) : this(baseDirectory, new ClasspathResourceLoader(@delegate))
    {
    }

    /// <summary>
    /// <para>
    /// Creates a resource loader that resolves resources against the given base directory. Files not
    /// found in file system and class lookups are delegated to <see cref="ModuleResourceLoader"/>.
    /// </para>
    /// <para>
    /// To use this constructor, you must open the module to the <c>org.apache.lucene.core</c>
    /// module, otherwise resources can't be looked up.
    /// </para>
    /// </summary>
    public FilesystemResourceLoader(FileSystemInfo baseDirectory, Module @delegate) : this(baseDirectory, new ModuleResourceLoader(@delegate))
    {
    }

    /// <summary>
    /// Creates a resource loader that resolves resources against the given base directory. Files not
    /// found in file system and class lookups are delegated to the given delegate <see cref="IResourceLoader"/>.
    /// </summary>
    public FilesystemResourceLoader(FileSystemInfo baseDirectory, IResourceLoader @delegate)
    {
        if (!Files.IsDirectory(Objects.RequireNonNull(baseDirectory)))
            throw new ArgumentException(baseDirectory + " is not a directory");
        if (@delegate == null)
            throw new ArgumentException("delegate ResourceLoader may not be null");
        this.baseDirectory = baseDirectory;
        this.@delegate = @delegate;
    }

    public Stream OpenResource(string resource)
    {
        try
        {
            return Files.NewInputStream(baseDirectory.Resolve(resource));
        }
        catch (FileNotFoundException)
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
