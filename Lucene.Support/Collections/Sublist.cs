namespace System.Collections.Generic
{
    internal class Sublist<TK> : IList<TK>
    {
        private IList<TK> list;
        private int start;
        private int last;

        public Sublist(IList<TK> list, int start, int last)
        {
            if (start < 0)
                throw new IndexOutOfRangeException("fromIndex = " + start);
            if (last > list.Count)
                throw new IndexOutOfRangeException("toIndex = " + last);
            if (start > last)
                throw new ArgumentException($"fromIndex({start}) > toIndex({last})");
            this.list = list;
            this.start = start;
            this.last = last;
        }

        public TK this[int index] { get => list[start + Check(index)]; set => list[start + Check(index)] = value; }

        public int Count => last - start;

        public bool IsReadOnly => list.IsReadOnly;

        public void Add(TK item)
        {
            list.Insert(last, item);
            last++;
        }

        public void Clear()
        {
            for (; last > start; last--)
            {
                list.RemoveAt(last - 1);
            }
        }

        public bool Contains(TK item)
        {
            return IndexOf(item) >= 0;
        }

        public void CopyTo(TK[] array, int arrayIndex)
        {
            if (array.Length - arrayIndex < last - start)
                throw new ArgumentException("destination array is too small");
            var len = last - start;
            for (var i = 0; i < len; i++)
            {
                array[arrayIndex + i] = list[i + start];
            }
        }

        public IEnumerator<TK> GetEnumerator()
        {
            return list.Skip(start).Take(last - start).GetEnumerator();
        }

        public int IndexOf(TK item)
        {
            var comparer = EqualityComparer<TK>.Default;
            for (var i = start; i < last; i++)
            {
                if (comparer.Equals(list[i], item))
                    return i - start;
            }
            return -1;
        }

        public void Insert(int index, TK item)
        {
            if (index < 0 || index > Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            list.Insert(start + index, item);
            last++;
        }

        public bool Remove(TK item)
        {
            var index = IndexOf(item);
            if (index < 0)
                return false;
            RemoveAt(index);
            return true;
        }

        public void RemoveAt(int index)
        {
            list.RemoveAt(start + Check(index));
            last--;
        }

        private int Check(int index)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return index;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public override bool Equals(object? obj) => obj is not null && Lucene.Support.Objects.ListEquals(this, obj);

        public override int GetHashCode() => Lucene.Support.Objects.ListHashCode(this);
    }
}
