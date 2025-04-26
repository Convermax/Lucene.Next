using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class RandomPicks
{
    public static T RandomFrom<T>(Random random, IList<T> values)
    {
        return values[random.Next(0, values.Count)];
    }
    public static T RandomFrom<T>(Random random, ISet<T> values)
    {
        return values.ElementAt(random.Next(0, values.Count));
    }
}
