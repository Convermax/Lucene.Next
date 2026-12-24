// Generated from czech.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class CzechStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("c", -1, 1),
        new Among("nc", 0, -1),
        new Among("\u00EDnc", 1, 2),
        new Among("avc", 0, -1),
        new Among("ovc", 0, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("c", -1, 1),
        new Among("nc", 0, -1),
        new Among("\u00EDnc", 1, 2),
        new Among("avc", 0, -1),
        new Among("ovc", 0, -1),
        new Among("\u010Dt", -1, 3),
        new Among("\u0161t", -1, 4),
        new Among("de\u0161t", 6, -1),
        new Among("le\u0161t", 6, -1),
        new Among("i\u0161t", 6, -1),
        new Among("pou\u0161t", 6, -1),
        new Among("\u00E1\u0161t", 6, -1),
        new Among("\u00ED\u0161t", 6, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("in", -1, 1),
        new Among("ov", -1, -1),
        new Among("\u016Fv", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("", -1, 2),
        new Among("l", 0, 1),
        new Among("tl", 1, 2),
        new Among("s", 0, 1),
        new Among("es", 3, 2),
        new Among("\u010D", 0, 1),
        new Among("e\u010D", 5, 2),
        new Among("\u0159", 0, 1),
        new Among("\u017E", 0, 1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("obl", -1, -1),
        new Among("sn", -1, -1),
        new Among("dot", -1, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("uc", -1, -1),
        new Among("h", -1, -1),
        new Among("ok", -1, -1),
        new Among("kar", -1, -1),
        new Among("\u010D", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("a", -1, 1),
        new Among("ama", 0, 1),
        new Among("ata", 0, 1),
        new Among("eb", -1, 4),
        new Among("ec", -1, 5),
        new Among("e", -1, 2),
        new Among("ete", 5, 3),
        new Among("\u011Bte", 5, 1),
        new Among("ech", -1, 2),
        new Among("atech", 8, 1),
        new Among("\u00E1ch", -1, 1),
        new Among("\u00EDch", -1, 12),
        new Among("\u00FDch", -1, 1),
        new Among("i", -1, 12),
        new Among("mi", 13, 1),
        new Among("ami", 14, 1),
        new Among("emi", 14, 2),
        new Among("\u00EDmi", 14, 12),
        new Among("\u00FDmi", 14, 1),
        new Among("\u011Bmi", 14, 1),
        new Among("\u0165mi", 14, 11),
        new Among("eti", 13, 3),
        new Among("\u011Bti", 13, 1),
        new Among("ovi", 13, 1),
        new Among("ek", -1, 6),
        new Among("\u011Bk", -1, 7),
        new Among("em", -1, 2),
        new Among("etem", 26, 3),
        new Among("\u011Btem", 26, 1),
        new Among("\u00E1m", -1, 1),
        new Among("\u00E9m", -1, 1),
        new Among("\u00EDm", -1, 12),
        new Among("\u00FDm", -1, 1),
        new Among("\u011Bm", -1, 1),
        new Among("\u016Fm", -1, 1),
        new Among("at\u016Fm", 34, 1),
        new Among("o", -1, 1),
        new Among("\u00E9ho", 36, 1),
        new Among("\u00EDho", 36, 12),
        new Among("us", -1, 1),
        new Among("at", -1, 1),
        new Among("et", -1, 9),
        new Among("u", -1, 1),
        new Among("\u00E9mu", 42, 1),
        new Among("\u00EDmu", 42, 12),
        new Among("ou", 42, 1),
        new Among("ev", -1, 10),
        new Among("y", -1, 1),
        new Among("aty", 47, 1),
        new Among("\u00E1", -1, 1),
        new Among("\u00E9", -1, 1),
        new Among("ov\u00E9", 50, 1),
        new Among("\u00ED", -1, 12),
        new Among("\u00FD", -1, 1),
        new Among("\u011B", -1, 1),
        new Among("e\u0148", -1, 8),
        new Among("\u0165", -1, 11),
        new Among("\u016F", -1, 1)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)1, (char)17, (char)4, (char)18, (char)0, (char)0, (char)0, (char)4,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)64
    };

    private static readonly char[] g_v_or_syllabic_c =
    {
        (char)17, (char)73, (char)18, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)1, (char)17, (char)4, (char)18, (char)0, (char)0, (char)0, (char)4,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)64
    };

    private static readonly char[] g_ev_ending = { (char)73, (char)20, (char)4 };

    private static readonly char[] g_env_ending =
    {
        (char)71, (char)66, (char)23, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)128, (char)0, (char)0, (char)0, (char)16
    };

    private bool r_palatalise_e()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_0);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                slice_from("k");
                break;
            case 2:
                slice_from("\u00EDnk");
                break;
        }
        return true;
    }

    private bool r_palatalise_i()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_1);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                slice_from("k");
                break;
            case 2:
                slice_from("\u00EDnk");
                break;
            case 3:
                slice_from("ck");
                break;
            case 4:
                slice_from("sk");
                break;
        }
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        int I_x;
        int I_p1;
        int v_1 = cursor;
        {
            int c = cursor + 3;
            if (c > limit)
            {
                return false;
            }
            cursor = c;
        }
        I_x = cursor;
        cursor = v_1;
        I_p1 = limit;
        int v_2 = cursor;
        {
            {
                {
                    if (!(in_grouping(g_v, 97, 367)))
                    {
                        goto lab2_2;
                    }
                    goto lab1_1;
                }
                lab2_2: ;
                if (cursor >= limit)
                {
                    goto lab0_0;
                }
                cursor++;
                if (!go_out_grouping(g_v_or_syllabic_c, 97, 367))
                {
                    goto lab0_0;
                }
                cursor++;
            }
            lab1_1: ;
            if (!go_in_grouping(g_v, 97, 367))
            {
                goto lab0_0;
            }
            cursor++;
            I_p1 = cursor;
            {
                if (I_p1 >= I_x)
                {
                    goto lab3_3;
                }
                I_p1 = I_x;
            }
            lab3_3: ;
        }
        lab0_0: ;
        cursor = v_2;
        limit_backward = cursor;
        cursor = limit;
        int v_3 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab4_4;
            }
            int v_4 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_6);
            if (among_var == 0)
            {
                limit_backward = v_4;
                goto lab4_4;
            }
            bra = cursor;
            limit_backward = v_4;
            switch (among_var)
            {
                case 1:
                    slice_del();
                    break;
                case 2:
                    slice_del();
                    int v_5 = limit - cursor;
                    {
                        if (!r_palatalise_e())
                        {
                            cursor = limit - v_5;
                            goto lab5_5;
                        }
                    }
                    lab5_5: ;
                    break;
                case 3:
                    among_var = find_among_b(a_3);
                    switch (among_var)
                    {
                        case 1:
                            slice_del();
                            break;
                        case 2:
                            slice_from("et");
                            break;
                    }
                    break;
                case 4:
                    int v_6 = limit - cursor;
                    if (!(out_grouping_b(g_v, 97, 367)))
                    {
                        goto lab4_4;
                    }
                    cursor = limit - v_6;
                    {
                        if (!(eq_s_b("t\u0159")))
                        {
                            goto lab6_6;
                        }
                        goto lab4_4;
                    }
                    lab6_6: ;
                    slice_from("b");
                    break;
                case 5:
                    int v_7 = limit - cursor;
                    if (!(out_grouping_b(g_v, 97, 367)))
                    {
                        goto lab4_4;
                    }
                    cursor = limit - v_7;
                    slice_del();
                    insert(cursor, cursor, "c");
                    int v_8 = limit - cursor;
                    {
                        if (!r_palatalise_e())
                        {
                            cursor = limit - v_8;
                            goto lab7_7;
                        }
                    }
                    lab7_7: ;
                    break;
                case 6:
                    int v_9 = limit - cursor;
                    if (!(out_grouping_b(g_v, 97, 367)))
                    {
                        goto lab4_4;
                    }
                    cursor = limit - v_9;
                    {
                        int v_10 = limit - cursor;
                        {
                            if (find_among_b(a_4) == 0)
                            {
                                goto lab8_8;
                            }
                            goto lab4_4;
                        }
                        lab8_8: ;
                        cursor = limit - v_10;
                    }
                    slice_from("k");
                    break;
                case 7:
                    if (!(eq_s_b("n")))
                    {
                        goto lab4_4;
                    }
                    bra = cursor;
                    slice_from("\u0148k");
                    break;
                case 8:
                    int v_11 = limit - cursor;
                    if (!(in_grouping_b(g_env_ending, 98, 382)))
                    {
                        goto lab4_4;
                    }
                    cursor = limit - v_11;
                    slice_from("n");
                    break;
                case 9:
                    if (find_among_b(a_5) == 0)
                    {
                        goto lab4_4;
                    }
                    slice_from("t");
                    break;
                case 10:
                    if (!(in_grouping_b(g_ev_ending, 104, 122)))
                    {
                        goto lab4_4;
                    }
                    slice_from("v");
                    break;
                case 11:
                    slice_from("t");
                    break;
                case 12:
                    slice_del();
                    int v_12 = limit - cursor;
                    {
                        if (!r_palatalise_i())
                        {
                            cursor = limit - v_12;
                            goto lab9_9;
                        }
                    }
                    lab9_9: ;
                    break;
            }
        }
        lab4_4: ;
        cursor = limit - v_3;
        int v_13 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_2);
            if (among_var == 0)
            {
                goto lab10_10;
            }
            bra = cursor;
            if (I_p1 > cursor)
            {
                goto lab10_10;
            }
            slice_del();
            switch (among_var)
            {
                case 1:
                    int v_14 = limit - cursor;
                    {
                        if (!r_palatalise_i())
                        {
                            cursor = limit - v_14;
                            goto lab11_11;
                        }
                    }
                    lab11_11: ;
                    break;
            }
        }
        lab10_10: ;
        cursor = limit - v_13;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is CzechStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(CzechStemmer).FullName!.GetHashCode();
    }
}
