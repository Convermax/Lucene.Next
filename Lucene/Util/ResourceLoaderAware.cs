namespace Lucene.Util;

public interface ResourceLoaderAware
{
    /// <summary>
    /// Initializes this component with the provided ResourceLoader (used for loading classes, files,
    /// etc).
    /// </summary>
    void Inform(ResourceLoader loader);
}
