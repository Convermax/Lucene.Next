namespace Lucene.Util;

/// <summary>
/// Interface for a component that needs to be initialized by an implementation of <see cref="IResourceLoader"/>.
/// </summary>
/// <seealso cref="IResourceLoader"/>
public interface IResourceLoaderAware
{
    /// <summary>
    /// Initializes this component with the provided ResourceLoader (used for loading classes, files,
    /// etc).
    /// </summary>
    void Inform(IResourceLoader loader);
}
