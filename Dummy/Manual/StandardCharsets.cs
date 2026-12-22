using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class StandardCharsets
{
    public static Charset UTF_8 { get; set; } = new Charset(Encoding.UTF8);
    public static Charset US_ASCII { get; set; } = new Charset(Encoding.ASCII);
    public static Encoding ISO_8859_1 { get; set; } = Encoding.GetEncoding("iso-8859-1");
    public static Encoding UTF_16LE { get; set; } = Encoding.Unicode;
}
