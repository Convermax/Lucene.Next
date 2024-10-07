using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class ListUtils
{
    public static List<T> CopyOf<T>(IEnumerable<T> dwpts)
    {
        throw new NotImplementedException();
    }

    public static List<T> Of<T>(params T[] args)
    {
        return new List<T>(args);
    }

}
