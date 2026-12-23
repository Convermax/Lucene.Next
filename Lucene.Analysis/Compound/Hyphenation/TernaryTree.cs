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
using System.Globalization;

namespace Lucene.Analysis.Compound.Hyphenation;
public class TernaryTree : ICloneable
{
    /*
     * We use 4 arrays to represent a node. I guess I should have created a proper node class, but
     * somehow Knuth's pascal code made me forget we now have a portable language with virtual memory
     * management and automatic garbage collection! And now is kind of late, furthermore, if it ain't
     * broken, don't fix it.
     */
    /// <summary>
    /// Pointer to low branch and to rest of the key when it is stored directly in this node, we don't
    /// have unions in java!
    /// </summary>
    protected char[] lo;
    /// <summary>
    /// Pointer to high branch.
    /// </summary>
    protected char[] hi;
    /// <summary>
    /// Pointer to equal branch and to data when this node is a string terminator.
    /// </summary>
    protected char[] eq;
    /// <summary>
    /// The character stored in this node: splitchar. Two special values are reserved:
    /// 
    /// <ul>
    ///   <li>0x0000 as string terminator
    ///   <li>0xFFFF to indicate that the branch starting at this node is compressed
    /// </ul>
    /// 
    /// <p>This shouldn't be a problem if we give the usual semantics to strings since 0xFFFF is
    /// guaranteed not to be an Unicode character.
    /// </summary>
    protected char[] sc;
    /// <summary>
    /// This vector holds the trailing of the keys when the branch is compressed.
    /// </summary>
    protected CharVector kv;
    protected char root;
    protected char freenode;
    // number of items in tree
    protected int length;
    // allocation size for arrays
    protected static readonly int BLOCK_SIZE = 2048;
    internal TernaryTree()
    {
        Init();
    }

    protected virtual void Init()
    {
        root = (char)0;
        freenode = (char)1;
        length = 0;
        lo = new char[BLOCK_SIZE];
        hi = new char[BLOCK_SIZE];
        eq = new char[BLOCK_SIZE];
        sc = new char[BLOCK_SIZE];
        kv = new CharVector();
    }

    /// <summary>
    /// Branches are initially compressed, needing one node per key plus the size of the string key.
    /// They are decompressed as needed when another key with same prefix is inserted. This saves a lot
    /// of space, specially for long keys.
    /// </summary>
    public virtual void Insert(string key, char val)
    {
        // make sure we have enough room in the arrays
        // maximum number of nodes that may be generated
        int len = key.Length + 1;
        if (freenode + len > eq.Length)
        {
            RedimNodeArrays(eq.Length + BLOCK_SIZE);
        }

        char[] strkey = new char[len--];
        key.GetChars(0, len, strkey, 0);
        strkey[len] = (char)0;
        root = Insert(root, strkey, 0, val);
    }

    public virtual void Insert(char[] key, int start, char val)
    {
        int len = Strlen(key) + 1;
        if (freenode + len > eq.Length)
        {
            RedimNodeArrays(eq.Length + BLOCK_SIZE);
        }

        root = Insert(root, key, start, val);
    }

    /// <summary>
    /// The actual insertion function, recursive version.
    /// </summary>
    private char Insert(char p, char[] key, int start, char val)
    {
        int len = Strlen(key, start);
        if (p == 0)
        {
            // this means there is no branch, this node will start a new branch.
            // Instead of doing that, we store the key somewhere else and create
            // only one node with a pointer to the key
            p = freenode++;
            // holds data
            eq[p] = val;
            length++;
            hi[p] = (char)0;
            if (len > 0)
            {
                // indicates branch is compressed
                sc[p] = (char)0xFFFF;
                // use 'lo' to hold pointer to key
                lo[p] = (char)(kv.Alloc(len + 1));
                Strcpy(kv.GetArray(), lo[p], key, start);
            }
            else
            {
                sc[p] = (char)0;
                lo[p] = (char)0;
            }

            return p;
        }

        if (sc[p] == 0xFFFF)
        {
            // branch is compressed: need to decompress
            // this will generate garbage in the external key array
            // but we can do some garbage collection later
            char pp = freenode++;
            // previous pointer to key
            lo[pp] = lo[p];
            // previous pointer to data
            eq[pp] = eq[p];
            lo[p] = (char)0;
            if (len > 0)
            {
                sc[p] = kv[lo[pp]];
                eq[p] = pp;
                lo[pp]++;
                if (kv[lo[pp]] == 0)
                {
                    // key completely decompressed leaving garbage in key array
                    lo[pp] = (char)0;
                    sc[pp] = (char)0;
                    hi[pp] = (char)0;
                }
                else
                {
                    // we only got first char of key, rest is still there
                    sc[pp] = (char)0xFFFF;
                }
            }
            else
            {
                // In this case we can save a node by swapping the new node
                // with the compressed node
                sc[pp] = (char)0xFFFF;
                hi[p] = pp;
                sc[p] = (char)0;
                eq[p] = val;
                length++;
                return p;
            }
        }

        char s = key[start];
        if (s < sc[p])
        {
            lo[p] = Insert(lo[p], key, start, val);
        }
        else if (s == sc[p])
        {
            if (s != 0)
            {
                eq[p] = Insert(eq[p], key, start + 1, val);
            }
            else
            {
                // key already in tree, overwrite data
                eq[p] = val;
            }
        }
        else
        {
            hi[p] = Insert(hi[p], key, start, val);
        }

        return p;
    }

    /// <summary>
    /// Compares 2 null terminated char arrays
    /// </summary>
    public static int Strcmp(char[] a, int startA, char[] b, int startB)
    {
        for (; a[startA] == b[startB]; startA++, startB++)
        {
            if (a[startA] == 0)
            {
                return 0;
            }
        }

        return a[startA] - b[startB];
    }

    /// <summary>
    /// Compares a string with null terminated char array
    /// </summary>
    public static int Strcmp(string str, char[] a, int start)
    {
        int i, d, len = str.Length;
        for (i = 0; i < len; i++)
        {
            d = (int)(str.CharAt(i)) - a[start + i];
            if (d != 0)
            {
                return d;
            }

            if (a[start + i] == 0)
            {
                return d;
            }
        }

        if (a[start + i] != 0)
        {
            return -a[start + i];
        }

        return 0;
    }

    public static void Strcpy(char[] dst, int di, char[] src, int si)
    {
        while (src[si] != 0)
        {
            dst[di++] = src[si++];
        }

        dst[di] = (char)0;
    }

    public static int Strlen(char[] a, int start)
    {
        int len = 0;
        for (int i = start; i < a.Length && a[i] != 0; i++)
        {
            len++;
        }

        return len;
    }

    public static int Strlen(char[] a)
    {
        return Strlen(a, 0);
    }

    public virtual int Find(string key)
    {
        int len = key.Length;
        char[] strkey = new char[len + 1];
        key.GetChars(0, len, strkey, 0);
        strkey[len] = (char)0;
        return Find(strkey, 0);
    }

    public virtual int Find(char[] key, int start)
    {
        int d;
        char p = root;
        int i = start;
        char c;
        while (p != 0)
        {
            if (sc[p] == 0xFFFF)
            {
                if (Strcmp(key, i, kv.GetArray(), lo[p]) == 0)
                {
                    return eq[p];
                }
                else
                {
                    return -1;
                }
            }

            c = key[i];
            d = c - sc[p];
            if (d == 0)
            {
                if (c == 0)
                {
                    return eq[p];
                }

                i++;
                p = eq[p];
            }
            else if (d < 0)
            {
                p = lo[p];
            }
            else
            {
                p = hi[p];
            }
        }

        return -1;
    }

    public virtual bool Knows(string key)
    {
        return (Find(key) >= 0);
    }

    // redimension the arrays
    private void RedimNodeArrays(int newsize)
    {
        int len = newsize < lo.Length ? newsize : lo.Length;
        char[] na = new char[newsize];
        Array.Copy(lo, 0, na, 0, len);
        lo = na;
        na = new char[newsize];
        Array.Copy(hi, 0, na, 0, len);
        hi = na;
        na = new char[newsize];
        Array.Copy(eq, 0, na, 0, len);
        eq = na;
        na = new char[newsize];
        Array.Copy(sc, 0, na, 0, len);
        sc = na;
    }

    public virtual int Size()
    {
        return length;
    }

    public virtual TernaryTree Clone()
    {
        TernaryTree t = new TernaryTree();
        t.lo = (char[])this.lo.Clone();
        t.hi = (char[])this.hi.Clone();
        t.eq = (char[])this.eq.Clone();
        t.sc = (char[])this.sc.Clone();
        t.kv = (CharVector)this.kv.Clone();
        t.root = this.root;
        t.freenode = this.freenode;
        t.length = this.length;
        return t;
    }

    /// <summary>
    /// Recursively insert the median first and then the median of the lower and upper halves, and so
    /// on in order to get a balanced tree. The array of keys is assumed to be sorted in ascending
    /// order.
    /// </summary>
    protected virtual void InsertBalanced(string[] k, char[] v, int offset, int n)
    {
        int m;
        if (n < 1)
        {
            return;
        }

        m = n >> 1;
        Insert(k[m + offset], v[m + offset]);
        InsertBalanced(k, v, offset, m);
        InsertBalanced(k, v, offset + m + 1, n - m - 1);
    }

    /// <summary>
    /// Balance the tree for best search performance
    /// </summary>
    public virtual void Balance()
    {
        int i = 0, n = length;
        string[] k = new string[n];
        char[] v = new char[n];
        Iterator iter = new Iterator(this);
        while (iter.HasMoreElements())
        {
            v[i] = iter.GetValue();
            k[i++] = iter.NextElement();
        }

        Init();
        InsertBalanced(k, v, 0, n); // With uniform letter distribution sc[root] should be around 'm'
    // System.out.print("After root splitchar = ");
    // System.out.println(sc[root]);
    }

    /// <summary>
    /// Each node stores a character (splitchar) which is part of some key(s). In a compressed branch
    /// (one that only contain a single string key) the trailer of the key which is not already in
    /// nodes is stored externally in the kv array. As items are inserted, key substrings decrease.
    /// Some substrings may completely disappear when the whole branch is totally decompressed. The
    /// tree is traversed to find the key substrings actually used. In addition, duplicate substrings
    /// are removed using a map (implemented with a TernaryTree!).
    /// </summary>
    public virtual void TrimToSize()
    {
        // first balance the tree for best performance
        Balance();
        // redimension the node arrays
        RedimNodeArrays(freenode);
        // ok, compact kv array
        CharVector kx = new CharVector();
        kx.Alloc(1);
        TernaryTree map = new TernaryTree();
        Compact(kx, map, root);
        kv = kx;
        kv.TrimToSize();
    }

    private void Compact(CharVector kx, TernaryTree map, char p)
    {
        int k;
        if (p == 0)
        {
            return;
        }

        if (sc[p] == 0xFFFF)
        {
            k = map.Find(kv.GetArray(), lo[p]);
            if (k < 0)
            {
                k = kx.Alloc(Strlen(kv.GetArray(), lo[p]) + 1);
                Strcpy(kx.GetArray(), k, kv.GetArray(), lo[p]);
                map.Insert(kx.GetArray(), k, (char)(k));
            }

            lo[p] = (char)(k);
        }
        else
        {
            Compact(kx, map, lo[p]);
            if (sc[p] != 0)
            {
                Compact(kx, map, eq[p]);
            }

            Compact(kx, map, hi[p]);
        }
    }

    public virtual Enumeration<string> Keys()
    {
        return new Iterator(this);
    }

    /// <summary>
    /// Enumeration over TST keys
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class Iterator : Enumeration<string>
    {
        /// <summary>
        /// current node index
        /// </summary>
        internal int cur;
        /// <summary>
        /// current key
        /// </summary>
        internal string curkey;
        internal class Item : ICloneable
        {
            internal char parent;
            internal char child;
            public Item()
            {
                parent = (char)0;
                child = (char)0;
            }

            public Item(char p, char c)
            {
                parent = p;
                child = c;
            }

            public virtual Item Clone()
            {
                return new Item(parent, child);
            }

            object System.ICloneable.Clone()
            {
                return Clone();
            }
        }

        /// <summary>
        /// Node stack
        /// </summary>
        internal Deque<Item> ns;
        /// <summary>
        /// key stack implemented with a StringBuilder
        /// </summary>
        internal StringBuilder ks;
        public Iterator(TernaryTree pclass)
        {
            this.pclass = pclass;
            cur = -1;
            ns = new Deque<Item>();
            ks = new StringBuilder();
            Rewind();
        }

        public virtual void Rewind()
        {
            ns.Clear();
            ks.SetLength(0);
            cur = this.pclass.root;
            Run();
        }

        public virtual string NextElement()
        {
            string res = curkey;
            cur = Up();
            Run();
            return res;
        }

        public virtual char GetValue()
        {
            if (cur >= 0)
            {
                return this.pclass.eq[cur];
            }

            return (char)0;
        }

        public virtual bool HasMoreElements()
        {
            return (cur != -1);
        }

        /// <summary>
        /// traverse upwards
        /// </summary>
        private int Up()
        {
            Item i = new Item();
            int res = 0;
            if (ns.IsEmpty())
            {
                return -1;
            }

            if (cur != 0 && this.pclass.sc[cur] == 0)
            {
                return this.pclass.lo[cur];
            }

            bool climb = true;
            while (climb)
            {
                i = ns.Pop();
                i.child++;
                switch (i.child)
                {
                    case (char)1:
                        if (this.pclass.sc[i.parent] != 0)
                        {
                            res = this.pclass.eq[i.parent];
                            ns.Push(i.Clone());
                            ks.Append(this.pclass.sc[i.parent]);
                        }
                        else
                        {
                            i.child++;
                            ns.Push(i.Clone());
                            res = this.pclass.hi[i.parent];
                        }

                        climb = false;
                        break;
                    case (char)2:
                        res = this.pclass.hi[i.parent];
                        ns.Push(i.Clone());
                        if (ks.Length > 0)
                        {
                            // pop
                            ks.SetLength(ks.Length - 1);
                        }

                        climb = false;
                        break;
                    default:
                        if (ns.IsEmpty())
                        {
                            return -1;
                        }

                        climb = true;
                        break;
                }
            }

            return res;
        }

        /// <summary>
        /// traverse the tree to find next key
        /// </summary>
        private int Run()
        {
            if (cur == -1)
            {
                return -1;
            }

            bool leaf = false;
            while (true)
            {
                // first go down on low branch until leaf or compressed branch
                while (cur != 0)
                {
                    if (this.pclass.sc[cur] == 0xFFFF)
                    {
                        leaf = true;
                        break;
                    }

                    ns.Push(new Item((char)(cur), '\0'));
                    if (this.pclass.sc[cur] == 0)
                    {
                        leaf = true;
                        break;
                    }

                    cur = this.pclass.lo[cur];
                }

                if (leaf)
                {
                    break;
                }

                // nothing found, go up one node and try again
                cur = Up();
                if (cur == -1)
                {
                    return -1;
                }
            }

            // The current node should be a data node and
            // the key should be in the key stack (at least partially)
            StringBuilder buf = new StringBuilder(ks.ToString());
            if (this.pclass.sc[cur] == 0xFFFF)
            {
                int p = this.pclass.lo[cur];
                while (this.pclass.kv[p] != 0)
                {
                    buf.Append(this.pclass.kv[p++]);
                }
            }

            curkey = buf.ToString();
            return 0;
        }

        private readonly TernaryTree pclass;
    }

    public virtual void PrintStats(System.IO.Stream @out)
    {
        @out.Println("Number of keys = " + Convert.ToString(length, CultureInfo.InvariantCulture));
        @out.Println("Node count = " + Convert.ToString(freenode));
        // System.out.println("Array length = " + Integer.toString(eq.length));
        @out.Println("Key Array length = " + Convert.ToString(kv.Length(), CultureInfo.InvariantCulture)); /*
     * for(int i=0; i<kv.length(); i++) if ( kv.get(i) != 0 )
     * System.out.print(kv.get(i)); else System.out.println("");
     * System.out.println("Keys:"); for(Enumeration enum = keys();
     * enum.hasMoreElements(); ) System.out.println(enum.nextElement());
     */
    } /*
  public static void main(String[] args) {
    TernaryTree tt = new TernaryTree();
    tt.insert("Carlos", 'C');
    tt.insert("Car", 'r');
    tt.insert("palos", 'l');
    tt.insert("pa", 'p');
    tt.trimToSize();
    System.out.println((char) tt.find("Car"));
    System.out.println((char) tt.find("Carlos"));
    System.out.println((char) tt.find("alto"));
    tt.printStats(System.out);
  }
  */

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}