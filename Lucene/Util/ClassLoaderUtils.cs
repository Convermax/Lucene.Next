namespace Lucene.Util;

/// <summary>
/// Helper class used by ServiceLoader to investigate parent/child relationships of <see cref="ClassLoader"/>s.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IClassLoaderUtils
{
    /// <summary>
    /// <para>
    /// Utility method to check if some class loader is a (grand-)parent of or the same as another one.
    /// This means the child will be able to load all classes from the parent, too.
    /// </para>
    /// <para>
    /// If caller's codesource doesn't have enough permissions to do the check, <c>false</c> is
    /// returned (this is fine, because if we get a <c>SecurityException</c> it is for sure no
    /// parent).
    /// </para>
    /// </summary>
    static bool IsParentClassLoader(ClassLoader parent, ClassLoader child)
    {
        try
        {
            ClassLoader cl = child;
            while (cl != null)
            {
                if (cl == parent)
                {
                    return true;
                }

                cl = cl.GetParent();
            }

            return false;
        }
        catch (SecurityException)
        {
            return false;
        }
    }
}
