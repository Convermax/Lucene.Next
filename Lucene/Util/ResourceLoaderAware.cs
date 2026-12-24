namespace Lucene.Util;

/// <summary>
/// Interface for a component that needs to be initialized by an implementation of <see cref="ResourceLoader"/>.
/// </summary>
/// <seealso cref="ResourceLoader"/>
public interface ResourceLoaderAware
{
    /// <summary>
    /// Initializes this component with the provided ResourceLoader (used for loading classes, files,
    /// etc).
    /// </summary>
    void Inform(ResourceLoader loader);
}
