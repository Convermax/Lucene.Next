using J2N;

namespace Lucene.Util;

public interface ClassLoaderUtils
{
    /// <summary>
    /// Utility method to check if some class loader is a (grand-)parent of or the same as another one.
    /// This means the child will be able to load all classes from the parent, too.
    ///
    /// <p>If caller's codesource doesn't have enough permissions to do the check, {@code false} is
    /// returned (this is fine, because if we get a {@code SecurityException} it is for sure no
    /// parent).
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
        catch (SecurityException _)
        {
            return false;
        }
    }
}
