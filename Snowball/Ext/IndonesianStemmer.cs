// Generated from indonesian.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class IndonesianStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("kah", -1, -1),
        new Among("lah", -1, -1),
        new Among("pun", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("nya", -1, -1),
        new Among("ku", -1, -1),
        new Among("mu", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("i", -1, 2),
        new Among("an", -1, 1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("di", -1, 1),
        new Among("ke", -1, 3),
        new Among("me", -1, 1),
        new Among("mem", 2, 5),
        new Among("men", 2, 2),
        new Among("meng", 4, 1),
        new Among("pem", -1, 6),
        new Among("pen", -1, 4),
        new Among("peng", 7, 3),
        new Among("ter", -1, 1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("be", -1, 2),
        new Among("pe", -1, 1)
    };

    private static readonly char[] g_vowel = { (char)17, (char)65, (char)16 };
    private int I_prefix;
    private int I_measure;

    private bool r_remove_suffix()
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
                        if (I_prefix == 3)
                        {
                            goto lab1_1;
                        }
                        if (I_prefix == 2)
                        {
                            goto lab1_1;
                        }
                        if (!(eq_s_b("k")))
                        {
                            goto lab1_1;
                        }
                        bra = cursor;
                        goto lab0_0;
                    }
                    lab1_1: ;
                    cursor = limit - v_1;
                    if (I_prefix == 1)
                    {
                        return false;
                    }
                }
                lab0_0: ;
                break;
            case 2:
                if (I_prefix > 2)
                {
                    return false;
                }
                {
                    if (!(eq_s_b("s")))
                    {
                        goto lab2_2;
                    }
                    return false;
                }
                lab2_2: ;
                break;
        }
        slice_del();
        I_measure -= 1;
        return true;
    }

    private bool r_remove_second_order_prefix()
    {
        int among_var;
        bra = cursor;
        among_var = find_among(a_4);
        if (among_var == 0)
        {
            return false;
        }
        switch (among_var)
        {
            case 1:
                {
                    int v_1 = cursor;
                    {
                        if (!(eq_s("r")))
                        {
                            goto lab1_1;
                        }
                        ket = cursor;
                        I_prefix = 2;
                        goto lab0_0;
                    }
                    lab1_1: ;
                    cursor = v_1;
                    {
                        if (!(eq_s("l")))
                        {
                            goto lab2_2;
                        }
                        ket = cursor;
                        if (!(eq_s("ajar")))
                        {
                            goto lab2_2;
                        }
                        goto lab0_0;
                    }
                    lab2_2: ;
                    cursor = v_1;
                    ket = cursor;
                    I_prefix = 2;
                }
                lab0_0: ;
                break;
            case 2:
                {
                    int v_2 = cursor;
                    {
                        if (!(eq_s("r")))
                        {
                            goto lab4_4;
                        }
                        ket = cursor;
                        goto lab3_3;
                    }
                    lab4_4: ;
                    cursor = v_2;
                    {
                        if (!(eq_s("l")))
                        {
                            goto lab5_5;
                        }
                        ket = cursor;
                        if (!(eq_s("ajar")))
                        {
                            goto lab5_5;
                        }
                        goto lab3_3;
                    }
                    lab5_5: ;
                    cursor = v_2;
                    ket = cursor;
                    if (!(out_grouping(g_vowel, 97, 117)))
                    {
                        return false;
                    }
                    if (!(eq_s("er")))
                    {
                        return false;
                    }
                }
                lab3_3: ;
                I_prefix = 4;
                break;
        }
        I_measure -= 1;
        slice_del();
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        I_measure = 0;
        int v_1 = cursor;
        {
            while (true)
            {
                int v_2 = cursor;
                {
                    if (!go_out_grouping(g_vowel, 97, 117))
                    {
                        goto lab1_1;
                    }
                    cursor++;
                    I_measure += 1;
                    continue;
                }
                lab1_1: ;
                cursor = v_2;
                break;
            }
        }
        cursor = v_1;
        if (I_measure < 3)
        {
            return false;
        }
        I_prefix = 0;
        limit_backward = cursor;
        cursor = limit;
        int v_3 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_0) == 0)
            {
                goto lab2_2;
            }
            bra = cursor;
            slice_del();
            I_measure -= 1;
        }
        lab2_2: ;
        cursor = limit - v_3;
        if (I_measure < 3)
        {
            return false;
        }
        int v_4 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_1) == 0)
            {
                goto lab3_3;
            }
            bra = cursor;
            slice_del();
            I_measure -= 1;
        }
        lab3_3: ;
        cursor = limit - v_4;
        cursor = limit_backward;
        if (I_measure < 3)
        {
            return false;
        }
        {
            int v_5 = cursor;
            {
                int v_6 = cursor;
                bra = cursor;
                among_var = find_among(a_3);
                if (among_var == 0)
                {
                    goto lab5_5;
                }
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_del();
                        I_prefix = 1;
                        I_measure -= 1;
                        break;
                    case 2:
                        {
                            int v_7 = cursor;
                            {
                                if (!(eq_s("y")))
                                {
                                    goto lab7_7;
                                }
                                int v_8 = cursor;
                                if (!(in_grouping(g_vowel, 97, 117)))
                                {
                                    goto lab7_7;
                                }
                                cursor = v_8;
                                ket = cursor;
                                slice_from("s");
                                I_prefix = 1;
                                I_measure -= 1;
                                goto lab6_6;
                            }
                            lab7_7: ;
                            cursor = v_7;
                            slice_del();
                            I_prefix = 1;
                            I_measure -= 1;
                        }
                        lab6_6: ;
                        break;
                    case 3:
                        slice_del();
                        I_prefix = 3;
                        I_measure -= 1;
                        break;
                    case 4:
                        {
                            int v_9 = cursor;
                            {
                                if (!(eq_s("y")))
                                {
                                    goto lab9_9;
                                }
                                int v_10 = cursor;
                                if (!(in_grouping(g_vowel, 97, 117)))
                                {
                                    goto lab9_9;
                                }
                                cursor = v_10;
                                ket = cursor;
                                slice_from("s");
                                I_prefix = 3;
                                I_measure -= 1;
                                goto lab8_8;
                            }
                            lab9_9: ;
                            cursor = v_9;
                            slice_del();
                            I_prefix = 3;
                            I_measure -= 1;
                        }
                        lab8_8: ;
                        break;
                    case 5:
                        I_prefix = 1;
                        I_measure -= 1;
                        {
                            int v_11 = cursor;
                            {
                                int v_12 = cursor;
                                if (!(in_grouping(g_vowel, 97, 117)))
                                {
                                    goto lab11_11;
                                }
                                cursor = v_12;
                                slice_from("p");
                                goto lab10_10;
                            }
                            lab11_11: ;
                            cursor = v_11;
                            slice_del();
                        }
                        lab10_10: ;
                        break;
                    case 6:
                        I_prefix = 3;
                        I_measure -= 1;
                        {
                            int v_13 = cursor;
                            {
                                int v_14 = cursor;
                                if (!(in_grouping(g_vowel, 97, 117)))
                                {
                                    goto lab13_13;
                                }
                                cursor = v_14;
                                slice_from("p");
                                goto lab12_12;
                            }
                            lab13_13: ;
                            cursor = v_13;
                            slice_del();
                        }
                        lab12_12: ;
                        break;
                }
                int v_15 = cursor;
                {
                    int v_16 = cursor;
                    if (I_measure < 3)
                    {
                        goto lab14_14;
                    }
                    limit_backward = cursor;
                    cursor = limit;
                    if (!r_remove_suffix())
                    {
                        goto lab14_14;
                    }
                    cursor = limit_backward;
                    cursor = v_16;
                    if (I_measure < 3)
                    {
                        goto lab14_14;
                    }
                    if (!r_remove_second_order_prefix())
                    {
                        goto lab14_14;
                    }
                }
                lab14_14: ;
                cursor = v_15;
                cursor = v_6;
                goto lab4_4;
            }
            lab5_5: ;
            cursor = v_5;
            int v_17 = cursor;
            r_remove_second_order_prefix();
            cursor = v_17;
            int v_18 = cursor;
            {
                if (I_measure < 3)
                {
                    goto lab15_15;
                }
                limit_backward = cursor;
                cursor = limit;
                if (!r_remove_suffix())
                {
                    goto lab15_15;
                }
                cursor = limit_backward;
            }
            lab15_15: ;
            cursor = v_18;
        }
        lab4_4: ;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is IndonesianStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(IndonesianStemmer).FullName!.GetHashCode();
    }
}
