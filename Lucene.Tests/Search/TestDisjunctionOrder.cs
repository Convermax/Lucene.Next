using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Our own: a disjunction adds the scores of its clauses in the order in which the heap gives them, and in another order a sum can end in another
/// digit. So our heap, which has numbers where Java's has the clauses, has to keep the order of Java's step by step.
/// </summary>
public class TestDisjunctionOrder : LuceneTestCase
{
    public virtual void TestQueue()
    {
        for (int round = 0; round < 200; round++)
        {
            int maxSize = TestUtil.NextInt(Random(), 1, 20);
            DisiPriorityQueue queue = DisiPriorityQueue.OfMaxSize(maxSize);
            var expected = new JavaHeap(Math.Max(2, maxSize));
            var free = new List<DisiWrapper>(Enumerable.Range(0, maxSize).Select(_ => Clause(DocIdSetIterator.Empty())));
            int docs = TestUtil.NextInt(Random(), 1, 60);
            for (int i = 0; i < 100; i++)
            {
                switch (Random().NextInt(10))
                {
                    case 0 when free.Count > 0:
                        {
                            DisiWrapper[] some = free.GetRange(0, TestUtil.NextInt(Random(), 1, free.Count)).ToArray();
                            free.RemoveRange(0, some.Length);
                            Array.ForEach(some, w => w.Doc = Random().NextInt(docs));
                            queue.AddAll(some, 0, some.Length);
                            if (maxSize > 2)
                            {
                                expected.AddAll(some);
                            }
                            else
                            {
                                Array.ForEach(some, expected.Add);
                            }

                            break;
                        }
                    case 1 or 2 when free.Count > 0:
                        {
                            DisiWrapper w = free[0];
                            free.RemoveAt(0);
                            w.Doc = Random().NextInt(docs);
                            queue.Add(w);
                            expected.Add(w);
                            break;
                        }
                    case 3 when expected.Count > 0:
                        AssertSame(expected.Top, queue.Top);
                        free.Add(queue.Pop());
                        expected.Pop();
                        break;
                    case 4 when expected.Count > 0 && free.Count > 0:
                        {
                            DisiWrapper w = free[0];
                            free[0] = queue.Top;
                            w.Doc = Random().NextInt(docs);
                            queue.UpdateTop(w);
                            expected.UpdateTop(w);
                            break;
                        }
                    case 5 when Random().NextInt(20) == 0:
                        free.AddRange(expected.Entries);
                        queue.Clear();
                        expected.Clear();
                        break;
                    default:
                        if (expected.Count > 0)
                        {
                            queue.Top.Doc += Random().NextInt(4);
                            queue.UpdateTop();
                            expected.UpdateTop();
                        }

                        break;
                }

                AssertEquals(expected.Count, queue.Count);
                AssertSame(expected.Top, queue.Top);
                AssertSame(expected.Top2, queue.Top2);
                AssertEquals(expected.Top2?.Doc ?? DocIdSetIterator.NoMoreDocs, queue.Top2Doc);
                AssertSame(expected.Entries, queue);
                if (expected.Count > 0)
                {
                    AssertSame(expected.TopList(), List(queue.GetTopList()));
                }
            }
        }
    }

    public virtual void TestApproximation()
    {
        for (int round = 0; round < 50; round++)
        {
            int maxDoc = TestUtil.NextInt(Random(), 100, 5000), clauses = TestUtil.NextInt(Random(), 2, 20);
            var sets = new FixedBitSet[clauses];
            for (int i = 0; i < clauses; i++)
            {
                sets[i] = new FixedBitSet(maxDoc);
                int gap = 1 + Random().NextInt(1 << Random().NextInt(9));
                for (int doc = Random().NextInt(gap); doc < maxDoc; doc += 1 + Random().NextInt(gap))
                {
                    sets[i].Set(doc);
                }
            }

            DisiWrapper[] Wrappers() => sets.Select(set => Clause(new BitSetIterator(set, set.Cardinality()))).ToArray();
            DisiWrapper[] ours = Wrappers(), javas = Wrappers();
            var approximation = new DisjunctionDISIApproximation(ours, long.MaxValue);
            Arrays.Sort(javas, Comparator.ComparingLong<DisiWrapper>(w => w.Cost).Reversed());
            var expected = new JavaHeap(clauses);
            if (clauses > 2)
            {
                expected.AddAll(javas);
            }
            else
            {
                Array.ForEach(javas, expected.Add);
            }

            var places = new Dictionary<DocIdSetIterator, int>(ReferenceEqualityComparer.Instance);
            foreach (DisiWrapper[] wrappers in new[] { ours, javas })
            {
                foreach (DisiWrapper w in wrappers)
                {
                    places[w.Iterator] = Array.FindIndex(sets, set => ReferenceEquals(set, ((BitSetIterator)w.Iterator).BitSet));
                }
            }

            int step = 0;
            for (int doc = -1; ;)
            {
                if (Random().NextInt(30) == 0)
                {
                    step = new[] { 0, 0, 5, 100 }[Random().NextInt(4)];
                }

                int target = step == 0 ? doc + 1 : doc + 1 + Random().NextInt(step);
                doc = step == 0 ? approximation.NextDoc() : approximation.Advance(target);
                while (expected.Top.Doc < target)
                {
                    DisiWrapper top = expected.Top;
                    top.Doc = target == top.Doc + 1 ? top.Approximation.NextDoc() : top.Approximation.Advance(target);
                    expected.UpdateTop();
                }

                AssertEquals(expected.Top.Doc, doc);
                AssertEquals(doc, approximation.DocID);
                if (doc == DocIdSetIterator.NoMoreDocs)
                {
                    break;
                }

                if (Random().NextInt(5) != 0)
                {
                    AssertEquals(string.Join(' ', expected.TopList().Select(w => places[w.Iterator])), string.Join(' ', List(approximation.GetTopList()).Select(w => places[w.Iterator])));
                }
            }
        }
    }

    private static DisiWrapper Clause(DocIdSetIterator docs)
    {
        return new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.Complete, docs), false);
    }

    private static List<DisiWrapper> List(DisiWrapper top)
    {
        var list = new List<DisiWrapper>();
        for (; top != null; top = top.Next)
        {
            list.Add(top);
        }

        return list;
    }

    private static void AssertSame(IEnumerable<DisiWrapper> expected, IEnumerable<DisiWrapper> actual)
    {
        AssertTrue(expected.SequenceEqual(actual, ReferenceEqualityComparer.Instance));
    }

    // DisiPriorityQueueN.java, line by line
    private sealed class JavaHeap(int maxSize)
    {
        private readonly DisiWrapper[] heap = new DisiWrapper[maxSize];
        private int size;

        internal int Count => size;

        internal DisiWrapper Top => heap[0];

        internal DisiWrapper Top2 => size < 2 ? null : size == 2 || heap[1].Doc <= heap[2].Doc ? heap[1] : heap[2];

        internal IEnumerable<DisiWrapper> Entries => heap.Take(size).ToArray();

        internal List<DisiWrapper> TopList()
        {
            DisiWrapper list = heap[0];
            list.Next = null;
            if (size >= 3)
            {
                list = TopList(list, 1);
                list = TopList(list, 2);
            }
            else if (size == 2 && heap[1].Doc == list.Doc)
            {
                list = Prepend(heap[1], list);
            }

            return List(list);
        }

        private DisiWrapper TopList(DisiWrapper list, int i)
        {
            DisiWrapper w = heap[i];
            if (w.Doc == list.Doc)
            {
                list = Prepend(w, list);
                int left = 2 * i + 1, right = left + 1;
                if (right < size)
                {
                    list = TopList(list, left);
                    list = TopList(list, right);
                }
                else if (left < size && heap[left].Doc == list.Doc)
                {
                    list = Prepend(heap[left], list);
                }
            }

            return list;
        }

        private static DisiWrapper Prepend(DisiWrapper w1, DisiWrapper w2)
        {
            w1.Next = w2;
            return w1;
        }

        internal void Add(DisiWrapper entry)
        {
            heap[size] = entry;
            int i = size;
            for (int j = (i + 1 >>> 1) - 1; j >= 0 && entry.Doc < heap[j].Doc; j = (j + 1 >>> 1) - 1)
            {
                heap[i] = heap[j];
                i = j;
            }

            heap[i] = entry;
            size++;
        }

        internal void AddAll(DisiWrapper[] entries)
        {
            Array.Copy(entries, 0, heap, size, entries.Length);
            size += entries.Length;
            int firstLeafIndex = size >>> 1;
            for (int rootIndex = firstLeafIndex - 1; rootIndex >= 0; rootIndex--)
            {
                int parentIndex = rootIndex;
                DisiWrapper parent = heap[parentIndex];
                while (parentIndex < firstLeafIndex)
                {
                    int childIndex = 2 * parentIndex + 1, rightChildIndex = childIndex + 1;
                    DisiWrapper child = heap[childIndex];
                    if (rightChildIndex < size && heap[rightChildIndex].Doc < child.Doc)
                    {
                        child = heap[rightChildIndex];
                        childIndex = rightChildIndex;
                    }

                    if (child.Doc >= parent.Doc)
                    {
                        break;
                    }

                    heap[parentIndex] = child;
                    parentIndex = childIndex;
                }

                heap[parentIndex] = parent;
            }
        }

        internal void Pop()
        {
            heap[0] = heap[--size];
            heap[size] = null;
            DownHeap();
        }

        internal void UpdateTop(DisiWrapper replacement)
        {
            heap[0] = replacement;
            DownHeap();
        }

        internal void UpdateTop()
        {
            DownHeap();
        }

        internal void Clear()
        {
            Array.Clear(heap);
            size = 0;
        }

        private void DownHeap()
        {
            int i = 0, j = 1;
            DisiWrapper node = heap[0];
            if (j < size)
            {
                int k = j + 1;
                if (k < size && heap[k].Doc < heap[j].Doc)
                {
                    j = k;
                }

                if (heap[j].Doc < node.Doc)
                {
                    do
                    {
                        heap[i] = heap[j];
                        i = j;
                        j = 2 * i + 1;
                        k = j + 1;
                        if (k < size && heap[k].Doc < heap[j].Doc)
                        {
                            j = k;
                        }
                    }
                    while (j < size && heap[j].Doc < node.Doc);
                    heap[i] = node;
                }
            }
        }
    }
}
