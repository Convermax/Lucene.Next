namespace J2N;

public class AccessController
{
    public static void CheckPermission(SecurityPermission securityPermission)
    {
        throw new NotImplementedException();
    }

    public static T DoPrivileged<T>(PrivilegedAction<T> action)
    {
        return action();
    }

    public static T DoPrivileged<T>(PrivilegedExceptionAction<T> action, AccessControlContext ctx)
    {
        throw new NotImplementedException();
    }
}
