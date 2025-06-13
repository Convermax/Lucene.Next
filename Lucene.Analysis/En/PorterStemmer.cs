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

namespace Lucene.Analysis.En;
internal class PorterStemmer
{
    private char[] b;
    private int i, j, k, k0;
    private bool dirty = false;
    private static readonly int INITIAL_SIZE = 50;
    public PorterStemmer()
    {
        b = new char[INITIAL_SIZE];
        i = 0;
    }

    /// <summary>
    /// reset() resets the stemmer so it can stem another word. If you invoke the stemmer by calling
    /// add(char) and then stem(), you must call reset() before starting another word.
    /// </summary>
    public virtual void Reset()
    {
        i = 0;
        dirty = false;
    }

    /// <summary>
    /// Add a character to the word being stemmed. When you are finished adding characters, you can
    /// call stem(void) to process the word.
    /// </summary>
    public virtual void Add(char ch)
    {
        if (b.Length <= i)
        {
            b = ArrayUtil.Grow(b, i + 1);
        }

        b[i++] = ch;
    }

    /// <summary>
    /// After a word has been stemmed, it can be retrieved by toString(), or a reference to the
    /// internal buffer can be retrieved by getResultBuffer and getResultLength (which is generally
    /// more efficient.)
    /// </summary>
    public override string ToString()
    {
        return new string (b, 0, i);
    }

    /// <summary>
    /// Returns the length of the word resulting from the stemming process.
    /// </summary>
    public virtual int GetResultLength()
    {
        return i;
    }

    /// <summary>
    /// Returns a reference to a character buffer containing the results of the stemming process. You
    /// also need to consult getResultLength() to determine the length of the result.
    /// </summary>
    public virtual char[] GetResultBuffer()
    {
        return b;
    }

    private bool Cons(int i)
    {
        switch (b[i])
        {
            case 'a':
            case 'e':
            case 'i':
            case 'o':
            case 'u':
                return false;
            case 'y':
                return (i == k0) ? true : !Cons(i - 1);
            default:
                return true;
                break;
        }
    }

    private int M()
    {
        int n = 0;
        int i = k0;
        while (true)
        {
            if (i > j)
                return n;
            if (!Cons(i))
                break;
            i++;
        }

        i++;
        while (true)
        {
            while (true)
            {
                if (i > j)
                    return n;
                if (Cons(i))
                    break;
                i++;
            }

            i++;
            n++;
            while (true)
            {
                if (i > j)
                    return n;
                if (!Cons(i))
                    break;
                i++;
            }

            i++;
        }
    }

    private bool Vowelinstem()
    {
        int i;
        for (i = k0; i <= j; i++)
            if (!Cons(i))
                return true;
        return false;
    }

    private bool Doublec(int j)
    {
        if (j < k0 + 1)
            return false;
        if (b[j] != b[j - 1])
            return false;
        return Cons(j);
    }

    private bool Cvc(int i)
    {
        if (i < k0 + 2 || !Cons(i) || Cons(i - 1) || !Cons(i - 2))
            return false;
        else
        {
            int ch = b[i];
            if (ch == 'w' || ch == 'x' || ch == 'y')
                return false;
        }

        return true;
    }

    private bool Ends(string s)
    {
        int l = s.Length();
        int o = k - l + 1;
        if (o < k0)
            return false;
        for (int i = 0; i < l; i++)
            if (b[o + i] != s.CharAt(i))
                return false;
        j = k - l;
        return true;
    }

    internal virtual void Setto(string s)
    {
        int l = s.Length();
        int o = j + 1;
        for (int i = 0; i < l; i++)
            b[o + i] = s.CharAt(i);
        k = j + l;
        dirty = true;
    }

    internal virtual void R(string s)
    {
        if (M() > 0)
            Setto(s);
    }

    private void Step1()
    {
        if (b[k] == 's')
        {
            if (Ends("sses"))
                k -= 2;
            else if (Ends("ies"))
                Setto("i");
            else if (b[k - 1] != 's')
                k--;
        }

        if (Ends("eed"))
        {
            if (M() > 0)
                k--;
        }
        else if ((Ends("ed") || Ends("ing")) && Vowelinstem())
        {
            k = j;
            if (Ends("at"))
                Setto("ate");
            else if (Ends("bl"))
                Setto("ble");
            else if (Ends("iz"))
                Setto("ize");
            else if (Doublec(k))
            {
                int ch = b[k--];
                if (ch == 'l' || ch == 's' || ch == 'z')
                    k++;
            }
            else if (M() == 1 && Cvc(k))
                Setto("e");
        }
    }

    private void Step2()
    {
        if (Ends("y") && Vowelinstem())
        {
            b[k] = 'i';
            dirty = true;
        }
    }

    private void Step3()
    {
        if (k == k0)
            return;
        /* For Bug 1 */
        switch (b[k - 1])
        {
            case 'a':
                if (Ends("ational"))
                {
                    R("ate");
                    break;
                }

                if (Ends("tional"))
                {
                    R("tion");
                    break;
                }

                break;
            case 'c':
                if (Ends("enci"))
                {
                    R("ence");
                    break;
                }

                if (Ends("anci"))
                {
                    R("ance");
                    break;
                }

                break;
            case 'e':
                if (Ends("izer"))
                {
                    R("ize");
                    break;
                }

                break;
            case 'l':
                if (Ends("bli"))
                {
                    R("ble");
                    break;
                }

                if (Ends("alli"))
                {
                    R("al");
                    break;
                }

                if (Ends("entli"))
                {
                    R("ent");
                    break;
                }

                if (Ends("eli"))
                {
                    R("e");
                    break;
                }

                if (Ends("ousli"))
                {
                    R("ous");
                    break;
                }

                break;
            case 'o':
                if (Ends("ization"))
                {
                    R("ize");
                    break;
                }

                if (Ends("ation"))
                {
                    R("ate");
                    break;
                }

                if (Ends("ator"))
                {
                    R("ate");
                    break;
                }

                break;
            case 's':
                if (Ends("alism"))
                {
                    R("al");
                    break;
                }

                if (Ends("iveness"))
                {
                    R("ive");
                    break;
                }

                if (Ends("fulness"))
                {
                    R("ful");
                    break;
                }

                if (Ends("ousness"))
                {
                    R("ous");
                    break;
                }

                break;
            case 't':
                if (Ends("aliti"))
                {
                    R("al");
                    break;
                }

                if (Ends("iviti"))
                {
                    R("ive");
                    break;
                }

                if (Ends("biliti"))
                {
                    R("ble");
                    break;
                }

                break;
            case 'g':
                if (Ends("logi"))
                {
                    R("log");
                    break;
                }
        }
    }

    private void Step4()
    {
        switch (b[k])
        {
            case 'e':
                if (Ends("icate"))
                {
                    R("ic");
                    break;
                }

                if (Ends("ative"))
                {
                    R("");
                    break;
                }

                if (Ends("alize"))
                {
                    R("al");
                    break;
                }

                break;
            case 'i':
                if (Ends("iciti"))
                {
                    R("ic");
                    break;
                }

                break;
            case 'l':
                if (Ends("ical"))
                {
                    R("ic");
                    break;
                }

                if (Ends("ful"))
                {
                    R("");
                    break;
                }

                break;
            case 's':
                if (Ends("ness"))
                {
                    R("");
                    break;
                }

                break;
        }
    }

    private void Step5()
    {
        if (k == k0)
            return;
        /* for Bug 1 */
        switch (b[k - 1])
        {
            case 'a':
                if (Ends("al"))
                    break;
                return;
            case 'c':
                if (Ends("ance"))
                    break;
                if (Ends("ence"))
                    break;
                return;
            case 'e':
                if (Ends("er"))
                    break;
                return;
            case 'i':
                if (Ends("ic"))
                    break;
                return;
            case 'l':
                if (Ends("able"))
                    break;
                if (Ends("ible"))
                    break;
                return;
            case 'n':
                if (Ends("ant"))
                    break;
                if (Ends("ement"))
                    break;
                if (Ends("ment"))
                    break;
                /* element etc. not stripped before the m */
                if (Ends("ent"))
                    break;
                return;
            case 'o':
                if (Ends("ion") && j >= 0 && (b[j] == 's' || b[j] == 't'))
                    break;
                /* j >= 0 fixes Bug 2 */
                if (Ends("ou"))
                    break;
                return;
            case 's':
                if (Ends("ism"))
                    break;
                return;
            case 't':
                if (Ends("ate"))
                    break;
                if (Ends("iti"))
                    break;
                return;
            case 'u':
                if (Ends("ous"))
                    break;
                return;
            case 'v':
                if (Ends("ive"))
                    break;
                return;
            case 'z':
                if (Ends("ize"))
                    break;
                return;
            default:
                return;
                break;
        }

        if (M() > 1)
            k = j;
    }

    private void Step6()
    {
        j = k;
        if (b[k] == 'e')
        {
            int a = M();
            if (a > 1 || a == 1 && !Cvc(k - 1))
                k--;
        }

        if (b[k] == 'l' && Doublec(k) && M() > 1)
            k--;
    }

    /// <summary>
    /// Stem a word provided as a String. Returns the result as a String.
    /// </summary>
    public virtual string Stem(string s)
    {
        if (Stem(s.ToCharArray(), s.Length()))
            return ToString();
        else
            return s;
    }

    /// <summary>
    /// Stem a word contained in a char[]. Returns true if the stemming process resulted in a word
    /// different from the input. You can retrieve the result with getResultLength()/getResultBuffer()
    /// or toString().
    /// </summary>
    public virtual bool Stem(char[] word)
    {
        return Stem(word, word.Length);
    }

    /// <summary>
    /// Stem a word contained in a portion of a char[] array. Returns true if the stemming process
    /// resulted in a word different from the input. You can retrieve the result with
    /// getResultLength()/getResultBuffer() or toString().
    /// </summary>
    public virtual bool Stem(char[] wordBuffer, int offset, int wordLen)
    {
        Reset();
        if (b.Length < wordLen)
        {
            b = new char[ArrayUtil.Oversize(wordLen, sizeof(char))];
        }

        Array.Copy(wordBuffer, offset, b, 0, wordLen);
        i = wordLen;
        return Stem(0);
    }

    /// <summary>
    /// Stem a word contained in a leading portion of a char[] array. Returns true if the stemming
    /// process resulted in a word different from the input. You can retrieve the result with
    /// getResultLength()/getResultBuffer() or toString().
    /// </summary>
    public virtual bool Stem(char[] word, int wordLen)
    {
        return Stem(word, 0, wordLen);
    }

    /// <summary>
    /// Stem the word placed into the Stemmer buffer through calls to add(). Returns true if the
    /// stemming process resulted in a word different from the input. You can retrieve the result with
    /// getResultLength()/getResultBuffer() or toString().
    /// </summary>
    public virtual bool Stem()
    {
        return Stem(0);
    }

    public virtual bool Stem(int i0)
    {
        k = i - 1;
        k0 = i0;
        if (k > k0 + 1)
        {
            Step1();
            Step2();
            Step3();
            Step4();
            Step5();
            Step6();
        }

        // Also, a word is considered dirty if we lopped off letters
        // Thanks to Ifigenia Vairelles for pointing this out.
        if (i != k + 1)
            dirty = true;
        i = k + 1;
        return dirty;
    } /* Test program for demonstrating the Stemmer.  It reads a file and
   * stems each word, writing the result to standard out.
   * Usage: Stemmer file-name
  public static void main(String[] args) {
    PorterStemmer s = new PorterStemmer();

    for (int i = 0; i < args.length; i++) {
      try {
        InputStream in = new FileInputStream(args[i]);
        byte[] buffer = new byte[1024];
        int bufferLen, offset, ch;

        bufferLen = in.read(buffer);
        offset = 0;
        s.reset();

        while(true) {
          if (offset < bufferLen)
            ch = buffer[offset++];
          else {
            bufferLen = in.read(buffer);
            offset = 0;
            if (bufferLen < 0)
              ch = -1;
            else
              ch = buffer[offset++];
          }

          if (Character.isLetter((char) ch)) {
            s.add(Character.toLowerCase((char) ch));
          }
          else {
             s.stem();
             System.out.print(s.toString());
             s.reset();
             if (ch < 0)
               break;
             else {
               System.out.print((char) ch);
             }
           }
        }

        in.close();
      }
      catch (IOException e) {
        System.out.println("error reading " + args[i]);
      }
    }
  }*/
}