using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class CRC32: Checksum
{
    private static readonly uint[] crcTable = InitializeCRCTable();

    private static uint[] InitializeCRCTable()
    {
        uint[] crcTable = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 8; --k >= 0;)
            {
                if ((c & 1) != 0)
                    c = 0xedb88320 ^ (c >> 1);
                else
                    c = c >> 1;
            }
            crcTable[n] = c;
        }
        return crcTable;
    }

    private uint crc = 0;

    public override long GetValue() => crc & 0xffffffffL;

    public override void Reset()
    {
        crc = 0;
    }

    public override void Update(int bval)
    {
        uint c = ~crc;
        c = crcTable[(c ^ bval) & 0xff] ^ (c >> 8);
        crc = ~c;
    }

    public override void Update(byte[] buf, int off, int len)
    {
        uint c = ~crc;
        while (--len >= 0)
            c = crcTable[(c ^ buf[off++]) & 0xff] ^ (c >> 8);
        crc = ~c;
    }

    public override void Update(byte[] buf)
    {
        Update(buf, 0, buf.Length);
    }
}
