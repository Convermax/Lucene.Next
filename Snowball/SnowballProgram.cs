/*
Copyright (c) 2001, Dr Martin Porter
Copyright (c) 2004,2005, Richard Boulton
Copyright (c) 2013, Yoshiki Shibukawa
Copyright (c) 2006-2025, Olly Betts
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

  1. Redistributions of source code must retain the above copyright notice,
     this list of conditions and the following disclaimer.
  2. Redistributions in binary form must reproduce the above copyright notice,
     this list of conditions and the following disclaimer in the documentation
     and/or other materials provided with the distribution.
  3. Neither the name of the Snowball project nor the names of its contributors
     may be used to endorse or promote products derived from this software
     without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR
ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON
ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
*/

namespace Snowball;

/// <summary>
/// Base class for a snowball stemmer.
/// </summary>
public class SnowballProgram
{
    private static readonly bool AssertsEnabled = AppContext.TryGetSwitch("Lucene.Asserts", out bool enabled) && enabled;

    protected SnowballProgram()
    {
        cursor = 0;
        length = limit = 0;
        limit_backward = 0;
        bra = cursor;
        ket = limit;
    }

    /// <summary>
    /// Set the current string.
    /// </summary>
    public void SetCurrent(string value)
    {
        SetCurrent(value.ToCharArray(), value.Length);
    }

    /// <summary>
    /// Get the current string.
    /// </summary>
    public string GetCurrent()
    {
        return new string(current, 0, length);
    }

    /// <summary>
    /// Set the current string.
    /// </summary>
    /// <param name="text">character array containing input</param>
    /// <param name="length">valid length of text.</param>
    public void SetCurrent(char[] text, int length)
    {
        current = text;
        cursor = 0;
        this.length = limit = length;
        limit_backward = 0;
        bra = cursor;
        ket = limit;
    }

    /// <summary>
    /// Get the current buffer containing the stem.
    /// </summary>
    public char[] GetCurrentBuffer()
    {
        return current;
    }

    /// <summary>
    /// Get the valid length of the character array in <see cref="GetCurrentBuffer"/>.
    /// </summary>
    public int GetCurrentBufferLength()
    {
        return length;
    }

    protected char[] current = [];
    protected int cursor;
    protected int length;
    protected int limit;
    protected int limit_backward;
    protected int bra;
    protected int ket;

    public SnowballProgram(SnowballProgram other)
    {
        current = other.current;
        cursor = other.cursor;
        length = other.length;
        limit = other.limit;
        limit_backward = other.limit_backward;
        bra = other.bra;
        ket = other.ket;
    }

    protected void copy_from(SnowballProgram other)
    {
        current = other.current;
        cursor = other.cursor;
        length = other.length;
        limit = other.limit;
        limit_backward = other.limit_backward;
        bra = other.bra;
        ket = other.ket;
    }

    protected bool in_grouping(char[] s, int min, int max)
    {
        if (cursor >= limit)
            return false;
        int ch = current[cursor];
        if (ch > max || ch < min)
            return false;
        ch -= min;
        if ((s[ch >> 3] & (0X1 << (ch & 0X7))) == 0)
            return false;
        cursor++;
        return true;
    }

    protected bool go_in_grouping(char[] s, int min, int max)
    {
        while (cursor < limit)
        {
            int ch = current[cursor];
            if (ch > max || ch < min)
                return true;
            ch -= min;
            if ((s[ch >> 3] & (0X1 << (ch & 0X7))) == 0)
                return true;
            cursor++;
        }

        return false;
    }

    protected bool in_grouping_b(char[] s, int min, int max)
    {
        if (cursor <= limit_backward)
            return false;
        int ch = current[cursor - 1];
        if (ch > max || ch < min)
            return false;
        ch -= min;
        if ((s[ch >> 3] & (0X1 << (ch & 0X7))) == 0)
            return false;
        cursor--;
        return true;
    }

    protected bool go_in_grouping_b(char[] s, int min, int max)
    {
        while (cursor > limit_backward)
        {
            int ch = current[cursor - 1];
            if (ch > max || ch < min)
                return true;
            ch -= min;
            if ((s[ch >> 3] & (0X1 << (ch & 0X7))) == 0)
                return true;
            cursor--;
        }

        return false;
    }

    protected bool out_grouping(char[] s, int min, int max)
    {
        if (cursor >= limit)
            return false;
        int ch = current[cursor];
        if (ch > max || ch < min)
        {
            cursor++;
            return true;
        }

        ch -= min;
        if ((s[ch >> 3] & (0X1 << (ch & 0X7))) == 0)
        {
            cursor++;
            return true;
        }

        return false;
    }

    protected bool go_out_grouping(char[] s, int min, int max)
    {
        while (cursor < limit)
        {
            int ch = current[cursor];
            if (ch <= max && ch >= min)
            {
                ch -= min;
                if ((s[ch >> 3] & (0X1 << (ch & 0X7))) != 0)
                {
                    return true;
                }
            }

            cursor++;
        }

        return false;
    }

    protected bool out_grouping_b(char[] s, int min, int max)
    {
        if (cursor <= limit_backward)
            return false;
        int ch = current[cursor - 1];
        if (ch > max || ch < min)
        {
            cursor--;
            return true;
        }

        ch -= min;
        if ((s[ch >> 3] & (0X1 << (ch & 0X7))) == 0)
        {
            cursor--;
            return true;
        }

        return false;
    }

    protected bool go_out_grouping_b(char[] s, int min, int max)
    {
        while (cursor > limit_backward)
        {
            int ch = current[cursor - 1];
            if (ch <= max && ch >= min)
            {
                ch -= min;
                if ((s[ch >> 3] & (0X1 << (ch & 0X7))) != 0)
                {
                    return true;
                }
            }

            cursor--;
        }

        return false;
    }

    protected bool eq_s(ReadOnlySpan<char> s)
    {
        if (limit - cursor < s.Length)
            return false;
        int i;
        for (i = 0; i != s.Length; i++)
        {
            if (current[cursor + i] != s[i])
                return false;
        }

        cursor += s.Length;
        return true;
    }

    protected bool eq_s_b(ReadOnlySpan<char> s)
    {
        if (cursor - limit_backward < s.Length)
            return false;
        int i;
        for (i = 0; i != s.Length; i++)
        {
            if (current[cursor - s.Length + i] != s[i])
                return false;
        }

        cursor -= s.Length;
        return true;
    }

    protected int find_among(Among[] v)
    {
        int i = 0;
        int j = v.Length;

        int c = cursor;
        int l = limit;

        int common_i = 0;
        int common_j = 0;

        bool first_key_inspected = false;

        while (true)
        {
            int k = i + ((j - i) >> 1);
            int diff = 0;
            int common = common_i < common_j ? common_i : common_j;
            Among w = v[k];
            int i2;
            for (i2 = common; i2 < w.s.Length; i2++)
            {
                if (c + common == l)
                {
                    diff = -1;
                    break;
                }

                diff = current[c + common] - w.s[i2];
                if (diff != 0)
                    break;
                common++;
            }

            if (diff < 0)
            {
                j = k;
                common_j = common;
            }
            else
            {
                i = k;
                common_i = common;
            }

            if (j - i <= 1)
            {
                if (i > 0)
                    break;
                if (j == i)
                    break;

                if (first_key_inspected)
                    break;
                first_key_inspected = true;
            }
        }

        while (true)
        {
            Among w = v[i];
            if (common_i >= w.s.Length)
            {
                cursor = c + w.s.Length;
                if (w.method == null)
                    return w.result;
                if (w.method(this))
                {
                    cursor = c + w.s.Length;
                    return w.result;
                }
            }

            i = w.substring_i;
            if (i < 0)
                return 0;
        }
    }

    protected int find_among_b(Among[] v)
    {
        int i = 0;
        int j = v.Length;

        int c = cursor;
        int lb = limit_backward;

        int common_i = 0;
        int common_j = 0;

        bool first_key_inspected = false;

        while (true)
        {
            int k = i + ((j - i) >> 1);
            int diff = 0;
            int common = common_i < common_j ? common_i : common_j;
            Among w = v[k];
            int i2;
            for (i2 = w.s.Length - 1 - common; i2 >= 0; i2--)
            {
                if (c - common == lb)
                {
                    diff = -1;
                    break;
                }

                diff = current[c - 1 - common] - w.s[i2];
                if (diff != 0)
                    break;
                common++;
            }

            if (diff < 0)
            {
                j = k;
                common_j = common;
            }
            else
            {
                i = k;
                common_i = common;
            }

            if (j - i <= 1)
            {
                if (i > 0)
                    break;
                if (j == i)
                    break;
                if (first_key_inspected)
                    break;
                first_key_inspected = true;
            }
        }

        while (true)
        {
            Among w = v[i];
            if (common_i >= w.s.Length)
            {
                cursor = c - w.s.Length;
                if (w.method == null)
                    return w.result;
                if (w.method(this))
                {
                    cursor = c - w.s.Length;
                    return w.result;
                }
            }

            i = w.substring_i;
            if (i < 0)
                return 0;
        }
    }

    protected int replace_s(int c_bra, int c_ket, ReadOnlySpan<char> s)
    {
        int adjustment = s.Length - (c_ket - c_bra);
        int newLength = length + adjustment;
        if (newLength > current.Length)
        {
            Array.Resize(ref current, newLength);
        }

        if (adjustment != 0 && c_ket < length)
        {
            Array.Copy(current, c_ket, current, c_bra + s.Length, length - c_ket);
        }

        s.CopyTo(current.AsSpan(c_bra));

        length += adjustment;
        limit += adjustment;
        if (cursor >= c_ket)
            cursor += adjustment;
        else if (cursor > c_bra)
            cursor = c_bra;
        return adjustment;
    }

    protected void slice_check()
    {
        if (AssertsEnabled && !(bra >= 0))
            throw new InvalidOperationException("bra=" + bra);
        if (AssertsEnabled && !(bra <= ket))
            throw new InvalidOperationException("bra=" + bra + ",ket=" + ket);
        if (AssertsEnabled && !(limit <= length))
            throw new InvalidOperationException("limit=" + limit + ",length=" + length);
        if (AssertsEnabled && !(ket <= limit))
            throw new InvalidOperationException("ket=" + ket + ",limit=" + limit);
    }

    protected void slice_from(ReadOnlySpan<char> s)
    {
        slice_check();
        replace_s(bra, ket, s);
        ket = bra + s.Length;
    }

    protected void slice_del()
    {
        slice_from("");
    }

    protected void insert(int c_bra, int c_ket, ReadOnlySpan<char> s)
    {
        int adjustment = replace_s(c_bra, c_ket, s);
        if (c_bra <= bra)
            bra += adjustment;
        if (c_bra <= ket)
            ket += adjustment;
    }
}
