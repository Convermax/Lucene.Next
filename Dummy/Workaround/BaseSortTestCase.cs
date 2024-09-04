using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Org.Apache.Lucene.Util;

public class BaseSortTestCase
{
    public class Entry : IComparable<Org.Apache.Lucene.Util.BaseSortTestCase.Entry>
    {
        public readonly int value;
        public readonly int ord;
        public Entry(int value, int ord)
        {
            this.value = value;
            this.ord = ord;
        }

        public virtual int CompareTo(Org.Apache.Lucene.Util.BaseSortTestCase.Entry other)
        {
            return value.CompareTo(other.value);
        }
    }
}
