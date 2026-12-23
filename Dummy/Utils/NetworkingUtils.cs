using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class NetworkingUtils
{
    public static byte[] GetAddress(this IPAddress addr)
    {
        return addr.GetAddressBytes();
    }
    public static string GetHostAddress(this IPAddress addr)
    {
        if (addr.AddressFamily == AddressFamily.InterNetworkV6)
        {
            byte[] bytes = addr.GetAddressBytes();
            var sb = new StringBuilder(39);
            for (int i = 0; i < 8; i++)
            {
                if (i > 0)
                    sb.Append(':');
                int group = (bytes[i * 2] << 8) | bytes[i * 2 + 1];
                sb.Append(group.ToString("x", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
        return addr.ToString();
    }
    public static IPAddress GetByAddress(byte[]? addr)
    {
        if (addr is null || (addr.Length != 4 && addr.Length != 16))
            throw new UnknownHostException("addr is of illegal length");
        var ip = new IPAddress(addr);
        return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
    }
    public static string ToExternalForm(this Uri uri)
    {
        return uri.AbsoluteUri;
    }
}
