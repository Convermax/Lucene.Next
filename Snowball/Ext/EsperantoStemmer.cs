// Generated from esperanto.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class EsperantoStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("", -1, 14),
        new Among("-", 0, 13),
        new Among("cx", 0, 1),
        new Among("gx", 0, 2),
        new Among("hx", 0, 3),
        new Among("jx", 0, 4),
        new Among("q", 0, 12),
        new Among("sx", 0, 5),
        new Among("ux", 0, 6),
        new Among("w", 0, 12),
        new Among("x", 0, 12),
        new Among("y", 0, 12),
        new Among("\u00E1", 0, 7),
        new Among("\u00E9", 0, 8),
        new Among("\u00ED", 0, 9),
        new Among("\u00F3", 0, 10),
        new Among("\u00FA", 0, 11)
    };

    private static readonly Among[] a_1 =
    {
        new Among("as", -1, -1),
        new Among("i", -1, -1),
        new Among("is", 1, -1),
        new Among("os", -1, -1),
        new Among("u", -1, -1),
        new Among("us", 4, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ci", -1, -1),
        new Among("gi", -1, -1),
        new Among("hi", -1, -1),
        new Among("li", -1, -1),
        new Among("ili", 3, -1),
        new Among("\u015Dli", 3, -1),
        new Among("mi", -1, -1),
        new Among("ni", -1, -1),
        new Among("oni", 7, -1),
        new Among("ri", -1, -1),
        new Among("si", -1, -1),
        new Among("vi", -1, -1),
        new Among("ivi", 11, -1),
        new Among("\u011Di", -1, -1),
        new Among("\u015Di", -1, -1),
        new Among("i\u015Di", 14, -1),
        new Among("mal\u015Di", 14, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("amb", -1, -1),
        new Among("bald", -1, -1),
        new Among("malbald", 1, -1),
        new Among("morg", -1, -1),
        new Among("postmorg", 3, -1),
        new Among("adi", -1, -1),
        new Among("hodi", -1, -1),
        new Among("ank", -1, -1),
        new Among("\u0109irk", -1, -1),
        new Among("tut\u0109irk", 8, -1),
        new Among("presk", -1, -1),
        new Among("almen", -1, -1),
        new Among("apen", -1, -1),
        new Among("hier", -1, -1),
        new Among("anta\u016Dhier", 13, -1),
        new Among("malgr", -1, -1),
        new Among("ankor", -1, -1),
        new Among("kontr", -1, -1),
        new Among("anstat", -1, -1),
        new Among("kvaz", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("aliu", -1, -1),
        new Among("unu", -1, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("aha", -1, -1),
        new Among("haha", 0, -1),
        new Among("haleluja", -1, -1),
        new Among("hola", -1, -1),
        new Among("hosana", -1, -1),
        new Among("maltra", -1, -1),
        new Among("hura", -1, -1),
        new Among("\u0125a\u0125a", -1, -1),
        new Among("ekde", -1, -1),
        new Among("elde", -1, -1),
        new Among("disde", -1, -1),
        new Among("ehe", -1, -1),
        new Among("maltre", -1, -1),
        new Among("dirlididi", -1, -1),
        new Among("malpli", -1, -1),
        new Among("mal\u0109i", -1, -1),
        new Among("malkaj", -1, -1),
        new Among("amen", -1, -1),
        new Among("tamen", 17, -1),
        new Among("oho", -1, -1),
        new Among("maltro", -1, -1),
        new Among("minus", -1, -1),
        new Among("uhu", -1, -1),
        new Among("muu", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("tri", -1, -1),
        new Among("du", -1, -1),
        new Among("unu", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("dek", -1, -1),
        new Among("cent", -1, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("k", -1, -1),
        new Among("kelk", 0, -1),
        new Among("nen", -1, -1),
        new Among("t", -1, -1),
        new Among("mult", 3, -1),
        new Among("samt", 3, -1),
        new Among("\u0109", -1, -1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("a", -1, -1),
        new Among("e", -1, -1),
        new Among("i", -1, -1),
        new Among("j", -1, 1),
        new Among("aj", 3, -1),
        new Among("oj", 3, -1),
        new Among("n", -1, 1),
        new Among("an", 6, -1),
        new Among("en", 6, -1),
        new Among("jn", 6, 1),
        new Among("ajn", 9, -1),
        new Among("ojn", 9, -1),
        new Among("on", 6, -1),
        new Among("o", -1, -1),
        new Among("as", -1, -1),
        new Among("is", -1, -1),
        new Among("os", -1, -1),
        new Among("us", -1, -1),
        new Among("u", -1, -1)
    };

    private static readonly char[] g_vowel = { (char)17, (char)65, (char)16 };

    private static readonly char[] g_aou = { (char)1, (char)64, (char)16 };

    private static readonly char[] g_digit = { (char)255, (char)3 };

    public override bool Stem()
    {
        int among_var;
        bool B_foreign;
        int v_1 = cursor;
        B_foreign = false;
        while (true)
        {
            int v_2 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_0);
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("\u0109");
                        break;
                    case 2:
                        slice_from("\u011D");
                        break;
                    case 3:
                        slice_from("\u0125");
                        break;
                    case 4:
                        slice_from("\u0135");
                        break;
                    case 5:
                        slice_from("\u015D");
                        break;
                    case 6:
                        slice_from("\u016D");
                        break;
                    case 7:
                        slice_from("a");
                        B_foreign = true;
                        break;
                    case 8:
                        slice_from("e");
                        B_foreign = true;
                        break;
                    case 9:
                        slice_from("i");
                        B_foreign = true;
                        break;
                    case 10:
                        slice_from("o");
                        B_foreign = true;
                        break;
                    case 11:
                        slice_from("u");
                        B_foreign = true;
                        break;
                    case 12:
                        B_foreign = true;
                        break;
                    case 13:
                        B_foreign = false;
                        break;
                    case 14:
                        if (cursor >= limit)
                        {
                            goto lab0_0;
                        }
                        cursor++;
                        break;
                }
                continue;
            }
            lab0_0: ;
            cursor = v_2;
            break;
        }
        if (B_foreign)
        {
            return false;
        }
        cursor = v_1;
        int v_3 = cursor;
        {
            bra = cursor;
            if (!(eq_s("'")))
            {
                goto lab1_1;
            }
            ket = cursor;
            if (!(eq_s("st")))
            {
                goto lab1_1;
            }
            if (find_among(a_1) == 0)
            {
                goto lab1_1;
            }
            if (cursor < limit)
            {
                goto lab1_1;
            }
            slice_from("e");
        }
        lab1_1: ;
        cursor = v_3;
        limit_backward = cursor;
        cursor = limit;
        {
            int v_4 = limit - cursor;
            {
                ket = cursor;
                int v_5 = limit - cursor;
                {
                    if (!(eq_s_b("n")))
                    {
                        cursor = limit - v_5;
                        goto lab3_3;
                    }
                }
                lab3_3: ;
                bra = cursor;
                if (find_among_b(a_2) == 0)
                {
                    goto lab2_2;
                }
                {
                    {
                        if (cursor > limit_backward)
                        {
                            goto lab5_5;
                        }
                        goto lab4_4;
                    }
                    lab5_5: ;
                    if (!(eq_s_b("-")))
                    {
                        goto lab2_2;
                    }
                }
                lab4_4: ;
                slice_del();
                return false;
            }
            lab2_2: ;
            cursor = limit - v_4;
        }
        int v_6 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("'")))
            {
                goto lab6_6;
            }
            bra = cursor;
            {
                int v_7 = limit - cursor;
                {
                    if (!(eq_s_b("l")))
                    {
                        goto lab8_8;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab8_8;
                    }
                    slice_from("a");
                    goto lab7_7;
                }
                lab8_8: ;
                cursor = limit - v_7;
                {
                    if (!(eq_s_b("un")))
                    {
                        goto lab9_9;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab9_9;
                    }
                    slice_from("u");
                    goto lab7_7;
                }
                lab9_9: ;
                cursor = limit - v_7;
                {
                    if (find_among_b(a_3) == 0)
                    {
                        goto lab10_10;
                    }
                    {
                        {
                            if (cursor > limit_backward)
                            {
                                goto lab12_12;
                            }
                            goto lab11_11;
                        }
                        lab12_12: ;
                        if (!(eq_s_b("-")))
                        {
                            goto lab10_10;
                        }
                    }
                    lab11_11: ;
                    slice_from("a\u016D");
                    goto lab7_7;
                }
                lab10_10: ;
                cursor = limit - v_7;
                slice_from("o");
            }
            lab7_7: ;
        }
        lab6_6: ;
        cursor = limit - v_6;
        {
            int v_8 = limit - cursor;
            {
                ket = cursor;
                bra = cursor;
                int v_9 = limit - cursor;
                {
                    int v_10 = limit - cursor;
                    {
                        int v_11 = limit - cursor;
                        {
                            if (!(eq_s_b("n")))
                            {
                                cursor = limit - v_11;
                                goto lab16_16;
                            }
                        }
                        lab16_16: ;
                        bra = cursor;
                        if (!(eq_s_b("e")))
                        {
                            goto lab15_15;
                        }
                        goto lab14_14;
                    }
                    lab15_15: ;
                    cursor = limit - v_10;
                    int v_12 = limit - cursor;
                    {
                        if (!(eq_s_b("n")))
                        {
                            cursor = limit - v_12;
                            goto lab17_17;
                        }
                    }
                    lab17_17: ;
                    int v_13 = limit - cursor;
                    {
                        if (!(eq_s_b("j")))
                        {
                            cursor = limit - v_13;
                            goto lab18_18;
                        }
                    }
                    lab18_18: ;
                    bra = cursor;
                    if (!(in_grouping_b(g_aou, 97, 117)))
                    {
                        goto lab13_13;
                    }
                }
                lab14_14: ;
                if (!(eq_s_b("i")))
                {
                    goto lab13_13;
                }
                int v_14 = limit - cursor;
                {
                    if (find_among_b(a_8) == 0)
                    {
                        cursor = limit - v_14;
                        goto lab19_19;
                    }
                }
                lab19_19: ;
                {
                    {
                        if (cursor > limit_backward)
                        {
                            goto lab21_21;
                        }
                        goto lab20_20;
                    }
                    lab21_21: ;
                    if (!(eq_s_b("-")))
                    {
                        goto lab13_13;
                    }
                }
                lab20_20: ;
                cursor = limit - v_9;
                slice_del();
                return false;
            }
            lab13_13: ;
            cursor = limit - v_8;
        }
        {
            int v_15 = limit - cursor;
            {
                if (find_among_b(a_5) == 0)
                {
                    goto lab22_22;
                }
                {
                    {
                        if (cursor > limit_backward)
                        {
                            goto lab24_24;
                        }
                        goto lab23_23;
                    }
                    lab24_24: ;
                    if (!(eq_s_b("-")))
                    {
                        goto lab22_22;
                    }
                }
                lab23_23: ;
                return false;
            }
            lab22_22: ;
            cursor = limit - v_15;
        }
        {
            int v_16 = limit - cursor;
            {
                if (find_among_b(a_6) == 0)
                {
                    goto lab25_25;
                }
                if (find_among_b(a_7) == 0)
                {
                    goto lab25_25;
                }
                return false;
            }
            lab25_25: ;
            cursor = limit - v_16;
        }
        {
            int v_17 = limit - cursor;
            {
                ket = cursor;
                int v_18 = limit - cursor;
                {
                    if (!(eq_s_b("n")))
                    {
                        cursor = limit - v_18;
                        goto lab27_27;
                    }
                }
                lab27_27: ;
                int v_19 = limit - cursor;
                {
                    if (!(eq_s_b("j")))
                    {
                        cursor = limit - v_19;
                        goto lab28_28;
                    }
                }
                lab28_28: ;
                bra = cursor;
                if (find_among_b(a_4) == 0)
                {
                    goto lab26_26;
                }
                {
                    {
                        if (cursor > limit_backward)
                        {
                            goto lab30_30;
                        }
                        goto lab29_29;
                    }
                    lab30_30: ;
                    if (!(eq_s_b("-")))
                    {
                        goto lab26_26;
                    }
                }
                lab29_29: ;
                slice_del();
                return false;
            }
            lab26_26: ;
            cursor = limit - v_17;
        }
        int v_20 = limit - cursor;
        {
            int v_21 = limit - cursor;
            {
                for (int v_22 = 2; v_22 > 0; v_22--)
                {
                    if (!go_out_grouping_b(g_vowel, 97, 117))
                    {
                        goto lab32_32;
                    }
                    cursor--;
                }
                goto lab31_31;
            }
            lab32_32: ;
            cursor = limit - v_21;
            {
                while (true)
                {
                    {
                        if (!(eq_s_b("-")))
                        {
                            goto lab35_35;
                        }
                        goto golab34_34;
                    }
                    lab35_35: ;
                    if (cursor <= limit_backward)
                    {
                        goto lab33_33;
                    }
                    cursor--;
                }
                golab34_34: ;
                if (cursor <= limit_backward)
                {
                    goto lab33_33;
                }
                cursor--;
                goto lab31_31;
            }
            lab33_33: ;
            cursor = limit - v_21;
            if (!go_out_grouping_b(g_digit, 48, 57))
            {
                return false;
            }
            cursor--;
        }
        lab31_31: ;
        cursor = limit - v_20;
        ket = cursor;
        among_var = find_among_b(a_9);
        if (among_var == 0)
        {
            return false;
        }
        switch (among_var)
        {
            case 1:
                int v_23 = limit - cursor;
                {
                    {
                        if (!(eq_s_b("-")))
                        {
                            goto lab37_37;
                        }
                        goto lab36_36;
                    }
                    lab37_37: ;
                    if (!(in_grouping_b(g_digit, 48, 57)))
                    {
                        return false;
                    }
                }
                lab36_36: ;
                cursor = limit - v_23;
                break;
        }
        int v_24 = limit - cursor;
        {
            if (!(eq_s_b("-")))
            {
                cursor = limit - v_24;
                goto lab38_38;
            }
        }
        lab38_38: ;
        bra = cursor;
        slice_del();
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is EsperantoStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(EsperantoStemmer).FullName!.GetHashCode();
    }
}
