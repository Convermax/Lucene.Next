using System.Globalization;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search.Suggest.Tst;

/// <summary>
/// Suggest implementation based on a <see href="http://en.wikipedia.org/wiki/Ternary_search_tree">Ternary Search Tree</see>
/// </summary>
/// <seealso cref="TSTAutocomplete"/>
public class TSTLookup : Lookup
{
    internal TernaryTreeNode root = new TernaryTreeNode();
    internal TSTAutocomplete autocomplete = new TSTAutocomplete();

    /// <summary>
    /// Number of entries the lookup was built with
    /// </summary>
    private long count = 0;

    private readonly Directory tempDir;
    private readonly string tempFileNamePrefix;

    /// <summary>
    /// Creates a new TSTLookup with an empty Ternary Search Tree.
    /// </summary>
    /// <seealso cref="Build(IInputIterator)"/>
    public TSTLookup() : this(null, null)
    {
    }

    /// <summary>
    /// Creates a new TSTLookup, for building.
    /// </summary>
    /// <seealso cref="Build(IInputIterator)"/>
    public TSTLookup(Directory tempDir, string tempFileNamePrefix)
    {
        this.tempDir = tempDir;
        this.tempFileNamePrefix = tempFileNamePrefix;
    }

    // TODO: Review if this comparator is really needed for TST to work correctly!!!

    /// <summary>
    /// TST uses UTF-16 sorting, so we need a suitable BytesRef comparator to do this.
    /// </summary>
    private static readonly IComparer<BytesRef> utf8SortedAsUTF16SortOrder = Comparer<BytesRef>.Create((a, b) =>
    {
        byte[] aBytes = a.Bytes;
        int aUpto = a.Offset;
        byte[] bBytes = b.Bytes;
        int bUpto = b.Offset;
        int aStop = aUpto + Math.Min(a.Length, b.Length);

        while (aUpto < aStop)
        {
            int aByte = aBytes[aUpto++] & 0xff;
            int bByte = bBytes[bUpto++] & 0xff;

            if (aByte != bByte)
            {
                // See
                // http://icu-project.org/docs/papers/utf16_code_point_order.html#utf-8-in-utf-16-order

                // We know the terms are not equal, but, we may
                // have to carefully fixup the bytes at the
                // difference to match UTF16's sort order:

                // NOTE: instead of moving supplementary code points (0xee and 0xef) to the unused 0xfe
                // and 0xff, we move them to the unused 0xfc and 0xfd [reserved for future 6-byte
                // character sequences]
                // this reserves 0xff for preflex's term reordering (surrogate dance), and if unicode
                // grows such that 6-byte sequences are needed we have much bigger problems anyway.
                if (aByte >= 0xee && bByte >= 0xee)
                {
                    if ((aByte & 0xfe) == 0xee)
                    {
                        aByte += 0xe;
                    }

                    if ((bByte & 0xfe) == 0xee)
                    {
                        bByte += 0xe;
                    }
                }

                return aByte - bByte;
            }
        }

        // One is a prefix of the other, or, they are equal:
        return a.Length - b.Length;
    });

    public override void Build(IInputIterator iterator)
    {
        if (iterator.HasPayloads())
        {
            throw new ArgumentException("this suggester doesn't support payloads");
        }

        if (iterator.HasContexts())
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        root = new TernaryTreeNode();

        // make sure it's sorted and the comparator uses UTF16 sort order
        iterator = new SortedInputIterator(tempDir, tempFileNamePrefix, iterator, utf8SortedAsUTF16SortOrder);
        count = 0;
        List<string> tokens = new List<string>();
        List<object> vals = new List<object>();
        BytesRef spare;
        CharsRefBuilder charsSpare = new CharsRefBuilder();
        while ((spare = iterator.Next()) != null)
        {
            charsSpare.CopyUTF8Bytes(spare);
            tokens.Add(charsSpare.ToString());
            vals.Add(iterator.Weight());
            count++;
        }

        autocomplete.BalancedTree(tokens.ToArray(), vals.ToArray(), 0, tokens.Count - 1, root);
    }

    /// <summary>
    /// <para>
    /// Adds a new node if <c>key</c> already exists, otherwise replaces its value.
    /// </para>
    /// <para>
    /// This method always returns true.
    /// </para>
    /// </summary>
    public virtual bool Add(string key, object value)
    {
        autocomplete.Insert(root, key, value, 0);
        // XXX we don't know if a new node was created
        return true;
    }

    /// <summary>
    /// Returns the value for the specified key, or null if the key does not exist.
    /// </summary>
    public virtual object Get(string key)
    {
        IList<TernaryTreeNode> list = autocomplete.PrefixCompletion(root, key, 0);
        if (list == null || list.IsEmpty())
        {
            return null;
        }

        foreach (TernaryTreeNode n in list)
        {
            if (CharSeqEquals(n.token, key))
            {
                return n.val;
            }
        }

        return null;
    }

    private static bool CharSeqEquals(string left, string right)
    {
        int len = left.Length;
        if (len != right.Length)
        {
            return false;
        }

        for (int i = 0; i < len; i++)
        {
            if (left.CharAt(i) != right.CharAt(i))
            {
                return false;
            }
        }

        return true;
    }

    public override IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool onlyMorePopular, int num)
    {
        if (contexts != null)
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        IList<TernaryTreeNode> list = autocomplete.PrefixCompletion(root, key, 0);
        IList<LookupResult> res = new List<LookupResult>();
        if (list == null || list.IsEmpty())
        {
            return res;
        }

        int maxCnt = Math.Min(num, list.Count);
        if (onlyMorePopular)
        {
            PriorityQueue<LookupResult> queue = PriorityQueue.UsingComparator(num, Comparator.ComparingLong<LookupResult>(lr => lr.Value));

            foreach (TernaryTreeNode ttn in list)
            {
                queue.InsertWithOverflow(new LookupResult(ttn.token, ToLongValue(ttn.val)));
            }

            Collections.AddAll(res, queue.DrainToArrayHighestFirst(size => new LookupResult[size]));
        }
        else
        {
            for (int i = 0; i < maxCnt; i++)
            {
                TernaryTreeNode ttn = list[i];
                res.Add(new LookupResult(ttn.token, ToLongValue(ttn.val)));
            }
        }

        return res;
    }

    private static readonly byte LoKid = 0x01;
    private static readonly byte EqKid = 0x02;
    private static readonly byte HiKid = 0x04;
    private static readonly byte HasToken = 0x08;
    private static readonly byte HasValue = 0x10;

    private static long ToLongValue(object val) => val switch
    {
        long l => l,
        int i => i,
        double d => (long)d,
        float f => (long)f,
        _ => throw new InvalidCastException("not a number: " + val),
    };

    // pre-order traversal
    private void ReadRecursively(DataInput @in, TernaryTreeNode node)
    {
        node.splitchar = @in.ReadString().CharAt(0);
        byte mask = @in.ReadByte();
        if ((mask & HasToken) != 0)
        {
            node.token = @in.ReadString();
        }

        if ((mask & HasValue) != 0)
        {
            node.val = @in.ReadLong();
        }

        if ((mask & LoKid) != 0)
        {
            node.loKid = new TernaryTreeNode();
            ReadRecursively(@in, node.loKid);
        }

        if ((mask & EqKid) != 0)
        {
            node.eqKid = new TernaryTreeNode();
            ReadRecursively(@in, node.eqKid);
        }

        if ((mask & HiKid) != 0)
        {
            node.hiKid = new TernaryTreeNode();
            ReadRecursively(@in, node.hiKid);
        }
    }

    // pre-order traversal
    private void WriteRecursively(DataOutput @out, TernaryTreeNode node)
    {
        // write out the current node
        @out.WriteString(new string(new char[] { node.splitchar }, 0, 1));
        // prepare a mask of kids
        byte mask = 0;
        if (node.eqKid != null)
            mask |= EqKid;
        if (node.loKid != null)
            mask |= LoKid;
        if (node.hiKid != null)
            mask |= HiKid;
        if (node.token != null)
            mask |= HasToken;
        if (node.val != null)
            mask |= HasValue;
        @out.WriteByte(mask);
        if (node.token != null)
            @out.WriteString(node.token);
        if (node.val != null)
            @out.WriteLong(ToLongValue(node.val));
        // recurse and write kids
        if (node.loKid != null)
        {
            WriteRecursively(@out, node.loKid);
        }

        if (node.eqKid != null)
        {
            WriteRecursively(@out, node.eqKid);
        }

        if (node.hiKid != null)
        {
            WriteRecursively(@out, node.hiKid);
        }
    }

    public override bool Store(DataOutput output)
    {
        lock (this)
        {
            output.WriteVLong(count);
            WriteRecursively(output, root);
            return true;
        }
    }

    public override bool Load(DataInput input)
    {
        lock (this)
        {
            count = input.ReadVLong();
            root = new TernaryTreeNode();
            ReadRecursively(input, root);
            return true;
        }
    }

    /// <summary>
    /// Returns byte size of the underlying TST
    /// </summary>
    public override long RamBytesUsed
    {
        get
        {
            long mem = RamUsageEstimator.ShallowSizeOf(this);
            if (root != null)
            {
                mem += root.SizeInBytes();
            }

            return mem;
        }
    }

    public override long Count => count;
}
