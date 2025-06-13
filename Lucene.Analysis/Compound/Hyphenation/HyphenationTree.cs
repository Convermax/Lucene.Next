using Org.Xml.Sax;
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

namespace Lucene.Analysis.Compound.Hyphenation;
public class HyphenationTree : TernaryTree, PatternConsumer
{
    /// <summary>
    /// value space: stores the interletter values
    /// </summary>
    protected ByteVector vspace;
    /// <summary>
    /// This map stores hyphenation exceptions
    /// </summary>
    protected Dictionary<string, List<object>> stoplist;
    /// <summary>
    /// This map stores the character classes
    /// </summary>
    protected TernaryTree classmap;
    /// <summary>
    /// Temporary map to store interletter values on pattern loading.
    /// </summary>
    private TernaryTree ivalues;
    public HyphenationTree()
    {
        // usually a small table
        stoplist = new Dictionary(23);
        classmap = new TernaryTree();
        vspace = new ByteVector();
        // this reserves index 0, which we don't use
        vspace.Alloc(1);
    }

    /// <summary>
    /// Packs the values by storing them in 4 bits, two values into a byte Values range is from 0 to 9.
    /// We use zero as terminator, so we'll add 1 to the value.
    /// </summary>
    /// <param name = "values">a string of digits from '0' to '9' representing the interletter values.</param>
    /// <returns>the index into the vspace array where the packed values are stored.</returns>
    protected virtual int PackValues(string values)
    {
        int i, n = values.Length();
        int m = (n & 1) == 1 ? (n >> 1) + 2 : (n >> 1) + 1;
        int offset = vspace.Alloc(m);
        byte[] va = vspace.GetArray();
        for (i = 0; i < n; i++)
        {
            int j = i >> 1;
            byte v = (byte)(((values.CharAt(i) - '0' + 1) & 0x0f));
            if ((i & 1) == 1)
            {
                va[j + offset] = (byte)((va[j + offset] | v));
            }
            else
            {
                // big endian
                va[j + offset] = (byte)((v << 4));
            }
        }

        // terminator
        va[m - 1 + offset] = 0;
        return offset;
    }

    protected virtual string UnpackValues(int k)
    {
        StringBuilder buf = new StringBuilder();
        byte v = vspace[k++];
        while (v != 0)
        {
            char c = (char)((((v & 0xf0) >>> 4) - 1 + '0'));
            buf.Append(c);
            c = (char)((v & 0x0f));
            if (c == 0)
            {
                break;
            }

            c = (char)((c - 1 + '0'));
            buf.Append(c);
            v = vspace[k++];
        }

        return buf.ToString();
    }

    /// <summary>
    /// Read hyphenation patterns from an XML file.
    /// </summary>
    /// <param name = "source">the InputSource for the file</param>
    /// <exception cref = "IOException">In case the parsing fails</exception>
    public virtual void LoadPatterns(InputSource source)
    {
        PatternParser pp = new PatternParser(this);
        ivalues = new TernaryTree();
        pp.Parse(source);
        // patterns/values should be now in the tree
        // let's optimize a bit
        TrimToSize();
        vspace.TrimToSize();
        classmap.TrimToSize();
        // get rid of the auxiliary map
        ivalues = null;
    }

    public virtual string FindPattern(string pat)
    {
        int k = base.Find(pat);
        if (k >= 0)
        {
            return UnpackValues(k);
        }

        return "";
    }

    /// <summary>
    /// String compare, returns 0 if equal or t is a substring of s
    /// </summary>
    protected virtual int Hstrcmp(char[] s, int si, char[] t, int ti)
    {
        for (; s[si] == t[ti]; si++, ti++)
        {
            if (s[si] == 0)
            {
                return 0;
            }
        }

        if (t[ti] == 0)
        {
            return 0;
        }

        return s[si] - t[ti];
    }

    protected virtual byte[] GetValues(int k)
    {
        StringBuilder buf = new StringBuilder();
        byte v = vspace[k++];
        while (v != 0)
        {
            char c = (char)((((v & 0xf0) >>> 4) - 1));
            buf.Append(c);
            c = (char)((v & 0x0f));
            if (c == 0)
            {
                break;
            }

            c = (char)((c - 1));
            buf.Append(c);
            v = vspace[k++];
        }

        byte[] res = new byte[buf.Length()];
        for (int i = 0; i < res.Length; i++)
        {
            res[i] = (byte)(buf.CharAt(i));
        }

        return res;
    }

    /// <summary>
    /// Search for all possible partial matches of word starting at index an update interletter values.
    /// In other words, it does something like: <code>
    /// for(i=0; i&lt;patterns.length; i++) {
    /// if ( word.substring(index).startsWidth(patterns[i]) )
    /// update_interletter_values(patterns[i]);
    /// }
    /// </code>
    /// 
    /// <p>But it is done in an efficient way since the patterns are stored in a ternary tree. In fact,
    /// this is the whole purpose of having the tree: doing this search without having to test every
    /// single pattern. The number of patterns for languages such as English range from 4000 to 10000.
    /// Thus, doing thousands of string comparisons for each word to hyphenate would be really slow
    /// without the tree. The tradeoff is memory, but using a ternary tree instead of a trie, almost
    /// halves the memory used by Lout or TeX. It's also faster than using a hash table
    /// </summary>
    /// <param name = "word">null terminated word to match</param>
    /// <param name = "index">start index from word</param>
    /// <param name = "il">interletter values array to update</param>
    protected virtual void SearchPatterns(char[] word, int index, byte[] il)
    {
        byte[] values;
        int i = index;
        char p, q;
        char sp = word[i];
        p = root;
        while (p > 0 && p < sc.Length)
        {
            if (sc[p] == 0xFFFF)
            {
                if (Hstrcmp(word, i, kv.GetArray(), lo[p]) == 0)
                {
                    // data pointer is in eq[]
                    values = GetValues(eq[p]);
                    int j = index;
                    for (int k = 0; k < values.Length; k++)
                    {
                        if (j < il.Length && values[k] > il[j])
                        {
                            il[j] = values[k];
                        }

                        j++;
                    }
                }

                return;
            }

            int d = sp - sc[p];
            if (d == 0)
            {
                if (sp == 0)
                {
                    break;
                }

                sp = word[++i];
                p = eq[p];
                q = p;
                // look for a pattern ending at this position by searching for
                // the null char ( splitchar == 0 )
                while (q > 0 && q < sc.Length)
                {
                    if (sc[q] == 0xFFFF)
                    {
                        // stop at compressed branch
                        break;
                    }

                    if (sc[q] == 0)
                    {
                        values = GetValues(eq[q]);
                        int j = index;
                        for (int k = 0; k < values.Length; k++)
                        {
                            if (j < il.Length && values[k] > il[j])
                            {
                                il[j] = values[k];
                            }

                            j++;
                        }

                        break;
                    }
                    else
                    {
                        /// <summary>
                        /// actually the code should be: q = sc[q] < 0 ? hi [ q ] :  lo [ q ] ; but  java  chars  are / / / unsigned
                        /// </summary>
                        q = lo[q];
                    }
                }
            }
            else
            {
                p = d < 0 ? lo[p] : hi[p];
            }
        }
    }

    /// <summary>
    /// Hyphenate word and return a Hyphenation object.
    /// </summary>
    /// <param name = "word">the word to be hyphenated</param>
    /// <param name = "remainCharCount">Minimum number of characters allowed before the hyphenation point.</param>
    /// <param name = "pushCharCount">Minimum number of characters allowed after the hyphenation point.</param>
    /// <returns>a {@link Hyphenation Hyphenation} object representing the hyphenated word or null if
    ///     word is not hyphenated.</returns>
    public virtual Hyphenation Hyphenate(string word, int remainCharCount, int pushCharCount)
    {
        char[] w = word.ToCharArray();
        return Hyphenate(w, 0, w.Length, remainCharCount, pushCharCount);
    }

    /// <summary>
    /// w = "****nnllllllnnn*****", where n is a non-letter, l is a letter, all n may be absent, the
    /// first n is at offset, the first l is at offset + iIgnoreAtBeginning; word = ".llllll.'\0'***",
    /// where all l in w are copied into word. In the first part of the routine len = w.length, in the
    /// second part of the routine len = word.length. Three indices are used: index(w), the index in w,
    /// index(word), the index in word, letterindex(word), the index in the letter part of word. The
    /// following relations exist: index(w) = offset + i - 1 index(word) = i - iIgnoreAtBeginning
    /// letterindex(word) = index(word) - 1 (see first loop). It follows that: index(w) - index(word) =
    /// offset - 1 + iIgnoreAtBeginning index(w) = letterindex(word) + offset + iIgnoreAtBeginning
    /// </summary>
    /// <summary>
    /// Hyphenate word and return an array of hyphenation points.
    /// </summary>
    /// <param name = "w">char array that contains the word</param>
    /// <param name = "offset">Offset to first character in word</param>
    /// <param name = "len">Length of word</param>
    /// <param name = "remainCharCount">Minimum number of characters allowed before the hyphenation point.</param>
    /// <param name = "pushCharCount">Minimum number of characters allowed after the hyphenation point.</param>
    /// <returns>a {@link Hyphenation Hyphenation} object representing the hyphenated word or null if
    ///     word is not hyphenated.</returns>
    public virtual Hyphenation Hyphenate(char[] w, int offset, int len, int remainCharCount, int pushCharCount)
    {
        int i;
        char[] word = new char[len + 3];
        // normalize word
        char[] c = new char[2];
        int iIgnoreAtBeginning = 0;
        int iLength = len;
        bool bEndOfLetters = false;
        for (i = 1; i <= len; i++)
        {
            c[0] = w[offset + i - 1];
            int nc = classmap.Find(c, 0);
            if (nc < 0)
            {
                // found a non-letter character ...
                if (i == (1 + iIgnoreAtBeginning))
                {
                    // ... before any letter character
                    iIgnoreAtBeginning++;
                }
                else
                {
                    // ... after a letter character
                    bEndOfLetters = true;
                }

                iLength--;
            }
            else
            {
                if (!bEndOfLetters)
                {
                    word[i - iIgnoreAtBeginning] = (char)(nc);
                }
                else
                {
                    return null;
                }
            }
        }

        len = iLength;
        if (len < (remainCharCount + pushCharCount))
        {
            // word is too short to be hyphenated
            return null;
        }

        int[] result = new int[len + 1];
        int k = 0;
        // check exception list first
        string sw = new string (word, 1, len);
        List<object> hw;
        if ((hw = stoplist[sw]) != null)
        {
            // assume only simple hyphens (Hyphen.pre="-", Hyphen.post = Hyphen.no =
            // null)
            int j = 0;
            for (i = 0; i < hw.Count; i++)
            {
                object o = hw[i];
                // j = index(sw) = letterindex(word)?
                // result[k] = corresponding index(w)
                if (o is string s)
                {
                    j += s.Length();
                    if (j >= remainCharCount && j < (len - pushCharCount))
                    {
                        result[k++] = j + iIgnoreAtBeginning;
                    }
                }
            }
        }
        else
        {
            // use algorithm to get hyphenation points
            // word start marker
            word[0] = '.';
            // word end marker
            word[len + 1] = '.';
            // null terminated
            word[len + 2] = 0;
            // initialized to zero
            byte[] il = new byte[len + 3];
            for (i = 0; i < len + 1; i++)
            {
                SearchPatterns(word, i, il);
            }

            // hyphenation points are located where interletter value is odd
            // i is letterindex(word),
            // i + 1 is index(word),
            // result[k] = corresponding index(w)
            for (i = 0; i < len; i++)
            {
                if (((il[i + 1] & 1) == 1) && i >= remainCharCount && i <= (len - pushCharCount))
                {
                    result[k++] = i + iIgnoreAtBeginning;
                }
            }
        }

        if (k > 0)
        {
            // trim result array
            int[] res = new int[k + 2];
            Array.Copy(result, 0, res, 1, k);
            // We add the synthetical hyphenation points
            // at the beginning and end of the word
            res[0] = 0;
            res[k + 1] = len;
            return new Hyphenation(res);
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Add a character class to the tree. It is used by {@link PatternParser PatternParser} as
    /// callback to add character classes. Character classes define the valid word characters for
    /// hyphenation. If a word contains a character not defined in any of the classes, it is not
    /// hyphenated. It also defines a way to normalize the characters in order to compare them with the
    /// stored patterns. Usually pattern files use only lower case characters, in this case a class for
    /// letter 'a', for example, should be defined as "aA", the first character being the normalization
    /// char.
    /// </summary>
    public virtual void AddClass(string chargroup)
    {
        if (chargroup.Length() > 0)
        {
            char equivChar = chargroup.CharAt(0);
            char[] key = new char[2];
            key[1] = 0;
            for (int i = 0; i < chargroup.Length(); i++)
            {
                key[0] = chargroup.CharAt(i);
                classmap.Insert(key, 0, equivChar);
            }
        }
    }

    /// <summary>
    /// Add an exception to the tree. It is used by {@link PatternParser PatternParser} class as
    /// callback to store the hyphenation exceptions.
    /// </summary>
    /// <param name = "word">normalized word</param>
    /// <param name = "hyphenatedword">a vector of alternating strings and {@link Hyphen hyphen} objects.</param>
    public virtual void AddException(string word, List<object> hyphenatedword)
    {
        stoplist.Put(word, hyphenatedword);
    }

    /// <summary>
    /// Add a pattern to the tree. Mainly, to be used by {@link PatternParser PatternParser} class as
    /// callback to add a pattern to the tree.
    /// </summary>
    /// <param name = "pattern">the hyphenation pattern</param>
    /// <param name = "ivalue">interletter weight values indicating the desirability and priority of hyphenating
    ///     at a given point within the pattern. It should contain only digit characters. (i.e. '0' to
    ///     '9').</param>
    public virtual void AddPattern(string pattern, string ivalue)
    {
        int k = ivalues.Find(ivalue);
        if (k <= 0)
        {
            k = PackValues(ivalue);
            ivalues.Insert(ivalue, (char)(k));
        }

        Insert(pattern, (char)(k));
    }

    public override void PrintStats(System.IO.Stream @out)
    {
        @out.Println("Value space size = " + Convert.ToString(vspace.Length()));
        base.PrintStats(@out);
    }
}