

namespace System.Collections.Generic
{
    internal class Sublist<TK> : IList<TK>
    {
        private IList<TK> list;
        private int start;
        private int last;

        public Sublist(IList<TK> list, int start, int last)
        {
            this.list = list;
            this.start = start;
            this.last = last;
        }

        public TK this[int index] { get => list[start + index]; set => throw new NotImplementedException(); }

        public int Count => last - start;

        public bool IsReadOnly => throw new NotImplementedException();

        public void Add(TK item)
        {
            throw new NotImplementedException();
        }

        public void Clear()
        {
            for (var i = start;i < last; i++)
            {
                list.RemoveAt(start);
            }
        }

        public bool Contains(TK item)
        {
            throw new NotImplementedException();
        }

        public void CopyTo(TK[] array, int arrayIndex)
        {
            var len = Math.Min(array.Length - arrayIndex,last - start);
            for (var i = 0; i < len; i++)
            {
                array[arrayIndex+i] = list[i+start];
            }
        }

        public IEnumerator<TK> GetEnumerator()
        {
            return list.Skip(start).Take(last - start).GetEnumerator();
        }

        public int IndexOf(TK item)
        {
            throw new NotImplementedException();
        }

        public void Insert(int index, TK item)
        {
            throw new NotImplementedException();
        }

        public bool Remove(TK item)
        {
            throw new NotImplementedException();
        }

        public void RemoveAt(int index)
        {
            throw new NotImplementedException();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            throw new NotImplementedException();
        }
    }
}