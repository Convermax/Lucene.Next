// Generated from azerbaijani.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class AzerbaijaniStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("qaraba\u011F", -1, -1),
        new Among("t\u00FCrkiy\u0259", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("y", -1, 2),
        new Among("\u011F", -1, 1)
    };

    private static readonly char[] g_vowel =
    {
        (char)17, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)32, (char)8, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)1
    };

    private static readonly char[] g_back_vowel =
    {
        (char)1, (char)64, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1
    };

    private static readonly char[] g_front_vowel =
    {
        (char)17, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)130, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)16
    };

    private static readonly char[] g_ai_vowel =
    {
        (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1
    };

    private static readonly char[] g_ei_vowel =
    {
        (char)17, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)16
    };

    private static readonly char[] g_ou_vowel = { (char)65 };

    private static readonly char[] g_round_front_vowel = { (char)65 };

    private static readonly char[] g_n_buffer_vowel =
    {
        (char)17, (char)0, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)130, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)16
    };

    private static readonly char[] g_soft_vowel =
    {
        (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1
    };
    private int I_p5;
    private int I_p4;

    private bool r_n_buffer()
    {
        {
            {
                if (!(in_grouping_b(g_n_buffer_vowel, 101, 601)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("ya")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_possible_buffer()
    {
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("s")))
                {
                    goto lab1_1;
                }
                if (!(in_grouping_b(g_vowel, 97, 601)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(eq_s_b("y")))
                {
                    goto lab2_2;
                }
                if (!(in_grouping_b(g_vowel, 97, 601)))
                {
                    goto lab2_2;
                }
                goto lab0_0;
            }
            lab2_2: ;
            cursor = limit - v_1;
            if (!(eq_s_b("n")))
            {
                return false;
            }
            if (!r_n_buffer())
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_R_one()
    {
        {
            int v_1 = limit - cursor;
            {
                int v_2 = limit - cursor;
                if (!r_possible_buffer())
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                if (I_p5 > cursor)
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                int v_3 = limit - cursor;
                {
                    int v_4 = limit - cursor;
                    if (!r_possible_buffer())
                    {
                        goto lab2_2;
                    }
                    cursor = limit - v_4;
                    return false;
                }
                lab2_2: ;
                cursor = limit - v_3;
            }
            if (I_p4 > cursor)
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_A()
    {
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("a")))
                {
                    goto lab1_1;
                }
                int v_2 = limit - cursor;
                if (!go_out_grouping_b(g_vowel, 97, 601))
                {
                    goto lab1_1;
                }
                if (!(in_grouping_b(g_back_vowel, 97, 305)))
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            if (!(eq_s_b("\u0259")))
            {
                return false;
            }
            int v_3 = limit - cursor;
            if (!go_out_grouping_b(g_vowel, 97, 601))
            {
                return false;
            }
            if (!(in_grouping_b(g_front_vowel, 101, 601)))
            {
                return false;
            }
            cursor = limit - v_3;
        }
        lab0_0: ;
        return true;
    }

    private bool r_I()
    {
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("\u0131")))
                {
                    goto lab1_1;
                }
                int v_2 = limit - cursor;
                if (!go_out_grouping_b(g_vowel, 97, 601))
                {
                    goto lab1_1;
                }
                if (!(in_grouping_b(g_ai_vowel, 97, 305)))
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(eq_s_b("i")))
                {
                    goto lab2_2;
                }
                int v_3 = limit - cursor;
                if (!go_out_grouping_b(g_vowel, 97, 601))
                {
                    goto lab2_2;
                }
                if (!(in_grouping_b(g_ei_vowel, 101, 601)))
                {
                    goto lab2_2;
                }
                cursor = limit - v_3;
                goto lab0_0;
            }
            lab2_2: ;
            cursor = limit - v_1;
            {
                if (!(eq_s_b("u")))
                {
                    goto lab3_3;
                }
                int v_4 = limit - cursor;
                if (!go_out_grouping_b(g_vowel, 97, 601))
                {
                    goto lab3_3;
                }
                if (!(in_grouping_b(g_ou_vowel, 111, 117)))
                {
                    goto lab3_3;
                }
                cursor = limit - v_4;
                goto lab0_0;
            }
            lab3_3: ;
            cursor = limit - v_1;
            if (!(eq_s_b("\u00FC")))
            {
                return false;
            }
            int v_5 = limit - cursor;
            if (!go_out_grouping_b(g_vowel, 97, 601))
            {
                return false;
            }
            if (!(in_grouping_b(g_round_front_vowel, 246, 252)))
            {
                return false;
            }
            cursor = limit - v_5;
        }
        lab0_0: ;
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_vowel_ending;
        int I_protect;
        int I_p2;
        {
            int v_1 = cursor;
            {
                bra = cursor;
                if (!(eq_s("\u0131")))
                {
                    goto lab1_1;
                }
                ket = cursor;
                slice_from("i");
            }
            lab1_1: ;
            cursor = v_1;
            int v_2 = cursor;
            {
                while (true)
                {
                    int v_3 = cursor;
                    {
                        while (true)
                        {
                            int v_4 = cursor;
                            {
                                if (!(eq_s("i")))
                                {
                                    goto lab5_5;
                                }
                                bra = cursor;
                                if (!(eq_s("\u0307")))
                                {
                                    goto lab5_5;
                                }
                                ket = cursor;
                                slice_del();
                                cursor = v_4;
                                goto golab4_4;
                            }
                            lab5_5: ;
                            cursor = v_4;
                            if (cursor >= limit)
                            {
                                goto lab3_3;
                            }
                            cursor++;
                        }
                        golab4_4: ;
                        continue;
                    }
                    lab3_3: ;
                    cursor = v_3;
                    break;
                }
            }
            cursor = v_2;
        }
        B_vowel_ending = false;
        int v_5 = cursor;
        for (int v_6 = 2; v_6 > 0; v_6--)
        {
            if (!go_out_grouping(g_vowel, 97, 601))
            {
                return false;
            }
            cursor++;
        }
        cursor = v_5;
        {
            I_p2 = limit;
            I_p4 = limit;
            I_p5 = limit;
            int v_7 = cursor;
            {
                {
                    int c = cursor + 2;
                    if (c > limit)
                    {
                        goto lab7_7;
                    }
                    cursor = c;
                }
                I_p2 = cursor;
            }
            lab7_7: ;
            cursor = v_7;
            int v_8 = cursor;
            {
                {
                    int c = cursor + 4;
                    if (c > limit)
                    {
                        goto lab8_8;
                    }
                    cursor = c;
                }
                I_p4 = cursor;
            }
            lab8_8: ;
            cursor = v_8;
            int v_9 = cursor;
            {
                {
                    int c = cursor + 5;
                    if (c > limit)
                    {
                        goto lab9_9;
                    }
                    cursor = c;
                }
                I_p5 = cursor;
            }
            lab9_9: ;
            cursor = v_9;
            I_protect = 0;
            int v_10 = cursor;
            {
                if (find_among(a_0) == 0)
                {
                    goto lab10_10;
                }
                I_protect = cursor;
            }
            lab10_10: ;
            cursor = v_10;
            {
                if (I_p2 >= I_protect)
                {
                    goto lab11_11;
                }
                I_p2 = I_protect;
            }
            lab11_11: ;
            {
                if (I_p4 >= I_protect)
                {
                    goto lab12_12;
                }
                I_p4 = I_protect;
            }
            lab12_12: ;
            {
                if (I_p5 >= I_protect)
                {
                    goto lab13_13;
                }
                I_p5 = I_protect;
            }
            lab13_13: ;
        }
        limit_backward = cursor;
        cursor = limit;
        {
            int v_11 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("r")))
                {
                    goto lab15_15;
                }
                if (!r_I())
                {
                    goto lab15_15;
                }
                if (!(eq_s_b("d")))
                {
                    goto lab15_15;
                }
                if (I_p2 > cursor)
                {
                    goto lab15_15;
                }
                bra = cursor;
                slice_del();
                B_vowel_ending = false;
            }
            lab15_15: ;
            cursor = limit - v_11;
            int v_12 = limit - cursor;
            {
                ket = cursor;
                {
                    int v_13 = limit - cursor;
                    {
                        if (!(eq_s_b("k\u0131")))
                        {
                            goto lab18_18;
                        }
                        int v_14 = limit - cursor;
                        if (!(eq_s_b("da")))
                        {
                            goto lab18_18;
                        }
                        cursor = limit - v_14;
                        goto lab17_17;
                    }
                    lab18_18: ;
                    cursor = limit - v_13;
                    if (!(eq_s_b("ki")))
                    {
                        goto lab16_16;
                    }
                    int v_15 = limit - cursor;
                    if (!(eq_s_b("d\u0259")))
                    {
                        goto lab16_16;
                    }
                    cursor = limit - v_15;
                }
                lab17_17: ;
                bra = cursor;
                slice_del();
                B_vowel_ending = false;
            }
            lab16_16: ;
            cursor = limit - v_12;
            int v_16 = limit - cursor;
            {
                {
                    int v_17 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_18 = limit - cursor;
                            {
                                if (!(eq_s_b("n")))
                                {
                                    goto lab23_23;
                                }
                                if (!r_A())
                                {
                                    goto lab23_23;
                                }
                                if (!(eq_s_b("nd")))
                                {
                                    goto lab23_23;
                                }
                                goto lab22_22;
                            }
                            lab23_23: ;
                            cursor = limit - v_18;
                            {
                                if (!r_A())
                                {
                                    goto lab24_24;
                                }
                                if (!(eq_s_b("nd")))
                                {
                                    goto lab24_24;
                                }
                                goto lab22_22;
                            }
                            lab24_24: ;
                            cursor = limit - v_18;
                            {
                                if (!(eq_s_b("n")))
                                {
                                    goto lab25_25;
                                }
                                if (!r_I())
                                {
                                    goto lab25_25;
                                }
                                if (!(eq_s_b("n")))
                                {
                                    goto lab25_25;
                                }
                                goto lab22_22;
                            }
                            lab25_25: ;
                            cursor = limit - v_18;
                            {
                                if (!r_A())
                                {
                                    goto lab26_26;
                                }
                                if (!(eq_s_b("n")))
                                {
                                    goto lab26_26;
                                }
                                goto lab22_22;
                            }
                            lab26_26: ;
                            cursor = limit - v_18;
                            if (!r_I())
                            {
                                goto lab21_21;
                            }
                            if (!(eq_s_b("n")))
                            {
                                goto lab21_21;
                            }
                        }
                        lab22_22: ;
                        bra = cursor;
                        int v_19 = limit - cursor;
                        {
                            int v_20 = limit - cursor;
                            {
                                if (!r_I())
                                {
                                    goto lab28_28;
                                }
                                if (!(eq_s_b("r")))
                                {
                                    goto lab28_28;
                                }
                                if (!r_A())
                                {
                                    goto lab28_28;
                                }
                                if (!(eq_s_b("l")))
                                {
                                    goto lab28_28;
                                }
                                goto lab27_27;
                            }
                            lab28_28: ;
                            cursor = limit - v_20;
                            if (!r_I())
                            {
                                goto lab21_21;
                            }
                            {
                                int v_21 = limit - cursor;
                                {
                                    if (!(eq_s_b("s")))
                                    {
                                        goto lab30_30;
                                    }
                                    int v_22 = limit - cursor;
                                    if (!(in_grouping_b(g_vowel, 97, 601)))
                                    {
                                        goto lab30_30;
                                    }
                                    cursor = limit - v_22;
                                    goto lab29_29;
                                }
                                lab30_30: ;
                                cursor = limit - v_21;
                                int v_23 = limit - cursor;
                                if (!(out_grouping_b(g_vowel, 97, 601)))
                                {
                                    goto lab21_21;
                                }
                                cursor = limit - v_23;
                            }
                            lab29_29: ;
                            if (I_p2 > cursor)
                            {
                                goto lab21_21;
                            }
                        }
                        lab27_27: ;
                        cursor = limit - v_19;
                        slice_del();
                        B_vowel_ending = false;
                        goto lab20_20;
                    }
                    lab21_21: ;
                    cursor = limit - v_17;
                    {
                        ket = cursor;
                        {
                            int v_24 = limit - cursor;
                            {
                                if (!(eq_s_b("n")))
                                {
                                    goto lab33_33;
                                }
                                if (!r_A())
                                {
                                    goto lab33_33;
                                }
                                if (!(eq_s_b("d")))
                                {
                                    goto lab33_33;
                                }
                                if (I_p2 > cursor)
                                {
                                    goto lab33_33;
                                }
                                goto lab32_32;
                            }
                            lab33_33: ;
                            cursor = limit - v_24;
                            {
                                if (!r_A())
                                {
                                    goto lab34_34;
                                }
                                if (!(eq_s_b("d")))
                                {
                                    goto lab34_34;
                                }
                                if (I_p2 > cursor)
                                {
                                    goto lab34_34;
                                }
                                goto lab32_32;
                            }
                            lab34_34: ;
                            cursor = limit - v_24;
                            {
                                if (!r_A())
                                {
                                    goto lab35_35;
                                }
                                if (!(eq_s_b("l")))
                                {
                                    goto lab35_35;
                                }
                                {
                                    int v_25 = limit - cursor;
                                    {
                                        if (!(eq_s_b("y")))
                                        {
                                            goto lab37_37;
                                        }
                                        int v_26 = limit - cursor;
                                        if (!(in_grouping_b(g_vowel, 97, 601)))
                                        {
                                            goto lab37_37;
                                        }
                                        cursor = limit - v_26;
                                        if (I_p4 > cursor)
                                        {
                                            goto lab37_37;
                                        }
                                        goto lab36_36;
                                    }
                                    lab37_37: ;
                                    cursor = limit - v_25;
                                    int v_27 = limit - cursor;
                                    if (!(out_grouping_b(g_vowel, 97, 601)))
                                    {
                                        goto lab35_35;
                                    }
                                    cursor = limit - v_27;
                                    if (I_p4 > cursor)
                                    {
                                        goto lab35_35;
                                    }
                                }
                                lab36_36: ;
                                goto lab32_32;
                            }
                            lab35_35: ;
                            cursor = limit - v_24;
                            {
                                if (!(eq_s_b("n")))
                                {
                                    goto lab38_38;
                                }
                                if (!r_I())
                                {
                                    goto lab38_38;
                                }
                                if (!(eq_s_b("n")))
                                {
                                    goto lab38_38;
                                }
                                int v_28 = limit - cursor;
                                if (!r_n_buffer())
                                {
                                    goto lab38_38;
                                }
                                cursor = limit - v_28;
                                if (I_p4 > cursor)
                                {
                                    goto lab38_38;
                                }
                                goto lab32_32;
                            }
                            lab38_38: ;
                            cursor = limit - v_24;
                            {
                                if (!r_A())
                                {
                                    goto lab39_39;
                                }
                                if (!(eq_s_b("y")))
                                {
                                    goto lab39_39;
                                }
                                int v_29 = limit - cursor;
                                if (!(in_grouping_b(g_vowel, 97, 601)))
                                {
                                    goto lab39_39;
                                }
                                cursor = limit - v_29;
                                if (I_p4 > cursor)
                                {
                                    goto lab39_39;
                                }
                                goto lab32_32;
                            }
                            lab39_39: ;
                            cursor = limit - v_24;
                            if (!r_I())
                            {
                                goto lab31_31;
                            }
                            if (!(eq_s_b("n")))
                            {
                                goto lab31_31;
                            }
                            int v_30 = limit - cursor;
                            if (!r_n_buffer())
                            {
                                goto lab31_31;
                            }
                            cursor = limit - v_30;
                            if (I_p4 > cursor)
                            {
                                goto lab31_31;
                            }
                        }
                        lab32_32: ;
                        bra = cursor;
                        slice_del();
                        B_vowel_ending = false;
                        goto lab20_20;
                    }
                    lab31_31: ;
                    cursor = limit - v_17;
                    ket = cursor;
                    {
                        int v_31 = limit - cursor;
                        {
                            if (!(eq_s_b("n")))
                            {
                                goto lab41_41;
                            }
                            if (!r_I())
                            {
                                goto lab41_41;
                            }
                            int v_32 = limit - cursor;
                            if (!(out_grouping_b(g_vowel, 97, 601)))
                            {
                                goto lab41_41;
                            }
                            cursor = limit - v_32;
                            if (I_p4 > cursor)
                            {
                                goto lab41_41;
                            }
                            goto lab40_40;
                        }
                        lab41_41: ;
                        cursor = limit - v_31;
                        if (!r_A())
                        {
                            goto lab19_19;
                        }
                        int v_33 = limit - cursor;
                        if (!(out_grouping_b(g_vowel, 97, 601)))
                        {
                            goto lab19_19;
                        }
                        cursor = limit - v_33;
                        if (!r_R_one())
                        {
                            goto lab19_19;
                        }
                    }
                    lab40_40: ;
                    bra = cursor;
                    slice_del();
                    B_vowel_ending = true;
                }
                lab20_20: ;
            }
            lab19_19: ;
            cursor = limit - v_16;
            int v_34 = limit - cursor;
            {
                {
                    int v_35 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_36 = limit - cursor;
                            {
                                if (!r_I())
                                {
                                    goto lab46_46;
                                }
                                if (!(eq_s_b("r")))
                                {
                                    goto lab46_46;
                                }
                                if (!r_A())
                                {
                                    goto lab46_46;
                                }
                                if (!(eq_s_b("l")))
                                {
                                    goto lab46_46;
                                }
                                if (I_p2 > cursor)
                                {
                                    goto lab46_46;
                                }
                                goto lab45_45;
                            }
                            lab46_46: ;
                            cursor = limit - v_36;
                            if (!r_I())
                            {
                                goto lab44_44;
                            }
                            if (!(eq_s_b("s")))
                            {
                                goto lab44_44;
                            }
                            int v_37 = limit - cursor;
                            if (!(in_grouping_b(g_vowel, 97, 601)))
                            {
                                goto lab44_44;
                            }
                            cursor = limit - v_37;
                            {
                                int v_38 = limit - cursor;
                                {
                                    int v_39 = limit - cursor;
                                    if (!(eq_s_b("\u015F\u00FCna")))
                                    {
                                        goto lab47_47;
                                    }
                                    cursor = limit - v_39;
                                    goto lab44_44;
                                }
                                lab47_47: ;
                                cursor = limit - v_38;
                            }
                            if (I_p4 > cursor)
                            {
                                goto lab44_44;
                            }
                        }
                        lab45_45: ;
                        bra = cursor;
                        slice_del();
                        B_vowel_ending = false;
                        goto lab43_43;
                    }
                    lab44_44: ;
                    cursor = limit - v_35;
                    ket = cursor;
                    if (!r_I())
                    {
                        goto lab42_42;
                    }
                    int v_40 = limit - cursor;
                    if (!(out_grouping_b(g_vowel, 97, 601)))
                    {
                        goto lab42_42;
                    }
                    cursor = limit - v_40;
                    if (!r_R_one())
                    {
                        goto lab42_42;
                    }
                    bra = cursor;
                    slice_del();
                    B_vowel_ending = true;
                }
                lab43_43: ;
            }
            lab42_42: ;
            cursor = limit - v_34;
            int v_41 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("r")))
                {
                    goto lab48_48;
                }
                if (!r_A())
                {
                    goto lab48_48;
                }
                if (!(eq_s_b("l")))
                {
                    goto lab48_48;
                }
                if (I_p2 > cursor)
                {
                    goto lab48_48;
                }
                bra = cursor;
                slice_del();
                B_vowel_ending = false;
            }
            lab48_48: ;
            cursor = limit - v_41;
            int v_42 = limit - cursor;
            {
                ket = cursor;
                {
                    int v_43 = limit - cursor;
                    {
                        if (!r_A())
                        {
                            goto lab51_51;
                        }
                        goto lab50_50;
                    }
                    lab51_51: ;
                    cursor = limit - v_43;
                    if (!r_I())
                    {
                        goto lab49_49;
                    }
                }
                lab50_50: ;
                int v_44 = limit - cursor;
                if (!(out_grouping_b(g_vowel, 97, 601)))
                {
                    goto lab49_49;
                }
                cursor = limit - v_44;
                if (!r_R_one())
                {
                    goto lab49_49;
                }
                bra = cursor;
                slice_del();
                B_vowel_ending = false;
            }
            lab49_49: ;
            cursor = limit - v_42;
        }
        int v_45 = limit - cursor;
        {
            if (!B_vowel_ending)
            {
                goto lab52_52;
            }
            ket = cursor;
            among_var = find_among_b(a_1);
            if (among_var == 0)
            {
                goto lab52_52;
            }
            bra = cursor;
            if (I_protect > cursor)
            {
                goto lab52_52;
            }
            int v_46 = limit - cursor;
            if (!go_out_grouping_b(g_vowel, 97, 601))
            {
                goto lab52_52;
            }
            cursor--;
            if (!go_out_grouping_b(g_vowel, 97, 601))
            {
                goto lab52_52;
            }
            cursor--;
            cursor = limit - v_46;
            switch (among_var)
            {
                case 1:
                    slice_from("q");
                    break;
                case 2:
                    int v_47 = limit - cursor;
                    if (!(in_grouping_b(g_soft_vowel, 105, 601)))
                    {
                        goto lab52_52;
                    }
                    cursor = limit - v_47;
                    slice_from("k");
                    break;
            }
        }
        lab52_52: ;
        cursor = limit - v_45;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is AzerbaijaniStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(AzerbaijaniStemmer).FullName!.GetHashCode();
    }
}
