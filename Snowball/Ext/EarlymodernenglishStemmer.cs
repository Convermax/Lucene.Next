// Generated from earlymodernenglish.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class EarlymodernenglishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("", -1, 4),
        new Among("\u00E6", 0, 1),
        new Among("\u0153", 0, 2),
        new Among("\u017F", 0, 3)
    };

    private static readonly Among[] a_1 =
    {
        new Among("o'er", -1, 1),
        new Among("t'", -1, 2),
        new Among("th'", -1, 2)
    };

    private static readonly Among[] a_2 =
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

    private static readonly Among[] a_3 =
    {
        new Among("'", -1, -1),
        new Among("'s'", 0, -1),
        new Among("'s", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("ied", -1, 2),
        new Among("lie", -1, 5),
        new Among("e'er", -1, 4),
        new Among("s", -1, 3),
        new Among("ies", 3, 2),
        new Among("sses", 3, 1),
        new Among("ss", 3, -1),
        new Among("us", 3, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("succ", -1, -1),
        new Among("proc", -1, -1),
        new Among("exc", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("even", -1, 2),
        new Among("cann", -1, 2),
        new Among("inn", -1, 2),
        new Among("earr", -1, 2),
        new Among("herr", -1, 2),
        new Among("out", -1, 2),
        new Among("y", -1, 1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("", -1, -1),
        new Among("'d", 0, 2),
        new Among("ed", 0, 2),
        new Among("eed", 2, 1),
        new Among("ing", 0, 3),
        new Among("eth", 0, 2),
        new Among("'t", 0, 2),
        new Among("'st", 0, 2),
        new Among("'dst", 0, 2),
        new Among("edst", 0, 2),
        new Among("est", 0, 2),
        new Among("'dly", 0, 2),
        new Among("edly", 0, 2),
        new Among("eedly", 12, 1),
        new Among("ingly", 0, 2)
    };

    private static readonly Among[] a_8 =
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

    private static readonly Among[] a_9 =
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

    private static readonly Among[] a_10 =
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

    private static readonly Among[] a_11 =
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

    private static readonly Among[] a_12 =
    {
        new Among("'nd", -1, 3),
        new Among("e", -1, 1),
        new Among("'li", -1, 6),
        new Among("'ri", -1, 5),
        new Among("l", -1, 2),
        new Among("'n", -1, 3),
        new Among("'r", -1, 4),
        new Among("'rous", -1, 4)
    };

    private static readonly Among[] a_13 =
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
                among_var = find_among(a_13);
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
                int v_2 = cursor;
                {
                    while (true)
                    {
                        int v_3 = cursor;
                        {
                            bra = cursor;
                            among_var = find_among(a_0);
                            ket = cursor;
                            switch (among_var)
                            {
                                case 1:
                                    slice_from("ae");
                                    break;
                                case 2:
                                    slice_from("oe");
                                    break;
                                case 3:
                                    slice_from("s");
                                    break;
                                case 4:
                                    if (cursor >= limit)
                                    {
                                        goto lab6_6;
                                    }
                                    cursor++;
                                    break;
                            }
                            continue;
                        }
                        lab6_6: ;
                        cursor = v_3;
                        break;
                    }
                }
                cursor = v_2;
                B_Y_found = false;
                int v_4 = cursor;
                {
                    bra = cursor;
                    if (!(eq_s("'")))
                    {
                        goto lab7_7;
                    }
                    ket = cursor;
                    slice_del();
                }
                lab7_7: ;
                cursor = v_4;
                int v_5 = cursor;
                {
                    bra = cursor;
                    if (!(eq_s("y")))
                    {
                        goto lab8_8;
                    }
                    ket = cursor;
                    slice_from("Y");
                    B_Y_found = true;
                }
                lab8_8: ;
                cursor = v_5;
                int v_6 = cursor;
                {
                    while (true)
                    {
                        int v_7 = cursor;
                        {
                            while (true)
                            {
                                int v_8 = cursor;
                                {
                                    if (!(in_grouping(g_v, 97, 121)))
                                    {
                                        goto lab12_12;
                                    }
                                    bra = cursor;
                                    if (!(eq_s("y")))
                                    {
                                        goto lab12_12;
                                    }
                                    ket = cursor;
                                    cursor = v_8;
                                    goto golab11_11;
                                }
                                lab12_12: ;
                                cursor = v_8;
                                if (cursor >= limit)
                                {
                                    goto lab10_10;
                                }
                                cursor++;
                            }
                            golab11_11: ;
                            slice_from("Y");
                            B_Y_found = true;
                            continue;
                        }
                        lab10_10: ;
                        cursor = v_7;
                        break;
                    }
                }
                cursor = v_6;
            }
            int v_9 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_1);
                if (among_var == 0)
                {
                    goto lab13_13;
                }
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("over");
                        break;
                    case 2:
                        if (cursor >= limit)
                        {
                            goto lab13_13;
                        }
                        slice_del();
                        break;
                }
            }
            lab13_13: ;
            cursor = v_9;
            {
                I_p1 = limit;
                I_p2 = limit;
                int v_10 = cursor;
                {
                    {
                        int v_11 = cursor;
                        {
                            if (find_among(a_2) == 0)
                            {
                                goto lab17_17;
                            }
                            goto lab16_16;
                        }
                        lab17_17: ;
                        cursor = v_11;
                        if (!go_out_grouping(g_v, 97, 121))
                        {
                            goto lab15_15;
                        }
                        cursor++;
                        if (!go_in_grouping(g_v, 97, 121))
                        {
                            goto lab15_15;
                        }
                        cursor++;
                    }
                    lab16_16: ;
                    I_p1 = cursor;
                    if (!go_out_grouping(g_v, 97, 121))
                    {
                        goto lab15_15;
                    }
                    cursor++;
                    if (!go_in_grouping(g_v, 97, 121))
                    {
                        goto lab15_15;
                    }
                    cursor++;
                    I_p2 = cursor;
                }
                lab15_15: ;
                cursor = v_10;
            }
            limit_backward = cursor;
            cursor = limit;
            int v_12 = limit - cursor;
            {
                int v_13 = limit - cursor;
                {
                    ket = cursor;
                    if (find_among_b(a_3) == 0)
                    {
                        cursor = limit - v_13;
                        goto lab19_19;
                    }
                    bra = cursor;
                    slice_del();
                }
                lab19_19: ;
                ket = cursor;
                among_var = find_among_b(a_4);
                if (among_var == 0)
                {
                    goto lab18_18;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("ss");
                        break;
                    case 2:
                        {
                            int v_14 = limit - cursor;
                            {
                                {
                                    int c = cursor - 2;
                                    if (c < limit_backward)
                                    {
                                        goto lab21_21;
                                    }
                                    cursor = c;
                                }
                                slice_from("i");
                                goto lab20_20;
                            }
                            lab21_21: ;
                            cursor = limit - v_14;
                            slice_from("ie");
                        }
                        lab20_20: ;
                        break;
                    case 3:
                        if (cursor <= limit_backward)
                        {
                            goto lab18_18;
                        }
                        cursor--;
                        if (!go_out_grouping_b(g_v, 97, 121))
                        {
                            goto lab18_18;
                        }
                        cursor--;
                        slice_del();
                        break;
                    case 4:
                        slice_from("ever");
                        break;
                    case 5:
                        if (I_p1 > cursor)
                        {
                            goto lab18_18;
                        }
                        slice_from("ly");
                        break;
                }
            }
            lab18_18: ;
            cursor = limit - v_12;
            int v_15 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_7);
                bra = cursor;
                {
                    int v_16 = limit - cursor;
                    {
                        switch (among_var)
                        {
                            case 1:
                                int v_17 = limit - cursor;
                                {
                                    if (I_p1 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    {
                                        int v_18 = limit - cursor;
                                        {
                                            if (find_among_b(a_5) == 0)
                                            {
                                                goto lab27_27;
                                            }
                                            if (cursor > limit_backward)
                                            {
                                                goto lab27_27;
                                            }
                                            goto lab26_26;
                                        }
                                        lab27_27: ;
                                        cursor = limit - v_18;
                                        slice_from("ee");
                                    }
                                    lab26_26: ;
                                }
                                lab25_25: ;
                                cursor = limit - v_17;
                                break;
                            case 2:
                                goto lab24_24;
                            case 3:
                                among_var = find_among_b(a_6);
                                if (among_var == 0)
                                {
                                    goto lab24_24;
                                }
                                switch (among_var)
                                {
                                    case 1:
                                        int v_19 = limit - cursor;
                                        if (!(out_grouping_b(g_v, 97, 121)))
                                        {
                                            goto lab24_24;
                                        }
                                        if (cursor > limit_backward)
                                        {
                                            goto lab24_24;
                                        }
                                        cursor = limit - v_19;
                                        bra = cursor;
                                        slice_from("ie");
                                        break;
                                    case 2:
                                        if (cursor > limit_backward)
                                        {
                                            goto lab24_24;
                                        }
                                        break;
                                }
                                break;
                        }
                        goto lab23_23;
                    }
                    lab24_24: ;
                    cursor = limit - v_16;
                    int v_20 = limit - cursor;
                    if (!go_out_grouping_b(g_v, 97, 121))
                    {
                        goto lab22_22;
                    }
                    cursor--;
                    cursor = limit - v_20;
                    slice_del();
                    ket = cursor;
                    bra = cursor;
                    int v_21 = limit - cursor;
                    among_var = find_among_b(a_8);
                    switch (among_var)
                    {
                        case 1:
                            slice_from("e");
                            goto lab22_22;
                        case 2:
                            {
                                int v_22 = limit - cursor;
                                {
                                    if (!(in_grouping_b(g_aeo, 97, 111)))
                                    {
                                        goto lab28_28;
                                    }
                                    if (cursor > limit_backward)
                                    {
                                        goto lab28_28;
                                    }
                                    goto lab22_22;
                                }
                                lab28_28: ;
                                cursor = limit - v_22;
                            }
                            break;
                        case 3:
                            if (cursor != I_p1)
                            {
                                goto lab22_22;
                            }
                            int v_23 = limit - cursor;
                            if (!r_shortv())
                            {
                                goto lab22_22;
                            }
                            cursor = limit - v_23;
                            slice_from("e");
                            goto lab22_22;
                    }
                    cursor = limit - v_21;
                    ket = cursor;
                    if (cursor <= limit_backward)
                    {
                        goto lab22_22;
                    }
                    cursor--;
                    bra = cursor;
                    slice_del();
                }
                lab23_23: ;
            }
            lab22_22: ;
            cursor = limit - v_15;
            int v_24 = limit - cursor;
            {
                ket = cursor;
                {
                    {
                        if (!(eq_s_b("y")))
                        {
                            goto lab31_31;
                        }
                        goto lab30_30;
                    }
                    lab31_31: ;
                    if (!(eq_s_b("Y")))
                    {
                        goto lab29_29;
                    }
                }
                lab30_30: ;
                bra = cursor;
                if (!(out_grouping_b(g_v, 97, 121)))
                {
                    goto lab29_29;
                }
                if (cursor <= limit_backward)
                {
                    goto lab29_29;
                }
                slice_from("i");
            }
            lab29_29: ;
            cursor = limit - v_24;
            int v_25 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_9);
                if (among_var == 0)
                {
                    goto lab32_32;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab32_32;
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
                            goto lab32_32;
                        }
                        slice_from("og");
                        break;
                    case 15:
                        slice_from("less");
                        break;
                    case 16:
                        if (!(in_grouping_b(g_valid_LI, 99, 116)))
                        {
                            goto lab32_32;
                        }
                        slice_del();
                        break;
                }
            }
            lab32_32: ;
            cursor = limit - v_25;
            int v_26 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_10);
                if (among_var == 0)
                {
                    goto lab33_33;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab33_33;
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
                            goto lab33_33;
                        }
                        slice_del();
                        break;
                }
            }
            lab33_33: ;
            cursor = limit - v_26;
            int v_27 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_11);
                if (among_var == 0)
                {
                    goto lab34_34;
                }
                bra = cursor;
                if (I_p2 > cursor)
                {
                    goto lab34_34;
                }
                switch (among_var)
                {
                    case 1:
                        {
                            {
                                if (!(eq_s_b("s")))
                                {
                                    goto lab36_36;
                                }
                                goto lab35_35;
                            }
                            lab36_36: ;
                            if (!(eq_s_b("t")))
                            {
                                goto lab34_34;
                            }
                        }
                        lab35_35: ;
                        break;
                }
                slice_del();
            }
            lab34_34: ;
            cursor = limit - v_27;
            int v_28 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_12);
                if (among_var == 0)
                {
                    goto lab37_37;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        {
                            {
                                if (I_p2 > cursor)
                                {
                                    goto lab39_39;
                                }
                                goto lab38_38;
                            }
                            lab39_39: ;
                            if (I_p1 > cursor)
                            {
                                goto lab37_37;
                            }
                            {
                                int v_29 = limit - cursor;
                                {
                                    if (!r_shortv())
                                    {
                                        goto lab40_40;
                                    }
                                    goto lab37_37;
                                }
                                lab40_40: ;
                                cursor = limit - v_29;
                            }
                        }
                        lab38_38: ;
                        slice_del();
                        break;
                    case 2:
                        if (I_p2 > cursor)
                        {
                            goto lab37_37;
                        }
                        if (!(eq_s_b("l")))
                        {
                            goto lab37_37;
                        }
                        slice_del();
                        break;
                    case 3:
                        slice_from("en");
                        break;
                    case 4:
                        slice_from("er");
                        break;
                    case 5:
                        slice_from("eri");
                        break;
                    case 6:
                        slice_from("ili");
                        break;
                }
            }
            lab37_37: ;
            cursor = limit - v_28;
            cursor = limit_backward;
            int v_30 = cursor;
            {
                if (!B_Y_found)
                {
                    goto lab41_41;
                }
                while (true)
                {
                    int v_31 = cursor;
                    {
                        while (true)
                        {
                            int v_32 = cursor;
                            {
                                bra = cursor;
                                if (!(eq_s("Y")))
                                {
                                    goto lab44_44;
                                }
                                ket = cursor;
                                cursor = v_32;
                                goto golab43_43;
                            }
                            lab44_44: ;
                            cursor = v_32;
                            if (cursor >= limit)
                            {
                                goto lab42_42;
                            }
                            cursor++;
                        }
                        golab43_43: ;
                        slice_from("y");
                        continue;
                    }
                    lab42_42: ;
                    cursor = v_31;
                    break;
                }
            }
            lab41_41: ;
            cursor = v_30;
        }
        lab0_0: ;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is EarlymodernenglishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(EarlymodernenglishStemmer).FullName!.GetHashCode();
    }
}
