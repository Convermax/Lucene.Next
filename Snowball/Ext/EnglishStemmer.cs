// Generated from english.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class EnglishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("arsen", -1, -1),
        new Among("commun", -1, -1),
        new Among("emerg", -1, -1),
        new Among("gener", -1, -1),
        new Among("inter", -1, -1),
        new Among("later", -1, -1),
        new Among("organ", -1, -1),
        new Among("past", -1, -1),
        new Among("univers", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("'", -1, -1),
        new Among("'s'", 0, -1),
        new Among("'s", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ied", -1, 2),
        new Among("s", -1, 3),
        new Among("ies", 1, 2),
        new Among("sses", 1, 1),
        new Among("ss", 1, -1),
        new Among("us", 1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("succ", -1, -1),
        new Among("proc", -1, -1),
        new Among("exc", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("even", -1, 2),
        new Among("cann", -1, 2),
        new Among("inn", -1, 2),
        new Among("earr", -1, 2),
        new Among("herr", -1, 2),
        new Among("out", -1, 2),
        new Among("y", -1, 1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("", -1, -1),
        new Among("ed", 0, 2),
        new Among("eed", 1, 1),
        new Among("ing", 0, 3),
        new Among("edly", 0, 2),
        new Among("eedly", 4, 1),
        new Among("ingly", 0, 2)
    };

    private static readonly Among[] a_6 =
    {
        new Among("", -1, 3),
        new Among("bb", 0, 2),
        new Among("dd", 0, 2),
        new Among("ff", 0, 2),
        new Among("gg", 0, 2),
        new Among("bl", 0, 1),
        new Among("mm", 0, 2),
        new Among("nn", 0, 2),
        new Among("pp", 0, 2),
        new Among("rr", 0, 2),
        new Among("at", 0, 1),
        new Among("tt", 0, 2),
        new Among("iz", 0, 1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("anci", -1, 3),
        new Among("enci", -1, 2),
        new Among("ogi", -1, 14),
        new Among("li", -1, 16),
        new Among("bli", 3, 12),
        new Among("abli", 4, 4),
        new Among("alli", 3, 8),
        new Among("fulli", 3, 9),
        new Among("lessli", 3, 15),
        new Among("ousli", 3, 10),
        new Among("entli", 3, 5),
        new Among("aliti", -1, 8),
        new Among("biliti", -1, 12),
        new Among("iviti", -1, 11),
        new Among("tional", -1, 1),
        new Among("ational", 14, 7),
        new Among("alism", -1, 8),
        new Among("ation", -1, 7),
        new Among("ization", 17, 6),
        new Among("izer", -1, 6),
        new Among("ator", -1, 7),
        new Among("iveness", -1, 11),
        new Among("fulness", -1, 9),
        new Among("ousness", -1, 10),
        new Among("ogist", -1, 13)
    };

    private static readonly Among[] a_8 =
    {
        new Among("icate", -1, 4),
        new Among("ative", -1, 6),
        new Among("alize", -1, 3),
        new Among("iciti", -1, 4),
        new Among("ical", -1, 4),
        new Among("tional", -1, 1),
        new Among("ational", 5, 2),
        new Among("ful", -1, 5),
        new Among("ness", -1, 5)
    };

    private static readonly Among[] a_9 =
    {
        new Among("ic", -1, -1),
        new Among("ance", -1, -1),
        new Among("ence", -1, -1),
        new Among("able", -1, -1),
        new Among("ible", -1, -1),
        new Among("ate", -1, -1),
        new Among("ive", -1, -1),
        new Among("ize", -1, -1),
        new Among("iti", -1, -1),
        new Among("al", -1, -1),
        new Among("ism", -1, -1),
        new Among("ion", -1, 1),
        new Among("er", -1, -1),
        new Among("ous", -1, -1),
        new Among("ant", -1, -1),
        new Among("ent", -1, -1),
        new Among("ment", 15, -1),
        new Among("ement", 16, -1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("e", -1, 1),
        new Among("l", -1, 2)
    };

    private static readonly Among[] a_11 =
    {
        new Among("andes", -1, -1),
        new Among("atlas", -1, -1),
        new Among("bias", -1, -1),
        new Among("cosmos", -1, -1),
        new Among("early", -1, 6),
        new Among("gently", -1, 4),
        new Among("howe", -1, -1),
        new Among("idly", -1, 3),
        new Among("news", -1, -1),
        new Among("only", -1, 7),
        new Among("singly", -1, 8),
        new Among("skies", -1, 2),
        new Among("skis", -1, 1),
        new Among("sky", -1, -1),
        new Among("ugly", -1, 5)
    };

    private static readonly char[] g_aeo = { (char)17, (char)64 };

    private static readonly char[] g_v = { (char)17, (char)65, (char)16, (char)1 };

    private static readonly char[] g_v_WXY = { (char)1, (char)17, (char)65, (char)208, (char)1 };

    private static readonly char[] g_valid_LI = { (char)55, (char)141, (char)2 };

    private bool r_shortv()
    {
        {
            int v_1 = limit - cursor;
            {
                if (!(out_grouping_b(g_v_WXY, 89, 121)))
                {
                    goto lab1_1;
                }
                if (!(in_grouping_b(g_v, 97, 121)))
                {
                    goto lab1_1;
                }
                if (!(out_grouping_b(g_v, 97, 121)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(out_grouping_b(g_v, 97, 121)))
                {
                    goto lab2_2;
                }
                if (!(in_grouping_b(g_v, 97, 121)))
                {
                    goto lab2_2;
                }
                if (cursor > limit_backward)
                {
                    goto lab2_2;
                }
                goto lab0_0;
            }
            lab2_2: ;
            cursor = limit - v_1;
            if (!(eq_s_b("past")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_Y_found;
        int I_p2;
        int I_p1;
        {
            int v_1 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_11);
                if (among_var == 0)
                {
                    goto lab1_1;
                }
                ket = cursor;
                if (cursor < limit)
                {
                    goto lab1_1;
                }
                switch (among_var)
                {
                    case 1:
                        slice_from("ski");
                        break;
                    case 2:
                        slice_from("sky");
                        break;
                    case 3:
                        slice_from("idl");
                        break;
                    case 4:
                        slice_from("gentl");
                        break;
                    case 5:
                        slice_from("ugli");
                        break;
                    case 6:
                        slice_from("earli");
                        break;
                    case 7:
                        slice_from("onli");
                        break;
                    case 8:
                        slice_from("singl");
                        break;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = v_1;
            {
                {
                    {
                        int c = cursor + 3;
                        if (c > limit)
                        {
                            goto lab3_3;
                        }
                        cursor = c;
                    }
                    goto lab2_2;
                }
                lab3_3: ;
                goto lab0_0;
            }
            lab2_2: ;
            cursor = v_1;
            {
                B_Y_found = false;
                int v_2 = cursor;
                {
                    bra = cursor;
                    if (!(eq_s("'")))
                    {
                        goto lab5_5;
                    }
                    ket = cursor;
                    slice_del();
                }
                lab5_5: ;
                cursor = v_2;
                int v_3 = cursor;
                {
                    bra = cursor;
                    if (!(eq_s("y")))
                    {
                        goto lab6_6;
                    }
                    ket = cursor;
                    slice_from("Y");
                    B_Y_found = true;
                }
                lab6_6: ;
                cursor = v_3;
                int v_4 = cursor;
                {
                    while (true)
                    {
                        int v_5 = cursor;
                        {
                            while (true)
                            {
                                int v_6 = cursor;
                                {
                                    if (!(in_grouping(g_v, 97, 121)))
                                    {
                                        goto lab10_10;
                                    }
                                    bra = cursor;
                                    if (!(eq_s("y")))
                                    {
                                        goto lab10_10;
                                    }
                                    ket = cursor;
                                    cursor = v_6;
                                    goto golab9_9;
                                }
                                lab10_10: ;
                                cursor = v_6;
                                if (cursor >= limit)
                                {
                                    goto lab8_8;
                                }
                                cursor++;
                            }
                            golab9_9: ;
                            slice_from("Y");
                            B_Y_found = true;
                            continue;
                        }
                        lab8_8: ;
                        cursor = v_5;
                        break;
                    }
                }
                cursor = v_4;
            }
            {
                I_p1 = limit;
                I_p2 = limit;
                int v_7 = cursor;
                {
                    {
                        int v_8 = cursor;
                        {
                            if (find_among(a_0) == 0)
                            {
                                goto lab14_14;
                            }
                            goto lab13_13;
                        }
                        lab14_14: ;
                        cursor = v_8;
                        if (!go_out_grouping(g_v, 97, 121))
                        {
                            goto lab12_12;
                        }
                        cursor++;
                        if (!go_in_grouping(g_v, 97, 121))
                        {
                            goto lab12_12;
                        }
                        cursor++;
                    }
                    lab13_13: ;
                    I_p1 = cursor;
                    if (!go_out_grouping(g_v, 97, 121))
                    {
                        goto lab12_12;
                    }
                    cursor++;
                    if (!go_in_grouping(g_v, 97, 121))
                    {
                        goto lab12_12;
                    }
                    cursor++;
                    I_p2 = cursor;
                }
                lab12_12: ;
                cursor = v_7;
            }
            limit_backward = cursor;
            cursor = limit;
            int v_9 = limit - cursor;
            {
                int v_10 = limit - cursor;
                {
                    ket = cursor;
                    if (find_among_b(a_1) == 0)
                    {
                        cursor = limit - v_10;
                        goto lab16_16;
                    }
                    bra = cursor;
                    slice_del();
                }
                lab16_16: ;
                ket = cursor;
                among_var = find_among_b(a_2);
                if (among_var == 0)
                {
                    goto lab15_15;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("ss");
                        break;
                    case 2:
                        {
                            int v_11 = limit - cursor;
                            {
                                {
                                    int c = cursor - 2;
                                    if (c < limit_backward)
                                    {
                                        goto lab18_18;
                                    }
                                    cursor = c;
                                }
                                slice_from("i");
                                goto lab17_17;
                            }
                            lab18_18: ;
                            cursor = limit - v_11;
                            slice_from("ie");
                        }
                        lab17_17: ;
                        break;
                    case 3:
                        if (cursor <= limit_backward)
                        {
                            goto lab15_15;
                        }
                        cursor--;
                        if (!go_out_grouping_b(g_v, 97, 121))
                        {
                            goto lab15_15;
                        }
                        cursor--;
                        slice_del();
                        break;
                }
            }
            lab15_15: ;
            cursor = limit - v_9;
            int v_12 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_5);
                bra = cursor;
                {
                    int v_13 = limit - cursor;
                    {
                        switch (among_var)
                        {
                            case 1:
                                int v_14 = limit - cursor;
                                {
                                    if (I_p1 > cursor)
                                    {
                                        goto lab22_22;
                                    }
                                    {
                                        int v_15 = limit - cursor;
                                        {
                                            if (find_among_b(a_3) == 0)
                                            {
                                                goto lab24_24;
                                            }
                                            if (cursor > limit_backward)
                                            {
                                                goto lab24_24;
                                            }
                                            goto lab23_23;
                                        }
                                        lab24_24: ;
                                        cursor = limit - v_15;
                                        slice_from("ee");
                                    }
                                    lab23_23: ;
                                }
                                lab22_22: ;
                                cursor = limit - v_14;
                                break;
                            case 2:
                                goto lab21_21;
                            case 3:
                                among_var = find_among_b(a_4);
                                if (among_var == 0)
                                {
                                    goto lab21_21;
                                }
                                switch (among_var)
                                {
                                    case 1:
                                        int v_16 = limit - cursor;
                                        if (!(out_grouping_b(g_v, 97, 121)))
                                        {
                                            goto lab21_21;
                                        }
                                        if (cursor > limit_backward)
                                        {
                                            goto lab21_21;
                                        }
                                        cursor = limit - v_16;
                                        bra = cursor;
                                        slice_from("ie");
                                        break;
                                    case 2:
                                        if (cursor > limit_backward)
                                        {
                                            goto lab21_21;
                                        }
                                        break;
                                }
                                break;
                        }
                        goto lab20_20;
                    }
                    lab21_21: ;
                    cursor = limit - v_13;
                    int v_17 = limit - cursor;
                    if (!go_out_grouping_b(g_v, 97, 121))
                    {
                        goto lab19_19;
                    }
                    cursor--;
                    cursor = limit - v_17;
                    slice_del();
                    ket = cursor;
                    bra = cursor;
                    int v_18 = limit - cursor;
                    among_var = find_among_b(a_6);
                    switch (among_var)
                    {
                        case 1:
                            slice_from("e");
                            goto lab19_19;
                        case 2:
                            {
                                int v_19 = limit - cursor;
                                {
                                    if (!(in_grouping_b(g_aeo, 97, 111)))
                                    {
                                        goto lab25_25;
                                    }
                                    if (cursor > limit_backward)
                                    {
                                        goto lab25_25;
                                    }
                                    goto lab19_19;
                                }
                                lab25_25: ;
                                cursor = limit - v_19;
                            }
                            break;
                        case 3:
                            if (cursor != I_p1)
                            {
                                goto lab19_19;
                            }
                            int v_20 = limit - cursor;
                            if (!r_shortv())
                            {
                                goto lab19_19;
                            }
                            cursor = limit - v_20;
                            slice_from("e");
                            goto lab19_19;
                    }
                    cursor = limit - v_18;
                    ket = cursor;
                    if (cursor <= limit_backward)
                    {
                        goto lab19_19;
                    }
                    cursor--;
                    bra = cursor;
                    slice_del();
                }
                lab20_20: ;
            }
            lab19_19: ;
            cursor = limit - v_12;
            int v_21 = limit - cursor;
            {
                ket = cursor;
                {
                    {
                        if (!(eq_s_b("y")))
                        {
                            goto lab28_28;
                        }
                        goto lab27_27;
                    }
                    lab28_28: ;
                    if (!(eq_s_b("Y")))
                    {
                        goto lab26_26;
                    }
                }
                lab27_27: ;
                bra = cursor;
                if (!(out_grouping_b(g_v, 97, 121)))
                {
                    goto lab26_26;
                }
                if (cursor <= limit_backward)
                {
                    goto lab26_26;
                }
                slice_from("i");
            }
            lab26_26: ;
            cursor = limit - v_21;
            int v_22 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_7);
                if (among_var == 0)
                {
                    goto lab29_29;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab29_29;
                }
                switch (among_var)
                {
                    case 1:
                        slice_from("tion");
                        break;
                    case 2:
                        slice_from("ence");
                        break;
                    case 3:
                        slice_from("ance");
                        break;
                    case 4:
                        slice_from("able");
                        break;
                    case 5:
                        slice_from("ent");
                        break;
                    case 6:
                        slice_from("ize");
                        break;
                    case 7:
                        slice_from("ate");
                        break;
                    case 8:
                        slice_from("al");
                        break;
                    case 9:
                        slice_from("ful");
                        break;
                    case 10:
                        slice_from("ous");
                        break;
                    case 11:
                        slice_from("ive");
                        break;
                    case 12:
                        slice_from("ble");
                        break;
                    case 13:
                        slice_from("og");
                        break;
                    case 14:
                        if (!(eq_s_b("l")))
                        {
                            goto lab29_29;
                        }
                        slice_from("og");
                        break;
                    case 15:
                        slice_from("less");
                        break;
                    case 16:
                        if (!(in_grouping_b(g_valid_LI, 99, 116)))
                        {
                            goto lab29_29;
                        }
                        slice_del();
                        break;
                }
            }
            lab29_29: ;
            cursor = limit - v_22;
            int v_23 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_8);
                if (among_var == 0)
                {
                    goto lab30_30;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab30_30;
                }
                switch (among_var)
                {
                    case 1:
                        slice_from("tion");
                        break;
                    case 2:
                        slice_from("ate");
                        break;
                    case 3:
                        slice_from("al");
                        break;
                    case 4:
                        slice_from("ic");
                        break;
                    case 5:
                        slice_del();
                        break;
                    case 6:
                        if (I_p2 > cursor)
                        {
                            goto lab30_30;
                        }
                        slice_del();
                        break;
                }
            }
            lab30_30: ;
            cursor = limit - v_23;
            int v_24 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_9);
                if (among_var == 0)
                {
                    goto lab31_31;
                }
                bra = cursor;
                if (I_p2 > cursor)
                {
                    goto lab31_31;
                }
                switch (among_var)
                {
                    case 1:
                        {
                            {
                                if (!(eq_s_b("s")))
                                {
                                    goto lab33_33;
                                }
                                goto lab32_32;
                            }
                            lab33_33: ;
                            if (!(eq_s_b("t")))
                            {
                                goto lab31_31;
                            }
                        }
                        lab32_32: ;
                        break;
                }
                slice_del();
            }
            lab31_31: ;
            cursor = limit - v_24;
            int v_25 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_10);
                if (among_var == 0)
                {
                    goto lab34_34;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        {
                            {
                                if (I_p2 > cursor)
                                {
                                    goto lab36_36;
                                }
                                goto lab35_35;
                            }
                            lab36_36: ;
                            if (I_p1 > cursor)
                            {
                                goto lab34_34;
                            }
                            {
                                int v_26 = limit - cursor;
                                {
                                    if (!r_shortv())
                                    {
                                        goto lab37_37;
                                    }
                                    goto lab34_34;
                                }
                                lab37_37: ;
                                cursor = limit - v_26;
                            }
                        }
                        lab35_35: ;
                        break;
                    case 2:
                        if (I_p2 > cursor)
                        {
                            goto lab34_34;
                        }
                        if (!(eq_s_b("l")))
                        {
                            goto lab34_34;
                        }
                        break;
                }
                slice_del();
            }
            lab34_34: ;
            cursor = limit - v_25;
            cursor = limit_backward;
            int v_27 = cursor;
            {
                if (!B_Y_found)
                {
                    goto lab38_38;
                }
                while (true)
                {
                    int v_28 = cursor;
                    {
                        while (true)
                        {
                            int v_29 = cursor;
                            {
                                bra = cursor;
                                if (!(eq_s("Y")))
                                {
                                    goto lab41_41;
                                }
                                ket = cursor;
                                cursor = v_29;
                                goto golab40_40;
                            }
                            lab41_41: ;
                            cursor = v_29;
                            if (cursor >= limit)
                            {
                                goto lab39_39;
                            }
                            cursor++;
                        }
                        golab40_40: ;
                        slice_from("y");
                        continue;
                    }
                    lab39_39: ;
                    cursor = v_28;
                    break;
                }
            }
            lab38_38: ;
            cursor = v_27;
        }
        lab0_0: ;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is EnglishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(EnglishStemmer).FullName!.GetHashCode();
    }
}
