// Generated from dutch.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class DutchStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("a", -1, 1),
        new Among("e", -1, 2),
        new Among("o", -1, 1),
        new Among("u", -1, 1),
        new Among("\u00E0", -1, 1),
        new Among("\u00E1", -1, 1),
        new Among("\u00E2", -1, 1),
        new Among("\u00E4", -1, 1),
        new Among("\u00E8", -1, 2),
        new Among("\u00E9", -1, 2),
        new Among("\u00EA", -1, 2),
        new Among("e\u00EB", -1, 3),
        new Among("i\u00EB", -1, 4),
        new Among("\u00F2", -1, 1),
        new Among("\u00F3", -1, 1),
        new Among("\u00F4", -1, 1),
        new Among("\u00F6", -1, 1),
        new Among("\u00F9", -1, 1),
        new Among("\u00FA", -1, 1),
        new Among("\u00FB", -1, 1),
        new Among("\u00FC", -1, 1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("nde", -1, 8),
        new Among("en", -1, 7),
        new Among("s", -1, 2),
        new Among("'s", 2, 1),
        new Among("es", 2, 4),
        new Among("ies", 4, 3),
        new Among("aus", 2, 6),
        new Among("\u00E9s", 2, 5)
    };

    private static readonly Among[] a_2 =
    {
        new Among("de", -1, 5),
        new Among("ge", -1, 2),
        new Among("ische", -1, 4),
        new Among("je", -1, 1),
        new Among("lijke", -1, 3),
        new Among("le", -1, 9),
        new Among("ene", -1, 10),
        new Among("re", -1, 8),
        new Among("se", -1, 7),
        new Among("te", -1, 6),
        new Among("ieve", -1, 11)
    };

    private static readonly Among[] a_3 =
    {
        new Among("heid", -1, 3),
        new Among("fie", -1, 7),
        new Among("gie", -1, 8),
        new Among("atie", -1, 1),
        new Among("isme", -1, 5),
        new Among("ing", -1, 5),
        new Among("arij", -1, 6),
        new Among("erij", -1, 5),
        new Among("sel", -1, 3),
        new Among("rder", -1, 4),
        new Among("ster", -1, 3),
        new Among("iteit", -1, 2),
        new Among("dst", -1, 10),
        new Among("tst", -1, 9)
    };

    private static readonly Among[] a_4 =
    {
        new Among("end", -1, 9),
        new Among("atief", -1, 2),
        new Among("erig", -1, 9),
        new Among("achtig", -1, 3),
        new Among("ioneel", -1, 1),
        new Among("baar", -1, 3),
        new Among("laar", -1, 5),
        new Among("naar", -1, 4),
        new Among("raar", -1, 6),
        new Among("eriger", -1, 9),
        new Among("achtiger", -1, 3),
        new Among("lijker", -1, 8),
        new Among("tant", -1, 7),
        new Among("erigst", -1, 9),
        new Among("achtigst", -1, 3),
        new Among("lijkst", -1, 8)
    };

    private static readonly Among[] a_5 =
    {
        new Among("ig", -1, -1),
        new Among("iger", -1, -1),
        new Among("igst", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("ft", -1, 2),
        new Among("kt", -1, 1),
        new Among("pt", -1, 3)
    };

    private static readonly Among[] a_7 =
    {
        new Among("bb", -1, 1),
        new Among("cc", -1, 2),
        new Among("dd", -1, 3),
        new Among("ff", -1, 4),
        new Among("gg", -1, 5),
        new Among("hh", -1, 6),
        new Among("jj", -1, 7),
        new Among("kk", -1, 8),
        new Among("ll", -1, 9),
        new Among("mm", -1, 10),
        new Among("nn", -1, 11),
        new Among("pp", -1, 12),
        new Among("qq", -1, 13),
        new Among("rr", -1, 14),
        new Among("ss", -1, 15),
        new Among("tt", -1, 16),
        new Among("v", -1, 4),
        new Among("vv", 16, 17),
        new Among("ww", -1, 18),
        new Among("xx", -1, 19),
        new Among("z", -1, 15),
        new Among("zz", 20, 20)
    };

    private static readonly Among[] a_8 =
    {
        new Among("d", -1, 1),
        new Among("t", -1, 2)
    };

    private static readonly Among[] a_9 =
    {
        new Among("", -1, -1),
        new Among("eft", 0, 1),
        new Among("vaa", 0, 1),
        new Among("val", 0, 1),
        new Among("vali", 3, -1),
        new Among("vare", 0, 1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("\u00EB", -1, 1),
        new Among("\u00EF", -1, 2)
    };

    private static readonly Among[] a_11 =
    {
        new Among("\u00EB", -1, 1),
        new Among("\u00EF", -1, 2)
    };

    private static readonly char[] g_E =
    {
        (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)120
    };

    private static readonly char[] g_AIOU =
    {
        (char)1, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)128, (char)11, (char)120, (char)46, (char)15
    };

    private static readonly char[] g_AEIOU =
    {
        (char)17, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)128, (char)139, (char)127, (char)46, (char)15
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)128, (char)139, (char)127, (char)46, (char)15
    };

    private static readonly char[] g_v_WX =
    {
        (char)17, (char)65, (char)208, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)128, (char)139, (char)127, (char)46, (char)15
    };
    private int I_p2;
    private int I_p1;
    private char[] S_ch = new char[8];
    private int LS_ch = 0;

    private bool r_V()
    {
        int v_1 = limit - cursor;
        {
            {
                if (!(in_grouping_b(g_v, 97, 252)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("ij")))
            {
                return false;
            }
        }
        lab0_0: ;
        cursor = limit - v_1;
        return true;
    }

    private bool r_C()
    {
        int v_1 = limit - cursor;
        {
            if (!(eq_s_b("ij")))
            {
                goto lab0_0;
            }
            return false;
        }
        lab0_0: ;
        if (!(out_grouping_b(g_v, 97, 252)))
        {
            return false;
        }
        cursor = limit - v_1;
        return true;
    }

    private bool r_lengthen_V()
    {
        int among_var;
        int v_1 = limit - cursor;
        {
            if (!(out_grouping_b(g_v_WX, 97, 252)))
            {
                goto lab0_0;
            }
            ket = cursor;
            among_var = find_among_b(a_0);
            if (among_var == 0)
            {
                goto lab0_0;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    int v_2 = limit - cursor;
                    {
                        {
                            if (!(out_grouping_b(g_AEIOU, 97, 252)))
                            {
                                goto lab2_2;
                            }
                            goto lab1_1;
                        }
                        lab2_2: ;
                        if (cursor > limit_backward)
                        {
                            goto lab0_0;
                        }
                    }
                    lab1_1: ;
                    cursor = limit - v_2;
                    slice_check();
                    if (S_ch.Length < ket - bra)
                    {
                        S_ch = current[bra..ket];
                    }
                    else
                    {
                        Array.Copy(current, bra, S_ch, 0, ket - bra);
                    }
                    LS_ch = ket - bra;
                    {
                        int c = cursor;
                        insert(cursor, cursor, new ReadOnlySpan<char>(S_ch, 0, LS_ch));
                        cursor = c;
                    }
                    break;
                case 2:
                    int v_3 = limit - cursor;
                    {
                        {
                            if (!(out_grouping_b(g_AEIOU, 97, 252)))
                            {
                                goto lab4_4;
                            }
                            goto lab3_3;
                        }
                        lab4_4: ;
                        if (cursor > limit_backward)
                        {
                            goto lab0_0;
                        }
                    }
                    lab3_3: ;
                    {
                        int v_4 = limit - cursor;
                        {
                            {
                                {
                                    if (!(in_grouping_b(g_AIOU, 97, 252)))
                                    {
                                        goto lab7_7;
                                    }
                                    goto lab6_6;
                                }
                                lab7_7: ;
                                if (!(in_grouping_b(g_E, 101, 235)))
                                {
                                    goto lab5_5;
                                }
                                if (cursor > limit_backward)
                                {
                                    goto lab5_5;
                                }
                            }
                            lab6_6: ;
                            goto lab0_0;
                        }
                        lab5_5: ;
                        cursor = limit - v_4;
                    }
                    {
                        int v_5 = limit - cursor;
                        {
                            if (cursor <= limit_backward)
                            {
                                goto lab8_8;
                            }
                            cursor--;
                            if (!(in_grouping_b(g_AIOU, 97, 252)))
                            {
                                goto lab8_8;
                            }
                            if (!(out_grouping_b(g_AEIOU, 97, 252)))
                            {
                                goto lab8_8;
                            }
                            goto lab0_0;
                        }
                        lab8_8: ;
                        cursor = limit - v_5;
                    }
                    cursor = limit - v_3;
                    slice_check();
                    if (S_ch.Length < ket - bra)
                    {
                        S_ch = current[bra..ket];
                    }
                    else
                    {
                        Array.Copy(current, bra, S_ch, 0, ket - bra);
                    }
                    LS_ch = ket - bra;
                    {
                        int c = cursor;
                        insert(cursor, cursor, new ReadOnlySpan<char>(S_ch, 0, LS_ch));
                        cursor = c;
                    }
                    break;
                case 3:
                    slice_from("e\u00EBe");
                    break;
                case 4:
                    slice_from("iee");
                    break;
            }
        }
        lab0_0: ;
        cursor = limit - v_1;
        return true;
    }

    private bool r_Step_1c()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_8);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        if (I_p1 > cursor)
        {
            return false;
        }
        if (!r_C())
        {
            return false;
        }
        switch (among_var)
        {
            case 1:
                {
                    int v_1 = limit - cursor;
                    {
                        if (!(eq_s_b("n")))
                        {
                            goto lab0_0;
                        }
                        if (I_p1 > cursor)
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_1;
                }
                {
                    int v_2 = limit - cursor;
                    {
                        if (!(eq_s_b("in")))
                        {
                            goto lab2_2;
                        }
                        if (cursor > limit_backward)
                        {
                            goto lab2_2;
                        }
                        slice_from("n");
                        goto lab1_1;
                    }
                    lab2_2: ;
                    cursor = limit - v_2;
                    slice_del();
                }
                lab1_1: ;
                break;
            case 2:
                {
                    int v_3 = limit - cursor;
                    {
                        if (!(eq_s_b("h")))
                        {
                            goto lab3_3;
                        }
                        if (I_p1 > cursor)
                        {
                            goto lab3_3;
                        }
                        return false;
                    }
                    lab3_3: ;
                    cursor = limit - v_3;
                }
                {
                    int v_4 = limit - cursor;
                    {
                        if (!(eq_s_b("en")))
                        {
                            goto lab4_4;
                        }
                        if (cursor > limit_backward)
                        {
                            goto lab4_4;
                        }
                        return false;
                    }
                    lab4_4: ;
                    cursor = limit - v_4;
                }
                slice_del();
                break;
        }
        return true;
    }

    private bool r_measure()
    {
        I_p1 = limit;
        I_p2 = limit;
        int v_1 = cursor;
        {
            while (true)
            {
                {
                    if (!(out_grouping(g_v, 97, 252)))
                    {
                        goto lab1_1;
                    }
                    continue;
                }
                lab1_1: ;
                break;
            }
            {
                int v_2 = 1;
                while (true)
                {
                    int v_3 = cursor;
                    {
                        {
                            {
                                if (!(eq_s("ij")))
                                {
                                    goto lab4_4;
                                }
                                goto lab3_3;
                            }
                            lab4_4: ;
                            if (!(in_grouping(g_v, 97, 252)))
                            {
                                goto lab2_2;
                            }
                        }
                        lab3_3: ;
                        v_2--;
                        continue;
                    }
                    lab2_2: ;
                    cursor = v_3;
                    break;
                }
                if (v_2 > 0)
                {
                    goto lab0_0;
                }
            }
            if (!(out_grouping(g_v, 97, 252)))
            {
                goto lab0_0;
            }
            I_p1 = cursor;
            while (true)
            {
                {
                    if (!(out_grouping(g_v, 97, 252)))
                    {
                        goto lab5_5;
                    }
                    continue;
                }
                lab5_5: ;
                break;
            }
            {
                int v_4 = 1;
                while (true)
                {
                    int v_5 = cursor;
                    {
                        {
                            {
                                if (!(eq_s("ij")))
                                {
                                    goto lab8_8;
                                }
                                goto lab7_7;
                            }
                            lab8_8: ;
                            if (!(in_grouping(g_v, 97, 252)))
                            {
                                goto lab6_6;
                            }
                        }
                        lab7_7: ;
                        v_4--;
                        continue;
                    }
                    lab6_6: ;
                    cursor = v_5;
                    break;
                }
                if (v_4 > 0)
                {
                    goto lab0_0;
                }
            }
            if (!(out_grouping(g_v, 97, 252)))
            {
                goto lab0_0;
            }
            I_p2 = cursor;
        }
        lab0_0: ;
        cursor = v_1;
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_GE_removed;
        bool B_stemmed;
        B_stemmed = false;
        r_measure();
        limit_backward = cursor;
        cursor = limit;
        int v_1 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_1);
            if (among_var == 0)
            {
                goto lab0_0;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_del();
                    break;
                case 2:
                    if (I_p1 > cursor)
                    {
                        goto lab0_0;
                    }
                    {
                        int v_2 = limit - cursor;
                        {
                            if (!(eq_s_b("t")))
                            {
                                goto lab1_1;
                            }
                            if (I_p1 > cursor)
                            {
                                goto lab1_1;
                            }
                            goto lab0_0;
                        }
                        lab1_1: ;
                        cursor = limit - v_2;
                    }
                    if (!r_C())
                    {
                        goto lab0_0;
                    }
                    slice_del();
                    break;
                case 3:
                    if (I_p1 > cursor)
                    {
                        goto lab0_0;
                    }
                    slice_from("ie");
                    break;
                case 4:
                    {
                        int v_3 = limit - cursor;
                        {
                            int v_4 = limit - cursor;
                            if (!(eq_s_b("ar")))
                            {
                                goto lab3_3;
                            }
                            if (I_p1 > cursor)
                            {
                                goto lab3_3;
                            }
                            if (!r_C())
                            {
                                goto lab3_3;
                            }
                            cursor = limit - v_4;
                            slice_del();
                            r_lengthen_V();
                            goto lab2_2;
                        }
                        lab3_3: ;
                        cursor = limit - v_3;
                        {
                            int v_5 = limit - cursor;
                            if (!(eq_s_b("er")))
                            {
                                goto lab4_4;
                            }
                            if (I_p1 > cursor)
                            {
                                goto lab4_4;
                            }
                            if (!r_C())
                            {
                                goto lab4_4;
                            }
                            cursor = limit - v_5;
                            slice_del();
                            goto lab2_2;
                        }
                        lab4_4: ;
                        cursor = limit - v_3;
                        if (I_p1 > cursor)
                        {
                            goto lab0_0;
                        }
                        if (!r_C())
                        {
                            goto lab0_0;
                        }
                        slice_from("e");
                    }
                    lab2_2: ;
                    break;
                case 5:
                    if (I_p1 > cursor)
                    {
                        goto lab0_0;
                    }
                    slice_from("\u00E9");
                    break;
                case 6:
                    if (I_p1 > cursor)
                    {
                        goto lab0_0;
                    }
                    if (!r_V())
                    {
                        goto lab0_0;
                    }
                    slice_from("au");
                    break;
                case 7:
                    {
                        int v_6 = limit - cursor;
                        {
                            if (!(eq_s_b("hed")))
                            {
                                goto lab6_6;
                            }
                            if (I_p1 > cursor)
                            {
                                goto lab6_6;
                            }
                            bra = cursor;
                            slice_from("heid");
                            goto lab5_5;
                        }
                        lab6_6: ;
                        cursor = limit - v_6;
                        {
                            if (!(eq_s_b("nd")))
                            {
                                goto lab7_7;
                            }
                            slice_del();
                            goto lab5_5;
                        }
                        lab7_7: ;
                        cursor = limit - v_6;
                        {
                            if (!(eq_s_b("d")))
                            {
                                goto lab8_8;
                            }
                            if (I_p1 > cursor)
                            {
                                goto lab8_8;
                            }
                            if (!r_C())
                            {
                                goto lab8_8;
                            }
                            bra = cursor;
                            slice_del();
                            goto lab5_5;
                        }
                        lab8_8: ;
                        cursor = limit - v_6;
                        {
                            {
                                {
                                    if (!(eq_s_b("i")))
                                    {
                                        goto lab11_11;
                                    }
                                    goto lab10_10;
                                }
                                lab11_11: ;
                                if (!(eq_s_b("j")))
                                {
                                    goto lab9_9;
                                }
                            }
                            lab10_10: ;
                            if (!r_V())
                            {
                                goto lab9_9;
                            }
                            slice_del();
                            goto lab5_5;
                        }
                        lab9_9: ;
                        cursor = limit - v_6;
                        if (I_p1 > cursor)
                        {
                            goto lab0_0;
                        }
                        if (!r_C())
                        {
                            goto lab0_0;
                        }
                        slice_del();
                        r_lengthen_V();
                    }
                    lab5_5: ;
                    break;
                case 8:
                    slice_from("nd");
                    break;
            }
            B_stemmed = true;
        }
        lab0_0: ;
        cursor = limit - v_1;
        int v_7 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_2);
            if (among_var == 0)
            {
                goto lab12_12;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    {
                        int v_8 = limit - cursor;
                        {
                            if (!(eq_s_b("'t")))
                            {
                                goto lab14_14;
                            }
                            bra = cursor;
                            slice_del();
                            goto lab13_13;
                        }
                        lab14_14: ;
                        cursor = limit - v_8;
                        {
                            if (!(eq_s_b("et")))
                            {
                                goto lab15_15;
                            }
                            bra = cursor;
                            if (I_p1 > cursor)
                            {
                                goto lab15_15;
                            }
                            if (!r_C())
                            {
                                goto lab15_15;
                            }
                            slice_del();
                            goto lab13_13;
                        }
                        lab15_15: ;
                        cursor = limit - v_8;
                        {
                            if (!(eq_s_b("rnt")))
                            {
                                goto lab16_16;
                            }
                            bra = cursor;
                            slice_from("rn");
                            goto lab13_13;
                        }
                        lab16_16: ;
                        cursor = limit - v_8;
                        {
                            if (!(eq_s_b("t")))
                            {
                                goto lab17_17;
                            }
                            bra = cursor;
                            if (I_p1 > cursor)
                            {
                                goto lab17_17;
                            }
                            int v_9 = limit - cursor;
                            if (cursor <= limit_backward)
                            {
                                goto lab17_17;
                            }
                            cursor--;
                            {
                                {
                                    if (!(in_grouping_b(g_v, 97, 252)))
                                    {
                                        goto lab19_19;
                                    }
                                    goto lab18_18;
                                }
                                lab19_19: ;
                                if (!(eq_s_b("ij")))
                                {
                                    goto lab17_17;
                                }
                            }
                            lab18_18: ;
                            cursor = limit - v_9;
                            slice_del();
                            goto lab13_13;
                        }
                        lab17_17: ;
                        cursor = limit - v_8;
                        {
                            if (!(eq_s_b("ink")))
                            {
                                goto lab20_20;
                            }
                            bra = cursor;
                            slice_from("ing");
                            goto lab13_13;
                        }
                        lab20_20: ;
                        cursor = limit - v_8;
                        {
                            if (!(eq_s_b("mp")))
                            {
                                goto lab21_21;
                            }
                            bra = cursor;
                            slice_from("m");
                            goto lab13_13;
                        }
                        lab21_21: ;
                        cursor = limit - v_8;
                        {
                            if (!(eq_s_b("'")))
                            {
                                goto lab22_22;
                            }
                            bra = cursor;
                            if (I_p1 > cursor)
                            {
                                goto lab22_22;
                            }
                            slice_del();
                            goto lab13_13;
                        }
                        lab22_22: ;
                        cursor = limit - v_8;
                        bra = cursor;
                        if (I_p1 > cursor)
                        {
                            goto lab12_12;
                        }
                        if (!r_C())
                        {
                            goto lab12_12;
                        }
                        slice_del();
                    }
                    lab13_13: ;
                    break;
                case 2:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_from("g");
                    break;
                case 3:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_from("lijk");
                    break;
                case 4:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_from("isch");
                    break;
                case 5:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    if (!r_C())
                    {
                        goto lab12_12;
                    }
                    slice_del();
                    break;
                case 6:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_from("t");
                    break;
                case 7:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_from("s");
                    break;
                case 8:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_from("r");
                    break;
                case 9:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    slice_del();
                    insert(cursor, cursor, "l");
                    r_lengthen_V();
                    break;
                case 10:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    if (!r_C())
                    {
                        goto lab12_12;
                    }
                    slice_del();
                    insert(cursor, cursor, "en");
                    r_lengthen_V();
                    break;
                case 11:
                    if (I_p1 > cursor)
                    {
                        goto lab12_12;
                    }
                    if (!r_C())
                    {
                        goto lab12_12;
                    }
                    slice_from("ief");
                    break;
            }
            B_stemmed = true;
        }
        lab12_12: ;
        cursor = limit - v_7;
        int v_10 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_3);
            if (among_var == 0)
            {
                goto lab23_23;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    if (I_p1 > cursor)
                    {
                        goto lab23_23;
                    }
                    slice_from("eer");
                    break;
                case 2:
                    if (I_p1 > cursor)
                    {
                        goto lab23_23;
                    }
                    slice_del();
                    r_lengthen_V();
                    break;
                case 3:
                    if (I_p1 > cursor)
                    {
                        goto lab23_23;
                    }
                    slice_del();
                    break;
                case 4:
                    slice_from("r");
                    break;
                case 5:
                    {
                        int v_11 = limit - cursor;
                        {
                            if (!(eq_s_b("ild")))
                            {
                                goto lab25_25;
                            }
                            slice_from("er");
                            goto lab24_24;
                        }
                        lab25_25: ;
                        cursor = limit - v_11;
                        if (I_p1 > cursor)
                        {
                            goto lab23_23;
                        }
                        slice_del();
                        r_lengthen_V();
                    }
                    lab24_24: ;
                    break;
                case 6:
                    if (I_p1 > cursor)
                    {
                        goto lab23_23;
                    }
                    if (!r_C())
                    {
                        goto lab23_23;
                    }
                    slice_from("aar");
                    break;
                case 7:
                    if (I_p2 > cursor)
                    {
                        goto lab23_23;
                    }
                    slice_del();
                    insert(cursor, cursor, "f");
                    r_lengthen_V();
                    break;
                case 8:
                    if (I_p2 > cursor)
                    {
                        goto lab23_23;
                    }
                    slice_del();
                    insert(cursor, cursor, "g");
                    r_lengthen_V();
                    break;
                case 9:
                    if (I_p1 > cursor)
                    {
                        goto lab23_23;
                    }
                    if (!r_C())
                    {
                        goto lab23_23;
                    }
                    slice_from("t");
                    break;
                case 10:
                    if (I_p1 > cursor)
                    {
                        goto lab23_23;
                    }
                    if (!r_C())
                    {
                        goto lab23_23;
                    }
                    slice_from("d");
                    break;
            }
            B_stemmed = true;
        }
        lab23_23: ;
        cursor = limit - v_10;
        int v_12 = limit - cursor;
        {
            {
                int v_13 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab28_28;
                    }
                    int v_14 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    among_var = find_among_b(a_4);
                    if (among_var == 0)
                    {
                        limit_backward = v_14;
                        goto lab28_28;
                    }
                    bra = cursor;
                    limit_backward = v_14;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("ie");
                            break;
                        case 2:
                            slice_from("eer");
                            break;
                        case 3:
                            slice_del();
                            break;
                        case 4:
                            if (!r_V())
                            {
                                goto lab28_28;
                            }
                            slice_from("n");
                            break;
                        case 5:
                            if (!r_V())
                            {
                                goto lab28_28;
                            }
                            slice_from("l");
                            break;
                        case 6:
                            if (!r_V())
                            {
                                goto lab28_28;
                            }
                            slice_from("r");
                            break;
                        case 7:
                            slice_from("teer");
                            break;
                        case 8:
                            slice_from("lijk");
                            break;
                        case 9:
                            if (!r_C())
                            {
                                goto lab28_28;
                            }
                            slice_del();
                            r_lengthen_V();
                            break;
                    }
                    goto lab27_27;
                }
                lab28_28: ;
                cursor = limit - v_13;
                ket = cursor;
                if (find_among_b(a_5) == 0)
                {
                    goto lab26_26;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab26_26;
                }
                {
                    int v_15 = limit - cursor;
                    {
                        if (!(eq_s_b("inn")))
                        {
                            goto lab29_29;
                        }
                        if (cursor > limit_backward)
                        {
                            goto lab29_29;
                        }
                        goto lab26_26;
                    }
                    lab29_29: ;
                    cursor = limit - v_15;
                }
                if (!r_C())
                {
                    goto lab26_26;
                }
                slice_del();
                r_lengthen_V();
            }
            lab27_27: ;
            B_stemmed = true;
        }
        lab26_26: ;
        cursor = limit - v_12;
        cursor = limit_backward;
        B_GE_removed = false;
        int v_16 = cursor;
        {
            int v_17 = cursor;
            bra = cursor;
            if (!(eq_s("ge")))
            {
                goto lab30_30;
            }
            ket = cursor;
            int v_18 = cursor;
            {
                int c = cursor + 3;
                if (c > limit)
                {
                    goto lab30_30;
                }
                cursor = c;
            }
            cursor = v_18;
            int v_19 = cursor;
            while (true)
            {
                int v_20 = cursor;
                {
                    {
                        {
                            if (!(eq_s("ij")))
                            {
                                goto lab34_34;
                            }
                            goto lab33_33;
                        }
                        lab34_34: ;
                        if (!(in_grouping(g_v, 97, 252)))
                        {
                            goto lab32_32;
                        }
                    }
                    lab33_33: ;
                    goto golab31_31;
                }
                lab32_32: ;
                cursor = v_20;
                if (cursor >= limit)
                {
                    goto lab30_30;
                }
                cursor++;
            }
            golab31_31: ;
            while (true)
            {
                int v_21 = cursor;
                {
                    {
                        {
                            if (!(eq_s("ij")))
                            {
                                goto lab37_37;
                            }
                            goto lab36_36;
                        }
                        lab37_37: ;
                        if (!(in_grouping(g_v, 97, 252)))
                        {
                            goto lab35_35;
                        }
                    }
                    lab36_36: ;
                    continue;
                }
                lab35_35: ;
                cursor = v_21;
                break;
            }
            if (cursor >= limit)
            {
                goto lab30_30;
            }
            cursor = v_19;
            among_var = find_among(a_9);
            switch (among_var)
            {
                case 1:
                    goto lab30_30;
            }
            B_GE_removed = true;
            slice_del();
            int v_22 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_10);
                if (among_var == 0)
                {
                    goto lab38_38;
                }
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("e");
                        break;
                    case 2:
                        slice_from("i");
                        break;
                }
            }
            lab38_38: ;
            cursor = v_22;
            cursor = v_17;
            r_measure();
        }
        lab30_30: ;
        cursor = v_16;
        limit_backward = cursor;
        cursor = limit;
        int v_23 = limit - cursor;
        {
            if (!B_GE_removed)
            {
                goto lab39_39;
            }
            B_stemmed = true;
            if (!r_Step_1c())
            {
                goto lab39_39;
            }
        }
        lab39_39: ;
        cursor = limit - v_23;
        cursor = limit_backward;
        B_GE_removed = false;
        int v_24 = cursor;
        {
            int v_25 = cursor;
            if (cursor >= limit)
            {
                goto lab40_40;
            }
            cursor++;
            while (true)
            {
                {
                    bra = cursor;
                    if (!(eq_s("ge")))
                    {
                        goto lab42_42;
                    }
                    ket = cursor;
                    goto golab41_41;
                }
                lab42_42: ;
                if (cursor >= limit)
                {
                    goto lab40_40;
                }
                cursor++;
            }
            golab41_41: ;
            int v_26 = cursor;
            {
                int c = cursor + 3;
                if (c > limit)
                {
                    goto lab40_40;
                }
                cursor = c;
            }
            cursor = v_26;
            int v_27 = cursor;
            while (true)
            {
                int v_28 = cursor;
                {
                    {
                        {
                            if (!(eq_s("ij")))
                            {
                                goto lab46_46;
                            }
                            goto lab45_45;
                        }
                        lab46_46: ;
                        if (!(in_grouping(g_v, 97, 252)))
                        {
                            goto lab44_44;
                        }
                    }
                    lab45_45: ;
                    goto golab43_43;
                }
                lab44_44: ;
                cursor = v_28;
                if (cursor >= limit)
                {
                    goto lab40_40;
                }
                cursor++;
            }
            golab43_43: ;
            while (true)
            {
                int v_29 = cursor;
                {
                    {
                        {
                            if (!(eq_s("ij")))
                            {
                                goto lab49_49;
                            }
                            goto lab48_48;
                        }
                        lab49_49: ;
                        if (!(in_grouping(g_v, 97, 252)))
                        {
                            goto lab47_47;
                        }
                    }
                    lab48_48: ;
                    continue;
                }
                lab47_47: ;
                cursor = v_29;
                break;
            }
            if (cursor >= limit)
            {
                goto lab40_40;
            }
            cursor = v_27;
            B_GE_removed = true;
            slice_del();
            int v_30 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_11);
                if (among_var == 0)
                {
                    goto lab50_50;
                }
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("e");
                        break;
                    case 2:
                        slice_from("i");
                        break;
                }
            }
            lab50_50: ;
            cursor = v_30;
            cursor = v_25;
            r_measure();
        }
        lab40_40: ;
        cursor = v_24;
        limit_backward = cursor;
        cursor = limit;
        int v_31 = limit - cursor;
        {
            if (!B_GE_removed)
            {
                goto lab51_51;
            }
            B_stemmed = true;
            if (!r_Step_1c())
            {
                goto lab51_51;
            }
        }
        lab51_51: ;
        cursor = limit - v_31;
        int v_32 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_6);
            if (among_var == 0)
            {
                goto lab52_52;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("k");
                    break;
                case 2:
                    slice_from("f");
                    break;
                case 3:
                    slice_from("p");
                    break;
            }
            B_stemmed = true;
        }
        lab52_52: ;
        cursor = limit - v_32;
        int v_33 = limit - cursor;
        {
            if (!B_stemmed)
            {
                goto lab53_53;
            }
            ket = cursor;
            among_var = find_among_b(a_7);
            if (among_var == 0)
            {
                goto lab53_53;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("b");
                    break;
                case 2:
                    slice_from("c");
                    break;
                case 3:
                    slice_from("d");
                    break;
                case 4:
                    slice_from("f");
                    break;
                case 5:
                    slice_from("g");
                    break;
                case 6:
                    slice_from("h");
                    break;
                case 7:
                    slice_from("j");
                    break;
                case 8:
                    slice_from("k");
                    break;
                case 9:
                    slice_from("l");
                    break;
                case 10:
                    slice_from("m");
                    break;
                case 11:
                    {
                        int v_34 = limit - cursor;
                        {
                            if (!(eq_s_b("i")))
                            {
                                goto lab54_54;
                            }
                            if (cursor > limit_backward)
                            {
                                goto lab54_54;
                            }
                            goto lab53_53;
                        }
                        lab54_54: ;
                        cursor = limit - v_34;
                    }
                    slice_from("n");
                    break;
                case 12:
                    slice_from("p");
                    break;
                case 13:
                    slice_from("q");
                    break;
                case 14:
                    slice_from("r");
                    break;
                case 15:
                    slice_from("s");
                    break;
                case 16:
                    slice_from("t");
                    break;
                case 17:
                    slice_from("v");
                    break;
                case 18:
                    slice_from("w");
                    break;
                case 19:
                    slice_from("x");
                    break;
                case 20:
                    slice_from("z");
                    break;
            }
        }
        lab53_53: ;
        cursor = limit - v_33;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is DutchStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(DutchStemmer).FullName!.GetHashCode();
    }
}
