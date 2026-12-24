// Generated from finnish.sbl by Snowball 3.0.0 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class FinnishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("pa", -1, 1),
        new Among("sti", -1, 2),
        new Among("kaan", -1, 1),
        new Among("han", -1, 1),
        new Among("kin", -1, 1),
        new Among("h\u00E4n", -1, 1),
        new Among("k\u00E4\u00E4n", -1, 1),
        new Among("ko", -1, 1),
        new Among("p\u00E4", -1, 1),
        new Among("k\u00F6", -1, 1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("lla", -1, -1),
        new Among("na", -1, -1),
        new Among("ssa", -1, -1),
        new Among("ta", -1, -1),
        new Among("lta", 3, -1),
        new Among("sta", 3, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ll\u00E4", -1, -1),
        new Among("n\u00E4", -1, -1),
        new Among("ss\u00E4", -1, -1),
        new Among("t\u00E4", -1, -1),
        new Among("lt\u00E4", 3, -1),
        new Among("st\u00E4", 3, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("lle", -1, -1),
        new Among("ine", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("nsa", -1, 3),
        new Among("mme", -1, 3),
        new Among("nne", -1, 3),
        new Among("ni", -1, 2),
        new Among("si", -1, 1),
        new Among("an", -1, 4),
        new Among("en", -1, 6),
        new Among("\u00E4n", -1, 5),
        new Among("ns\u00E4", -1, 3)
    };

    private static readonly Among[] a_5 =
    {
        new Among("aa", -1, -1),
        new Among("ee", -1, -1),
        new Among("ii", -1, -1),
        new Among("oo", -1, -1),
        new Among("uu", -1, -1),
        new Among("\u00E4\u00E4", -1, -1),
        new Among("\u00F6\u00F6", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("a", -1, 8),
        new Among("lla", 0, -1),
        new Among("na", 0, -1),
        new Among("ssa", 0, -1),
        new Among("ta", 0, -1),
        new Among("lta", 4, -1),
        new Among("sta", 4, -1),
        new Among("tta", 4, 2),
        new Among("lle", -1, -1),
        new Among("ine", -1, -1),
        new Among("ksi", -1, -1),
        new Among("n", -1, 7),
        new Among("han", 11, 1),
        new Among("den", 11, -1, static s => ((FinnishStemmer)s).r_VI()),
        new Among("seen", 11, -1, static s => ((FinnishStemmer)s).r_LONG()),
        new Among("hen", 11, 2),
        new Among("tten", 11, -1, static s => ((FinnishStemmer)s).r_VI()),
        new Among("hin", 11, 3),
        new Among("siin", 11, -1, static s => ((FinnishStemmer)s).r_VI()),
        new Among("hon", 11, 4),
        new Among("h\u00E4n", 11, 5),
        new Among("h\u00F6n", 11, 6),
        new Among("\u00E4", -1, 8),
        new Among("ll\u00E4", 22, -1),
        new Among("n\u00E4", 22, -1),
        new Among("ss\u00E4", 22, -1),
        new Among("t\u00E4", 22, -1),
        new Among("lt\u00E4", 26, -1),
        new Among("st\u00E4", 26, -1),
        new Among("tt\u00E4", 26, 2)
    };

    private static readonly Among[] a_7 =
    {
        new Among("eja", -1, -1),
        new Among("mma", -1, 1),
        new Among("imma", 1, -1),
        new Among("mpa", -1, 1),
        new Among("impa", 3, -1),
        new Among("mmi", -1, 1),
        new Among("immi", 5, -1),
        new Among("mpi", -1, 1),
        new Among("impi", 7, -1),
        new Among("ej\u00E4", -1, -1),
        new Among("mm\u00E4", -1, 1),
        new Among("imm\u00E4", 10, -1),
        new Among("mp\u00E4", -1, 1),
        new Among("imp\u00E4", 12, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("i", -1, -1),
        new Among("j", -1, -1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("mma", -1, 1),
        new Among("imma", 0, -1)
    };

    private static readonly char[] g_AEI =
    {
        (char)17, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8
    };

    private static readonly char[] g_C = { (char)119, (char)223, (char)119, (char)1 };

    private static readonly char[] g_V1 =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)32
    };

    private static readonly char[] g_V2 =
    {
        (char)17, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)32
    };

    private static readonly char[] g_particle_end =
    {
        (char)17, (char)97, (char)24, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)32
    };
    private bool B_ending_removed;
    private char[] S_x = new char[8];
    private int LS_x = 0;
    private int I_p2;
    private int I_p1;

    private bool r_mark_regions()
    {
        I_p1 = limit;
        I_p2 = limit;
        if (!go_out_grouping(g_V1, 97, 246))
        {
            return false;
        }
        cursor++;
        if (!go_in_grouping(g_V1, 97, 246))
        {
            return false;
        }
        cursor++;
        I_p1 = cursor;
        if (!go_out_grouping(g_V1, 97, 246))
        {
            return false;
        }
        cursor++;
        if (!go_in_grouping(g_V1, 97, 246))
        {
            return false;
        }
        cursor++;
        I_p2 = cursor;
        return true;
    }

    private bool r_R2()
    {
        return I_p2 <= cursor;
    }

    private bool r_particle_etc()
    {
        int among_var;
        if (cursor < I_p1)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p1;
        ket = cursor;
        among_var = find_among_b(a_0);
        if (among_var == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        limit_backward = v_1;
        switch (among_var)
        {
            case 1:
                if (!(in_grouping_b(g_particle_end, 97, 246)))
                {
                    return false;
                }
                break;
            case 2:
                if (!r_R2())
                {
                    return false;
                }
                break;
        }
        slice_del();
        return true;
    }

    private bool r_possessive()
    {
        int among_var;
        if (cursor < I_p1)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p1;
        ket = cursor;
        among_var = find_among_b(a_4);
        if (among_var == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        limit_backward = v_1;
        switch (among_var)
        {
            case 1:
                {
                    int v_2 = limit - cursor;
                    {
                        if (!(eq_s_b("k")))
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_2;
                }
                slice_del();
                break;
            case 2:
                slice_del();
                ket = cursor;
                if (!(eq_s_b("kse")))
                {
                    return false;
                }
                bra = cursor;
                slice_from("ksi");
                break;
            case 3:
                slice_del();
                break;
            case 4:
                if (find_among_b(a_1) == 0)
                {
                    return false;
                }
                slice_del();
                break;
            case 5:
                if (find_among_b(a_2) == 0)
                {
                    return false;
                }
                slice_del();
                break;
            case 6:
                if (find_among_b(a_3) == 0)
                {
                    return false;
                }
                slice_del();
                break;
        }
        return true;
    }

    private bool r_LONG()
    {
        return find_among_b(a_5) != 0;
    }

    private bool r_VI()
    {
        if (!(eq_s_b("i")))
        {
            return false;
        }
        return in_grouping_b(g_V2, 97, 246);
    }

    private bool r_case_ending()
    {
        int among_var;
        if (cursor < I_p1)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p1;
        ket = cursor;
        among_var = find_among_b(a_6);
        if (among_var == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        limit_backward = v_1;
        switch (among_var)
        {
            case 1:
                if (!(eq_s_b("a")))
                {
                    return false;
                }
                break;
            case 2:
                if (!(eq_s_b("e")))
                {
                    return false;
                }
                break;
            case 3:
                if (!(eq_s_b("i")))
                {
                    return false;
                }
                break;
            case 4:
                if (!(eq_s_b("o")))
                {
                    return false;
                }
                break;
            case 5:
                if (!(eq_s_b("\u00E4")))
                {
                    return false;
                }
                break;
            case 6:
                if (!(eq_s_b("\u00F6")))
                {
                    return false;
                }
                break;
            case 7:
                int v_2 = limit - cursor;
                {
                    int v_3 = limit - cursor;
                    {
                        int v_4 = limit - cursor;
                        {
                            if (!r_LONG())
                            {
                                goto lab2_2;
                            }
                            goto lab1_1;
                        }
                        lab2_2: ;
                        cursor = limit - v_4;
                        if (!(eq_s_b("ie")))
                        {
                            cursor = limit - v_2;
                            goto lab0_0;
                        }
                    }
                    lab1_1: ;
                    cursor = limit - v_3;
                    if (cursor <= limit_backward)
                    {
                        cursor = limit - v_2;
                        goto lab0_0;
                    }
                    cursor--;
                    bra = cursor;
                }
                lab0_0: ;
                break;
            case 8:
                if (!(in_grouping_b(g_V1, 97, 246)))
                {
                    return false;
                }
                if (!(in_grouping_b(g_C, 98, 122)))
                {
                    return false;
                }
                break;
        }
        slice_del();
        B_ending_removed = true;
        return true;
    }

    private bool r_other_endings()
    {
        int among_var;
        if (cursor < I_p2)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p2;
        ket = cursor;
        among_var = find_among_b(a_7);
        if (among_var == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        limit_backward = v_1;
        switch (among_var)
        {
            case 1:
                {
                    int v_2 = limit - cursor;
                    {
                        if (!(eq_s_b("po")))
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_2;
                }
                break;
        }
        slice_del();
        return true;
    }

    private bool r_i_plural()
    {
        if (cursor < I_p1)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p1;
        ket = cursor;
        if (find_among_b(a_8) == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        limit_backward = v_1;
        slice_del();
        return true;
    }

    private bool r_t_plural()
    {
        int among_var;
        if (cursor < I_p1)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p1;
        ket = cursor;
        if (!(eq_s_b("t")))
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        int v_2 = limit - cursor;
        if (!(in_grouping_b(g_V1, 97, 246)))
        {
            limit_backward = v_1;
            return false;
        }
        cursor = limit - v_2;
        slice_del();
        limit_backward = v_1;
        if (cursor < I_p2)
        {
            return false;
        }
        int v_3 = limit_backward;
        limit_backward = I_p2;
        ket = cursor;
        among_var = find_among_b(a_9);
        if (among_var == 0)
        {
            limit_backward = v_3;
            return false;
        }
        bra = cursor;
        limit_backward = v_3;
        switch (among_var)
        {
            case 1:
                {
                    int v_4 = limit - cursor;
                    {
                        if (!(eq_s_b("po")))
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_4;
                }
                break;
        }
        slice_del();
        return true;
    }

    private bool r_tidy()
    {
        if (cursor < I_p1)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_p1;
        int v_2 = limit - cursor;
        {
            int v_3 = limit - cursor;
            if (!r_LONG())
            {
                goto lab0_0;
            }
            cursor = limit - v_3;
            ket = cursor;
            if (cursor <= limit_backward)
            {
                goto lab0_0;
            }
            cursor--;
            bra = cursor;
            slice_del();
        }
        lab0_0: ;
        cursor = limit - v_2;
        int v_4 = limit - cursor;
        {
            ket = cursor;
            if (!(in_grouping_b(g_AEI, 97, 228)))
            {
                goto lab1_1;
            }
            bra = cursor;
            if (!(in_grouping_b(g_C, 98, 122)))
            {
                goto lab1_1;
            }
            slice_del();
        }
        lab1_1: ;
        cursor = limit - v_4;
        int v_5 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("j")))
            {
                goto lab2_2;
            }
            bra = cursor;
            {
                int v_6 = limit - cursor;
                {
                    if (!(eq_s_b("o")))
                    {
                        goto lab4_4;
                    }
                    goto lab3_3;
                }
                lab4_4: ;
                cursor = limit - v_6;
                if (!(eq_s_b("u")))
                {
                    goto lab2_2;
                }
            }
            lab3_3: ;
            slice_del();
        }
        lab2_2: ;
        cursor = limit - v_5;
        int v_7 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("o")))
            {
                goto lab5_5;
            }
            bra = cursor;
            if (!(eq_s_b("j")))
            {
                goto lab5_5;
            }
            slice_del();
        }
        lab5_5: ;
        cursor = limit - v_7;
        limit_backward = v_1;
        if (!go_in_grouping_b(g_V1, 97, 246))
        {
            return false;
        }
        ket = cursor;
        if (!(in_grouping_b(g_C, 98, 122)))
        {
            return false;
        }
        bra = cursor;
        slice_check();
        if (S_x.Length < ket - bra)
        {
            S_x = current[bra..ket];
        }
        else
        {
            Array.Copy(current, bra, S_x, 0, ket - bra);
        }
        LS_x = ket - bra;
        if (!(eq_s_b(new ReadOnlySpan<char>(S_x, 0, LS_x))))
        {
            return false;
        }
        slice_del();
        return true;
    }

    public override bool Stem()
    {
        int v_1 = cursor;
        r_mark_regions();
        cursor = v_1;
        B_ending_removed = false;
        limit_backward = cursor;
        cursor = limit;
        int v_2 = limit - cursor;
        r_particle_etc();
        cursor = limit - v_2;
        int v_3 = limit - cursor;
        r_possessive();
        cursor = limit - v_3;
        int v_4 = limit - cursor;
        r_case_ending();
        cursor = limit - v_4;
        int v_5 = limit - cursor;
        r_other_endings();
        cursor = limit - v_5;
        {
            {
                if (!B_ending_removed)
                {
                    goto lab1_1;
                }
                int v_6 = limit - cursor;
                r_i_plural();
                cursor = limit - v_6;
                goto lab0_0;
            }
            lab1_1: ;
            int v_7 = limit - cursor;
            r_t_plural();
            cursor = limit - v_7;
        }
        lab0_0: ;
        int v_8 = limit - cursor;
        r_tidy();
        cursor = limit - v_8;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is FinnishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(FinnishStemmer).FullName!.GetHashCode();
    }
}
