using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class NetworkingUtils
{
    public static byte[] GetAddress(this IPAddress addr)
    {
        throw new NotImplementedException();
    }
    public static string GetHostAddress(this IPAddress addr)
    {
        return addr.ToString();
    }
}
