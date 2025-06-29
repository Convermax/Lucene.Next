using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class StandardCharsets
{
    public static Charset UTF_8 { get; set; } = new Charset(Encoding.UTF8);
    public static Encoding ISO_8859_1 { get; set; } = Encoding.GetEncoding("iso-8859-1");
}
