// Generated from dutch.sbl by Snowball 3.0.0 - https://snowballstem.org/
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
        new Among("ig", -1, 1),
        new Among("iger", -1, 1),
        new Among("igst", -1, 1)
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
    private bool B_GE_removed;
    private int I_p2;
    private int I_p1;
    private char[] S_ch = new char[8];
    private int LS_ch = 0;

    private bool r_R1()
    {
        return I_p1 <= cursor;
    }

    private bool r_R2()
    {
        return I_p2 <= cursor;
    }

    private bool r_V()
    {
        int v_1 = limit - cursor;
        {
            int v_2 = limit - cursor;
            {
                if (!(in_grouping_b(g_v, 97, 252)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_2;
            if (!(eq_s_b("ij")))
            {
                return false;
            }
        }
        lab0_0: ;
        cursor = limit - v_1;
        return true;
    }

    private bool r_VX()
    {
        int v_1 = limit - cursor;
        if (cursor <= limit_backward)
        {
            return false;
        }
        cursor--;
        {
            int v_2 = limit - cursor;
            {
                if (!(in_grouping_b(g_v, 97, 252)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_2;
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
            int v_2 = limit - cursor;
            {
                if (!(eq_s_b("ij")))
                {
                    goto lab0_0;
                }
                return false;
            }
            lab0_0: ;
            cursor = limit - v_2;
        }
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
                        int v_3 = limit - cursor;
                        {
                            if (!(out_grouping_b(g_AEIOU, 97, 252)))
                            {
                                goto lab2_2;
                            }
                            goto lab1_1;
                        }
                        lab2_2: ;
                        cursor = limit - v_3;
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
                    int v_4 = limit - cursor;
                    {
                        int v_5 = limit - cursor;
                        {
                            if (!(out_grouping_b(g_AEIOU, 97, 252)))
                            {
                                goto lab4_4;
                            }
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = limit - v_5;
                        if (cursor > limit_backward)
                        {
                            goto lab0_0;
                        }
                    }
                    lab3_3: ;
                    {
                        int v_6 = limit - cursor;
                        {
                            {
                                int v_7 = limit - cursor;
                                {
                                    if (!(in_grouping_b(g_AIOU, 97, 252)))
                                    {
                                        goto lab7_7;
                                    }
                                    goto lab6_6;
                                }
                                lab7_7: ;
                                cursor = limit - v_7;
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
                        cursor = limit - v_6;
                    }
                    {
                        int v_8 = limit - cursor;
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
                        cursor = limit - v_8;
                    }
                    cursor = limit - v_4;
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

    private bool r_Step_1()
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
                slice_del();
                break;
            case 2:
                if (!r_R1())
                {
                    return false;
                }
                {
                    int v_1 = limit - cursor;
                    {
                        if (!(eq_s_b("t")))
                        {
                            goto lab0_0;
                        }
                        if (!r_R1())
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_1;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_del();
                break;
            case 3:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("ie");
                break;
            case 4:
                {
                    int v_2 = limit - cursor;
                    {
                        int v_3 = limit - cursor;
                        if (!(eq_s_b("ar")))
                        {
                            goto lab2_2;
                        }
                        if (!r_R1())
                        {
                            goto lab2_2;
                        }
                        if (!r_C())
                        {
                            goto lab2_2;
                        }
                        cursor = limit - v_3;
                        slice_del();
                        r_lengthen_V();
                        goto lab1_1;
                    }
                    lab2_2: ;
                    cursor = limit - v_2;
                    {
                        int v_4 = limit - cursor;
                        if (!(eq_s_b("er")))
                        {
                            goto lab3_3;
                        }
                        if (!r_R1())
                        {
                            goto lab3_3;
                        }
                        if (!r_C())
                        {
                            goto lab3_3;
                        }
                        cursor = limit - v_4;
                        slice_del();
                        goto lab1_1;
                    }
                    lab3_3: ;
                    cursor = limit - v_2;
                    if (!r_R1())
                    {
                        return false;
                    }
                    if (!r_C())
                    {
                        return false;
                    }
                    slice_from("e");
                }
                lab1_1: ;
                break;
            case 5:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("\u00E9");
                break;
            case 6:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_V())
                {
                    return false;
                }
                slice_from("au");
                break;
            case 7:
                {
                    int v_5 = limit - cursor;
                    {
                        if (!(eq_s_b("hed")))
                        {
                            goto lab5_5;
                        }
                        if (!r_R1())
                        {
                            goto lab5_5;
                        }
                        bra = cursor;
                        slice_from("heid");
                        goto lab4_4;
                    }
                    lab5_5: ;
                    cursor = limit - v_5;
                    {
                        if (!(eq_s_b("nd")))
                        {
                            goto lab6_6;
                        }
                        slice_del();
                        goto lab4_4;
                    }
                    lab6_6: ;
                    cursor = limit - v_5;
                    {
                        if (!(eq_s_b("d")))
                        {
                            goto lab7_7;
                        }
                        if (!r_R1())
                        {
                            goto lab7_7;
                        }
                        if (!r_C())
                        {
                            goto lab7_7;
                        }
                        bra = cursor;
                        slice_del();
                        goto lab4_4;
                    }
                    lab7_7: ;
                    cursor = limit - v_5;
                    {
                        {
                            int v_6 = limit - cursor;
                            {
                                if (!(eq_s_b("i")))
                                {
                                    goto lab10_10;
                                }
                                goto lab9_9;
                            }
                            lab10_10: ;
                            cursor = limit - v_6;
                            if (!(eq_s_b("j")))
                            {
                                goto lab8_8;
                            }
                        }
                        lab9_9: ;
                        if (!r_V())
                        {
                            goto lab8_8;
                        }
                        slice_del();
                        goto lab4_4;
                    }
                    lab8_8: ;
                    cursor = limit - v_5;
                    if (!r_R1())
                    {
                        return false;
                    }
                    if (!r_C())
                    {
                        return false;
                    }
                    slice_del();
                    r_lengthen_V();
                }
                lab4_4: ;
                break;
            case 8:
                slice_from("nd");
                break;
        }
        return true;
    }

    private bool r_Step_2()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_2);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                {
                    int v_1 = limit - cursor;
                    {
                        if (!(eq_s_b("'t")))
                        {
                            goto lab1_1;
                        }
                        bra = cursor;
                        slice_del();
                        goto lab0_0;
                    }
                    lab1_1: ;
                    cursor = limit - v_1;
                    {
                        if (!(eq_s_b("et")))
                        {
                            goto lab2_2;
                        }
                        bra = cursor;
                        if (!r_R1())
                        {
                            goto lab2_2;
                        }
                        if (!r_C())
                        {
                            goto lab2_2;
                        }
                        slice_del();
                        goto lab0_0;
                    }
                    lab2_2: ;
                    cursor = limit - v_1;
                    {
                        if (!(eq_s_b("rnt")))
                        {
                            goto lab3_3;
                        }
                        bra = cursor;
                        slice_from("rn");
                        goto lab0_0;
                    }
                    lab3_3: ;
                    cursor = limit - v_1;
                    {
                        if (!(eq_s_b("t")))
                        {
                            goto lab4_4;
                        }
                        bra = cursor;
                        if (!r_R1())
                        {
                            goto lab4_4;
                        }
                        if (!r_VX())
                        {
                            goto lab4_4;
                        }
                        slice_del();
                        goto lab0_0;
                    }
                    lab4_4: ;
                    cursor = limit - v_1;
                    {
                        if (!(eq_s_b("ink")))
                        {
                            goto lab5_5;
                        }
                        bra = cursor;
                        slice_from("ing");
                        goto lab0_0;
                    }
                    lab5_5: ;
                    cursor = limit - v_1;
                    {
                        if (!(eq_s_b("mp")))
                        {
                            goto lab6_6;
                        }
                        bra = cursor;
                        slice_from("m");
                        goto lab0_0;
                    }
                    lab6_6: ;
                    cursor = limit - v_1;
                    {
                        if (!(eq_s_b("'")))
                        {
                            goto lab7_7;
                        }
                        bra = cursor;
                        if (!r_R1())
                        {
                            goto lab7_7;
                        }
                        slice_del();
                        goto lab0_0;
                    }
                    lab7_7: ;
                    cursor = limit - v_1;
                    bra = cursor;
                    if (!r_R1())
                    {
                        return false;
                    }
                    if (!r_C())
                    {
                        return false;
                    }
                    slice_del();
                }
                lab0_0: ;
                break;
            case 2:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("g");
                break;
            case 3:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("lijk");
                break;
            case 4:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("isch");
                break;
            case 5:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_del();
                break;
            case 6:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("t");
                break;
            case 7:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("s");
                break;
            case 8:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("r");
                break;
            case 9:
                if (!r_R1())
                {
                    return false;
                }
                slice_del();
                insert(cursor, cursor, "l");
                r_lengthen_V();
                break;
            case 10:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_del();
                insert(cursor, cursor, "en");
                r_lengthen_V();
                break;
            case 11:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_from("ief");
                break;
        }
        return true;
    }

    private bool r_Step_3()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_3);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("eer");
                break;
            case 2:
                if (!r_R1())
                {
                    return false;
                }
                slice_del();
                r_lengthen_V();
                break;
            case 3:
                if (!r_R1())
                {
                    return false;
                }
                slice_del();
                break;
            case 4:
                slice_from("r");
                break;
            case 5:
                {
                    int v_1 = limit - cursor;
                    {
                        if (!(eq_s_b("ild")))
                        {
                            goto lab1_1;
                        }
                        slice_from("er");
                        goto lab0_0;
                    }
                    lab1_1: ;
                    cursor = limit - v_1;
                    if (!r_R1())
                    {
                        return false;
                    }
                    slice_del();
                    r_lengthen_V();
                }
                lab0_0: ;
                break;
            case 6:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_from("aar");
                break;
            case 7:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                insert(cursor, cursor, "f");
                r_lengthen_V();
                break;
            case 8:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                insert(cursor, cursor, "g");
                r_lengthen_V();
                break;
            case 9:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_from("t");
                break;
            case 10:
                if (!r_R1())
                {
                    return false;
                }
                if (!r_C())
                {
                    return false;
                }
                slice_from("d");
                break;
        }
        return true;
    }

    private bool r_Step_4()
    {
        int among_var;
        {
            int v_1 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_4);
                if (among_var == 0)
                {
                    goto lab1_1;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        slice_from("ie");
                        break;
                    case 2:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        slice_from("eer");
                        break;
                    case 3:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        slice_del();
                        break;
                    case 4:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        if (!r_V())
                        {
                            goto lab1_1;
                        }
                        slice_from("n");
                        break;
                    case 5:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        if (!r_V())
                        {
                            goto lab1_1;
                        }
                        slice_from("l");
                        break;
                    case 6:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        if (!r_V())
                        {
                            goto lab1_1;
                        }
                        slice_from("r");
                        break;
                    case 7:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        slice_from("teer");
                        break;
                    case 8:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        slice_from("lijk");
                        break;
                    case 9:
                        if (!r_R1())
                        {
                            goto lab1_1;
                        }
                        if (!r_C())
                        {
                            goto lab1_1;
                        }
                        slice_del();
                        r_lengthen_V();
                        break;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            ket = cursor;
            if (find_among_b(a_5) == 0)
            {
                return false;
            }
            bra = cursor;
            if (!r_R1())
            {
                return false;
            }
            {
                int v_2 = limit - cursor;
                {
                    if (!(eq_s_b("inn")))
                    {
                        goto lab2_2;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab2_2;
                    }
                    return false;
                }
                lab2_2: ;
                cursor = limit - v_2;
            }
            if (!r_C())
            {
                return false;
            }
            slice_del();
            r_lengthen_V();
        }
        lab0_0: ;
        return true;
    }

    private bool r_Step_7()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_6);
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
                slice_from("f");
                break;
            case 3:
                slice_from("p");
                break;
        }
        return true;
    }

    private bool r_Step_6()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_7);
        if (among_var == 0)
        {
            return false;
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
                    int v_1 = limit - cursor;
                    {
                        if (!(eq_s_b("i")))
                        {
                            goto lab0_0;
                        }
                        if (cursor > limit_backward)
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_1;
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
        if (!r_R1())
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
                        if (!r_R1())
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
                        if (!r_R1())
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

    private bool r_Lose_prefix()
    {
        int among_var;
        bra = cursor;
        if (!(eq_s("ge")))
        {
            return false;
        }
        ket = cursor;
        int v_1 = cursor;
        {
            int c = cursor + 3;
            if (c > limit)
            {
                return false;
            }
            cursor = c;
        }
        cursor = v_1;
        int v_2 = cursor;
        while (true)
        {
            int v_3 = cursor;
            {
                {
                    int v_4 = cursor;
                    {
                        if (!(eq_s("ij")))
                        {
                            goto lab3_3;
                        }
                        goto lab2_2;
                    }
                    lab3_3: ;
                    cursor = v_4;
                    if (!(in_grouping(g_v, 97, 252)))
                    {
                        goto lab1_1;
                    }
                }
                lab2_2: ;
                goto golab0_0;
            }
            lab1_1: ;
            cursor = v_3;
            if (cursor >= limit)
            {
                return false;
            }
            cursor++;
        }
        golab0_0: ;
        while (true)
        {
            int v_5 = cursor;
            {
                {
                    int v_6 = cursor;
                    {
                        if (!(eq_s("ij")))
                        {
                            goto lab6_6;
                        }
                        goto lab5_5;
                    }
                    lab6_6: ;
                    cursor = v_6;
                    if (!(in_grouping(g_v, 97, 252)))
                    {
                        goto lab4_4;
                    }
                }
                lab5_5: ;
                continue;
            }
            lab4_4: ;
            cursor = v_5;
            break;
        }
        {
            if (cursor < limit)
            {
                goto lab7_7;
            }
            return false;
        }
        lab7_7: ;
        cursor = v_2;
        among_var = find_among(a_9);
        switch (among_var)
        {
            case 1:
                return false;
        }
        B_GE_removed = true;
        slice_del();
        int v_7 = cursor;
        {
            bra = cursor;
            among_var = find_among(a_10);
            if (among_var == 0)
            {
                goto lab8_8;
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
        lab8_8: ;
        cursor = v_7;
        return true;
    }

    private bool r_Lose_infix()
    {
        int among_var;
        if (cursor >= limit)
        {
            return false;
        }
        cursor++;
        while (true)
        {
            {
                bra = cursor;
                if (!(eq_s("ge")))
                {
                    goto lab1_1;
                }
                ket = cursor;
                goto golab0_0;
            }
            lab1_1: ;
            if (cursor >= limit)
            {
                return false;
            }
            cursor++;
        }
        golab0_0: ;
        int v_1 = cursor;
        {
            int c = cursor + 3;
            if (c > limit)
            {
                return false;
            }
            cursor = c;
        }
        cursor = v_1;
        int v_2 = cursor;
        while (true)
        {
            int v_3 = cursor;
            {
                {
                    int v_4 = cursor;
                    {
                        if (!(eq_s("ij")))
                        {
                            goto lab5_5;
                        }
                        goto lab4_4;
                    }
                    lab5_5: ;
                    cursor = v_4;
                    if (!(in_grouping(g_v, 97, 252)))
                    {
                        goto lab3_3;
                    }
                }
                lab4_4: ;
                goto golab2_2;
            }
            lab3_3: ;
            cursor = v_3;
            if (cursor >= limit)
            {
                return false;
            }
            cursor++;
        }
        golab2_2: ;
        while (true)
        {
            int v_5 = cursor;
            {
                {
                    int v_6 = cursor;
                    {
                        if (!(eq_s("ij")))
                        {
                            goto lab8_8;
                        }
                        goto lab7_7;
                    }
                    lab8_8: ;
                    cursor = v_6;
                    if (!(in_grouping(g_v, 97, 252)))
                    {
                        goto lab6_6;
                    }
                }
                lab7_7: ;
                continue;
            }
            lab6_6: ;
            cursor = v_5;
            break;
        }
        {
            if (cursor < limit)
            {
                goto lab9_9;
            }
            return false;
        }
        lab9_9: ;
        cursor = v_2;
        B_GE_removed = true;
        slice_del();
        int v_7 = cursor;
        {
            bra = cursor;
            among_var = find_among(a_11);
            if (among_var == 0)
            {
                goto lab10_10;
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
        lab10_10: ;
        cursor = v_7;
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
                            int v_4 = cursor;
                            {
                                if (!(eq_s("ij")))
                                {
                                    goto lab4_4;
                                }
                                goto lab3_3;
                            }
                            lab4_4: ;
                            cursor = v_4;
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
                int v_5 = 1;
                while (true)
                {
                    int v_6 = cursor;
                    {
                        {
                            int v_7 = cursor;
                            {
                                if (!(eq_s("ij")))
                                {
                                    goto lab8_8;
                                }
                                goto lab7_7;
                            }
                            lab8_8: ;
                            cursor = v_7;
                            if (!(in_grouping(g_v, 97, 252)))
                            {
                                goto lab6_6;
                            }
                        }
                        lab7_7: ;
                        v_5--;
                        continue;
                    }
                    lab6_6: ;
                    cursor = v_6;
                    break;
                }
                if (v_5 > 0)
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
        bool B_stemmed;
        B_stemmed = false;
        r_measure();
        limit_backward = cursor;
        cursor = limit;
        int v_1 = limit - cursor;
        {
            if (!r_Step_1())
            {
                goto lab0_0;
            }
            B_stemmed = true;
        }
        lab0_0: ;
        cursor = limit - v_1;
        int v_2 = limit - cursor;
        {
            if (!r_Step_2())
            {
                goto lab1_1;
            }
            B_stemmed = true;
        }
        lab1_1: ;
        cursor = limit - v_2;
        int v_3 = limit - cursor;
        {
            if (!r_Step_3())
            {
                goto lab2_2;
            }
            B_stemmed = true;
        }
        lab2_2: ;
        cursor = limit - v_3;
        int v_4 = limit - cursor;
        {
            if (!r_Step_4())
            {
                goto lab3_3;
            }
            B_stemmed = true;
        }
        lab3_3: ;
        cursor = limit - v_4;
        cursor = limit_backward;
        B_GE_removed = false;
        int v_5 = cursor;
        {
            int v_6 = cursor;
            if (!r_Lose_prefix())
            {
                goto lab4_4;
            }
            cursor = v_6;
            r_measure();
        }
        lab4_4: ;
        cursor = v_5;
        limit_backward = cursor;
        cursor = limit;
        int v_7 = limit - cursor;
        {
            if (!B_GE_removed)
            {
                goto lab5_5;
            }
            B_stemmed = true;
            if (!r_Step_1c())
            {
                goto lab5_5;
            }
        }
        lab5_5: ;
        cursor = limit - v_7;
        cursor = limit_backward;
        B_GE_removed = false;
        int v_8 = cursor;
        {
            int v_9 = cursor;
            if (!r_Lose_infix())
            {
                goto lab6_6;
            }
            cursor = v_9;
            r_measure();
        }
        lab6_6: ;
        cursor = v_8;
        limit_backward = cursor;
        cursor = limit;
        int v_10 = limit - cursor;
        {
            if (!B_GE_removed)
            {
                goto lab7_7;
            }
            B_stemmed = true;
            if (!r_Step_1c())
            {
                goto lab7_7;
            }
        }
        lab7_7: ;
        cursor = limit - v_10;
        cursor = limit_backward;
        limit_backward = cursor;
        cursor = limit;
        int v_11 = limit - cursor;
        {
            if (!r_Step_7())
            {
                goto lab8_8;
            }
            B_stemmed = true;
        }
        lab8_8: ;
        cursor = limit - v_11;
        int v_12 = limit - cursor;
        {
            if (!B_stemmed)
            {
                goto lab9_9;
            }
            if (!r_Step_6())
            {
                goto lab9_9;
            }
        }
        lab9_9: ;
        cursor = limit - v_12;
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
