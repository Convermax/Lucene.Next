using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class AccessController
{
    public static void CheckPermission(SecurityPermission securityPermission)
    {
        throw new NotImplementedException();
    }

    public static T DoPrivileged<T>(PrivilegedAction<T> action)
    {
        throw new NotImplementedException();
    }

    public static T DoPrivileged<T>(PrivilegedExceptionAction<T> action, AccessControlContext ctx)
    {
        throw new NotImplementedException();
    }
}
