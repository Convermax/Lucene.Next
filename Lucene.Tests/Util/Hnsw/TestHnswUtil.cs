using static Lucene.Search.DocIdSetIterator;
using Lucene.Tests.Util;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using Nito.Collections;

namespace Lucene.Util.Hnsw;
public class TestHnswUtil : LuceneTestCase
{
    public virtual void TestTreeWithCycle()
    {
        // test a graph that is a tree - this is rooted from its root node, not rooted
        // from any other node, and not strongly connected
        int[][][] nodes = new[]
        {
            new[]
            {
                new[]
                {
                    1,
                    2
                },
                new[]
                {
                    3,
                    4
                },
                new[]
                {
                    5,
                    6
                },
                new int[]
                {
                },
                new int[]
                {
                },
                new int[]
                {
                },
                new[]
                {
                    0
                }
            }
        };
        HnswGraph graph = new MockGraph(nodes);
        AssertTrue(HnswUtil.IsRooted(graph));
        AssertEquals(ListUtils.Of(7), HnswUtil.ComponentSizes(graph));
    }

    public virtual void TestBackLinking()
    {
        // test a graph that is a tree - this is rooted from its root node, not rooted
        // from any other node, and not strongly connected
        int[][][] nodes = new[]
        {
            new[]
            {
                new[]
                {
                    1,
                    2
                },
                new[]
                {
                    3,
                    4
                },
                new[]
                {
                    0
                },
                new[]
                {
                    1
                },
                new[]
                {
                    1
                },
                new[]
                {
                    1
                },
                new[]
                {
                    1
                }
            }
        };
        HnswGraph graph = new MockGraph(nodes);
        AssertFalse(HnswUtil.IsRooted(graph));
        // [ {0, 1, 2, 3, 4}, {5}, {6}
        AssertEquals(ListUtils.Of(5, 1, 1), HnswUtil.ComponentSizes(graph));
    }

    public virtual void TestChain()
    {
        // test a graph that is a chain - this is rooted from every node, thus strongly connected
        int[][][] nodes = new[]
        {
            new[]
            {
                new[]
                {
                    1
                },
                new[]
                {
                    2
                },
                new[]
                {
                    3
                },
                new[]
                {
                    0
                }
            }
        };
        HnswGraph graph = new MockGraph(nodes);
        AssertTrue(HnswUtil.IsRooted(graph));
        AssertEquals(ListUtils.Of(4), HnswUtil.ComponentSizes(graph));
    }

    public virtual void TestTwoChains()
    {
        // test a graph that is two chains
        int[][][] nodes = new[]
        {
            new[]
            {
                new[]
                {
                    2
                },
                new[]
                {
                    3
                },
                new[]
                {
                    0
                },
                new[]
                {
                    1
                }
            }
        };
        HnswGraph graph = new MockGraph(nodes);
        AssertFalse(HnswUtil.IsRooted(graph));
        AssertEquals(ListUtils.Of(2, 2), HnswUtil.ComponentSizes(graph));
    }

    public virtual void TestLevels()
    {
        // test a graph that has three levels
        int[][][] nodes = new[]
        {
            new[]
            {
                new[]
                {
                    1,
                    2
                },
                new[]
                {
                    3
                },
                new[]
                {
                    0
                },
                new[]
                {
                    0
                }
            },
            new[]
            {
                new[]
                {
                    2
                },
                null,
                new[]
                {
                    0
                },
                null
            },
            new[]
            {
                new int[]
                {
                },
                null,
                null,
                null
            }
        };
        HnswGraph graph = new MockGraph(nodes);
        // System.out.println(graph.toString());
        AssertTrue(HnswUtil.IsRooted(graph));
        AssertEquals(ListUtils.Of(4), HnswUtil.ComponentSizes(graph));
    }

    public virtual void TestLevelsNotRooted()
    {
        // test a graph that has two levels with an orphaned node
        int[][][] nodes = new[]
        {
            new[]
            {
                new[]
                {
                    1
                },
                new[]
                {
                    0
                },
                new[]
                {
                    0
                }
            },
            new[]
            {
                new int[]
                {
                },
                null,
                null
            }
        };
        HnswGraph graph = new MockGraph(nodes);
        AssertFalse(HnswUtil.IsRooted(graph));
        AssertEquals(ListUtils.Of(2, 1), HnswUtil.ComponentSizes(graph));
    }

    public virtual void TestRandom()
    {
        for (int i = 0; i < AtLeast(10); i++)
        {
            // test on a random directed graph comparing against a brute force algorithm
            int numNodes = Random().NextInt(1, 100);
            int numLevels = (int)(Math.Ceiling(Math.Log(numNodes)));
            int[][][] nodes = new int[numLevels][][];
            for (int level = numLevels - 1; level >= 0; level--)
            {
                nodes[level] = new int[numNodes][];
                for (int node = 0; node < numNodes; node++)
                {
                    if (level > 0)
                    {
                        if ((level == numLevels - 1 && node > 0) || (level < numLevels - 1 && nodes[level + 1][node] == null))
                        {
                            if (Random().NextFloat() > Math.Pow(Math.E, -level))
                            {
                                // skip some nodes, more on higher levels while ensuring every node present on a
                                // given level is present on all lower levels. Also ensure node 0 is always present.
                                continue;
                            }
                        }
                    }

                    int numNbrs = Random().NextInt((numNodes + 7) / 8);
                    if (level == 0)
                    {
                        numNbrs *= 2;
                    }

                    nodes[level][node] = new int[numNbrs];
                    for (int nbr = 0; nbr < numNbrs; nbr++)
                    {
                        while (true)
                        {
                            int randomNbr = Random().NextInt(numNodes);
                            if (nodes[level][randomNbr] != null)
                            {
                                // allow self-linking; this doesn't arise in HNSW but it's valid more generally
                                nodes[level][node][nbr] = randomNbr;
                                break;
                            } // nbr not on this level, try again
                        }
                    }
                }
            }

            MockGraph graph = new MockGraph(nodes);
            AssertEquals(IsRooted(nodes), HnswUtil.IsRooted(graph));
        }
    }

    private bool IsRooted(int[][][] nodes)
    {
        for (int level = nodes.Length - 1; level >= 0; level--)
        {
            if (IsRooted(nodes, level) == false)
            {
                return false;
            }
        }

        return true;
    }

    private bool IsRooted(int[][][] nodes, int level)
    {
        // check that the graph is rooted in the union of the entry nodes' trees
        // System.out.println("isRooted level=" + level);
        int[][] entryPoints;
        if (level == nodes.Length - 1)
        {
            // entry into the top level is from a single entry point, fixed at 0
            entryPoints = new int[][]
            {
                nodes[level][0]
            };
        }
        else
        {
            entryPoints = nodes[level + 1];
        }

        FixedBitSet connected = new FixedBitSet(nodes[level].Length);
        int count = 0;
        for (int entryPoint = 0; entryPoint < entryPoints.Length; entryPoint++)
        {
            if (entryPoints[entryPoint] == null)
            {
                // use nodes present on next higher level (or this level if top level) as entry points
                continue;
            }

            // System.out.println("  isRooted level=" + level + " entryPoint=" + entryPoint);
            Deque<int> stack = new Deque<int>();
            stack.Push(entryPoint);
            while (!stack.IsEmpty())
            {
                int node = stack.Pop();
                if (connected[node])
                {
                    continue;
                }

                // System.out.println("    connected node=" + node);
                connected.Set(node);
                count++;
                foreach (int nbr in nodes[level][node])
                {
                    stack.Push(nbr);
                }
            }
        }

        return count == LevelSize(nodes[level]);
    }

    internal static int LevelSize(int[][] nodes)
    {
        int count = 0;
        foreach (int[] node in nodes)
        {
            if (node != null)
            {
                ++count;
            }
        }

        return count;
    }

    /// <summary>
    /// Empty graph value
    /// </summary>
    internal class MockGraph : HnswGraph
    {
        private readonly int[][][] nodes;
        private int currentLevel;
        private int currentNode;
        private int currentNeighbor;
        internal MockGraph(int[][][] nodes)
        {
            this.nodes = nodes;
        }

        public override int NextNeighbor()
        {
            if (currentNeighbor >= nodes[currentLevel][currentNode].Length)
            {
                return NO_MORE_DOCS;
            }
            else
            {
                return nodes[currentLevel][currentNode][currentNeighbor++];
            }
        }

        public override void Seek(int level, int target)
        {
            if (Asserts.Enabled && !(level >= 0 && level < nodes.Length))
                throw new InvalidOperationException("level>=0&&level<nodes.length");
            if (Asserts.Enabled && !(target >= 0 && target < nodes[level].Length))
                throw new InvalidOperationException("target out of range: " + target + " for level " + level + "; should be less than " + nodes[level].Length);
            if (Asserts.Enabled && !(nodes[level][target] != null))
                throw new InvalidOperationException("target " + target + " not on level " + level);
            currentLevel = level;
            currentNode = target;
            currentNeighbor = 0;
        }

        public override int Size()
        {
            return nodes[0].Length;
        }

        public override int NumLevels()
        {
            return nodes.Length;
        }

        public override int EntryNode()
        {
            return 0;
        }

        public override string ToString()
        {
            StringBuilder buf = new StringBuilder();
            for (int level = nodes.Length - 1; level >= 0; level--)
            {
                buf.Append("\nLEVEL ").Append(level).Append("\n");
                for (int node = 0; node < nodes[level].Length; node++)
                {
                    if (nodes[level][node] != null)
                    {
                        buf.Append("  ").Append(node).Append(':').Append(DummyArrays.ToString(nodes[level][node])).Append("\n");
                    }
                }
            }

            return buf.ToString();
        }

        public override int NeighborCount()
        {
            return nodes[currentLevel][currentNode].Length;
        }

        public override int MaxConn()
        {
            return UNKNOWN_MAX_CONN;
        }

        public override Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            int count = 0;
            for (int i = 0; i < nodes[level].Length; i++)
            {
                if (nodes[level][i] != null)
                {
                    count++;
                }
            }

            int finalCount = count;
            return new AnonymousLuceneUtilHnswHnswGraphNodesIterator(finalCount, this, level);
        }

        private sealed class AnonymousLuceneUtilHnswHnswGraphNodesIterator : Lucene.Util.Hnsw.HnswGraph.NodesIterator
        {
            internal int cur = -1;
            internal int curCount = 0;
            public override bool HasNext()
            {
                return curCount < finalCount;
            }

            public override int NextInt()
            {
                while (curCount < finalCount)
                {
                    if (this.pclass.nodes[level][++cur] != null)
                    {
                        curCount++;
                        return cur;
                    }
                }

                throw new InvalidOperationException("exhausted");
            }

            public override int Consume(int[] dest)
            {
                throw new NotSupportedException();
            }

            private readonly int finalCount;
            private readonly MockGraph pclass;
            private readonly int level;
            public AnonymousLuceneUtilHnswHnswGraphNodesIterator(int finalCount, MockGraph pclass, int level) : base(finalCount)
            {
                this.finalCount = finalCount;
                this.pclass = pclass;
                this.level = level;
            }
        }
    }
}