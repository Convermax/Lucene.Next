// Generated from turkish.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class TurkishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("m", -1, -1),
        new Among("n", -1, -1),
        new Among("miz", -1, -1),
        new Among("niz", -1, -1),
        new Among("muz", -1, -1),
        new Among("nuz", -1, -1),
        new Among("m\u00FCz", -1, -1),
        new Among("n\u00FCz", -1, -1),
        new Among("m\u0131z", -1, -1),
        new Among("n\u0131z", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("leri", -1, -1),
        new Among("lar\u0131", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ni", -1, -1),
        new Among("nu", -1, -1),
        new Among("n\u00FC", -1, -1),
        new Among("n\u0131", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("in", -1, -1),
        new Among("un", -1, -1),
        new Among("\u00FCn", -1, -1),
        new Among("\u0131n", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("a", -1, -1),
        new Among("e", -1, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("na", -1, -1),
        new Among("ne", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("da", -1, -1),
        new Among("ta", -1, -1),
        new Among("de", -1, -1),
        new Among("te", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("nda", -1, -1),
        new Among("nde", -1, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("dan", -1, -1),
        new Among("tan", -1, -1),
        new Among("den", -1, -1),
        new Among("ten", -1, -1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("ndan", -1, -1),
        new Among("nden", -1, -1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("la", -1, -1),
        new Among("le", -1, -1)
    };

    private static readonly Among[] a_11 =
    {
        new Among("ca", -1, -1),
        new Among("ce", -1, -1)
    };

    private static readonly Among[] a_12 =
    {
        new Among("im", -1, -1),
        new Among("um", -1, -1),
        new Among("\u00FCm", -1, -1),
        new Among("\u0131m", -1, -1)
    };

    private static readonly Among[] a_13 =
    {
        new Among("sin", -1, -1),
        new Among("sun", -1, -1),
        new Among("s\u00FCn", -1, -1),
        new Among("s\u0131n", -1, -1)
    };

    private static readonly Among[] a_14 =
    {
        new Among("iz", -1, -1),
        new Among("uz", -1, -1),
        new Among("\u00FCz", -1, -1),
        new Among("\u0131z", -1, -1)
    };

    private static readonly Among[] a_15 =
    {
        new Among("siniz", -1, -1),
        new Among("sunuz", -1, -1),
        new Among("s\u00FCn\u00FCz", -1, -1),
        new Among("s\u0131n\u0131z", -1, -1)
    };

    private static readonly Among[] a_16 =
    {
        new Among("lar", -1, -1),
        new Among("ler", -1, -1)
    };

    private static readonly Among[] a_17 =
    {
        new Among("niz", -1, -1),
        new Among("nuz", -1, -1),
        new Among("n\u00FCz", -1, -1),
        new Among("n\u0131z", -1, -1)
    };

    private static readonly Among[] a_18 =
    {
        new Among("dir", -1, -1),
        new Among("tir", -1, -1),
        new Among("dur", -1, -1),
        new Among("tur", -1, -1),
        new Among("d\u00FCr", -1, -1),
        new Among("t\u00FCr", -1, -1),
        new Among("d\u0131r", -1, -1),
        new Among("t\u0131r", -1, -1)
    };

    private static readonly Among[] a_19 =
    {
        new Among("cas\u0131na", -1, -1),
        new Among("cesine", -1, -1)
    };

    private static readonly Among[] a_20 =
    {
        new Among("di", -1, -1),
        new Among("ti", -1, -1),
        new Among("dik", -1, -1),
        new Among("tik", -1, -1),
        new Among("duk", -1, -1),
        new Among("tuk", -1, -1),
        new Among("d\u00FCk", -1, -1),
        new Among("t\u00FCk", -1, -1),
        new Among("d\u0131k", -1, -1),
        new Among("t\u0131k", -1, -1),
        new Among("dim", -1, -1),
        new Among("tim", -1, -1),
        new Among("dum", -1, -1),
        new Among("tum", -1, -1),
        new Among("d\u00FCm", -1, -1),
        new Among("t\u00FCm", -1, -1),
        new Among("d\u0131m", -1, -1),
        new Among("t\u0131m", -1, -1),
        new Among("din", -1, -1),
        new Among("tin", -1, -1),
        new Among("dun", -1, -1),
        new Among("tun", -1, -1),
        new Among("d\u00FCn", -1, -1),
        new Among("t\u00FCn", -1, -1),
        new Among("d\u0131n", -1, -1),
        new Among("t\u0131n", -1, -1),
        new Among("du", -1, -1),
        new Among("tu", -1, -1),
        new Among("d\u00FC", -1, -1),
        new Among("t\u00FC", -1, -1),
        new Among("d\u0131", -1, -1),
        new Among("t\u0131", -1, -1)
    };

    private static readonly Among[] a_21 =
    {
        new Among("sa", -1, -1),
        new Among("se", -1, -1),
        new Among("sak", -1, -1),
        new Among("sek", -1, -1),
        new Among("sam", -1, -1),
        new Among("sem", -1, -1),
        new Among("san", -1, -1),
        new Among("sen", -1, -1)
    };

    private static readonly Among[] a_22 =
    {
        new Among("mi\u015F", -1, -1),
        new Among("mu\u015F", -1, -1),
        new Among("m\u00FC\u015F", -1, -1),
        new Among("m\u0131\u015F", -1, -1)
    };

    private static readonly Among[] a_23 =
    {
        new Among("b", -1, 1),
        new Among("c", -1, 2),
        new Among("d", -1, 3),
        new Among("\u011F", -1, 4)
    };

    private static readonly char[] g_vowel =
    {
        (char)17, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)32, (char)8, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1
    };

    private static readonly char[] g_U =
    {
        (char)1, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)1
    };

    private static readonly char[] g_vowel1 =
    {
        (char)1, (char)64, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1
    };

    private static readonly char[] g_vowel2 =
    {
        (char)17, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)130
    };

    private static readonly char[] g_vowel3 =
    {
        (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)1
    };

    private static readonly char[] g_vowel4 = { (char)17 };

    private static readonly char[] g_vowel5 = { (char)65 };

    private static readonly char[] g_vowel6 = { (char)65 };

    private bool r_check_vowel_harmony()
    {
        int v_1 = limit - cursor;
        if (!go_out_grouping_b(g_vowel, 97, 305))
        {
            return false;
        }
        {
            int v_2 = limit - cursor;
            {
                if (!(eq_s_b("a")))
                {
                    goto lab1_1;
                }
                if (!go_out_grouping_b(g_vowel1, 97, 305))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_2;
            {
                if (!(eq_s_b("e")))
                {
                    goto lab2_2;
                }
                if (!go_out_grouping_b(g_vowel2, 101, 252))
                {
                    goto lab2_2;
                }
                goto lab0_0;
            }
            lab2_2: ;
            cursor = limit - v_2;
            {
                if (!(eq_s_b("\u0131")))
                {
                    goto lab3_3;
                }
                if (!go_out_grouping_b(g_vowel3, 97, 305))
                {
                    goto lab3_3;
                }
                goto lab0_0;
            }
            lab3_3: ;
            cursor = limit - v_2;
            {
                if (!(eq_s_b("i")))
                {
                    goto lab4_4;
                }
                if (!go_out_grouping_b(g_vowel4, 101, 105))
                {
                    goto lab4_4;
                }
                goto lab0_0;
            }
            lab4_4: ;
            cursor = limit - v_2;
            {
                if (!(eq_s_b("o")))
                {
                    goto lab5_5;
                }
                if (!go_out_grouping_b(g_vowel5, 111, 117))
                {
                    goto lab5_5;
                }
                goto lab0_0;
            }
            lab5_5: ;
            cursor = limit - v_2;
            {
                if (!(eq_s_b("\u00F6")))
                {
                    goto lab6_6;
                }
                if (!go_out_grouping_b(g_vowel6, 246, 252))
                {
                    goto lab6_6;
                }
                goto lab0_0;
            }
            lab6_6: ;
            cursor = limit - v_2;
            {
                if (!(eq_s_b("u")))
                {
                    goto lab7_7;
                }
                if (!go_out_grouping_b(g_vowel5, 111, 117))
                {
                    goto lab7_7;
                }
                goto lab0_0;
            }
            lab7_7: ;
            cursor = limit - v_2;
            if (!(eq_s_b("\u00FC")))
            {
                return false;
            }
            if (!go_out_grouping_b(g_vowel6, 246, 252))
            {
                return false;
            }
        }
        lab0_0: ;
        cursor = limit - v_1;
        return true;
    }

    private bool r_mark_suffix_with_optional_n_consonant()
    {
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("n")))
                {
                    goto lab1_1;
                }
                int v_2 = limit - cursor;
                if (!(in_grouping_b(g_vowel, 97, 305)))
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(eq_s_b("n")))
                {
                    goto lab2_2;
                }
                return false;
            }
            lab2_2: ;
            int v_3 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(in_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_3;
        }
        lab0_0: ;
        return true;
    }

    private bool r_mark_suffix_with_optional_y_consonant()
    {
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("y")))
                {
                    goto lab1_1;
                }
                int v_2 = limit - cursor;
                if (!(in_grouping_b(g_vowel, 97, 305)))
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(eq_s_b("y")))
                {
                    goto lab2_2;
                }
                return false;
            }
            lab2_2: ;
            int v_3 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(in_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_3;
        }
        lab0_0: ;
        return true;
    }

    private bool r_mark_possessives()
    {
        if (find_among_b(a_0) == 0)
        {
            return false;
        }
        {
            int v_1 = limit - cursor;
            {
                if (!(in_grouping_b(g_U, 105, 305)))
                {
                    goto lab1_1;
                }
                int v_2 = limit - cursor;
                if (!(out_grouping_b(g_vowel, 97, 305)))
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(in_grouping_b(g_U, 105, 305)))
                {
                    goto lab2_2;
                }
                return false;
            }
            lab2_2: ;
            int v_3 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(out_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_3;
        }
        lab0_0: ;
        return true;
    }

    private bool r_mark_sU()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (!(in_grouping_b(g_U, 105, 305)))
        {
            return false;
        }
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("s")))
                {
                    goto lab1_1;
                }
                int v_2 = limit - cursor;
                if (!(in_grouping_b(g_vowel, 97, 305)))
                {
                    goto lab1_1;
                }
                cursor = limit - v_2;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!(eq_s_b("s")))
                {
                    goto lab2_2;
                }
                return false;
            }
            lab2_2: ;
            int v_3 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(in_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_3;
        }
        lab0_0: ;
        return true;
    }

    private bool r_mark_lArI()
    {
        return find_among_b(a_1) != 0;
    }

    private bool r_mark_nUn()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_3) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_n_consonant();
    }

    private bool r_mark_DA()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_6) != 0;
    }

    private bool r_mark_ndA()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_7) != 0;
    }

    private bool r_mark_yUm()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_12) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_sUn()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_13) != 0;
    }

    private bool r_mark_yUz()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_14) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_sUnUz()
    {
        return find_among_b(a_15) != 0;
    }

    private bool r_mark_lAr()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_16) != 0;
    }

    private bool r_mark_DUr()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_18) != 0;
    }

    private bool r_mark_yDU()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_20) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_ysA()
    {
        if (find_among_b(a_21) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_ymUs_()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_22) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_stem_suffix_chain_before_ki()
    {
        ket = cursor;
        if (!(eq_s_b("ki")))
        {
            return false;
        }
        {
            int v_1 = limit - cursor;
            {
                if (!r_mark_DA())
                {
                    goto lab1_1;
                }
                bra = cursor;
                slice_del();
                int v_2 = limit - cursor;
                {
                    ket = cursor;
                    {
                        int v_3 = limit - cursor;
                        {
                            if (!r_mark_lAr())
                            {
                                goto lab4_4;
                            }
                            bra = cursor;
                            slice_del();
                            int v_4 = limit - cursor;
                            {
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_4;
                                    goto lab5_5;
                                }
                            }
                            lab5_5: ;
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = limit - v_3;
                        if (!r_mark_possessives())
                        {
                            cursor = limit - v_2;
                            goto lab2_2;
                        }
                        bra = cursor;
                        slice_del();
                        int v_5 = limit - cursor;
                        {
                            ket = cursor;
                            if (!r_mark_lAr())
                            {
                                cursor = limit - v_5;
                                goto lab6_6;
                            }
                            bra = cursor;
                            slice_del();
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                cursor = limit - v_5;
                                goto lab6_6;
                            }
                        }
                        lab6_6: ;
                    }
                    lab3_3: ;
                }
                lab2_2: ;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!r_mark_nUn())
                {
                    goto lab7_7;
                }
                bra = cursor;
                slice_del();
                int v_6 = limit - cursor;
                {
                    ket = cursor;
                    {
                        int v_7 = limit - cursor;
                        {
                            if (!r_mark_lArI())
                            {
                                goto lab10_10;
                            }
                            bra = cursor;
                            slice_del();
                            goto lab9_9;
                        }
                        lab10_10: ;
                        cursor = limit - v_7;
                        {
                            ket = cursor;
                            {
                                int v_8 = limit - cursor;
                                {
                                    if (!r_mark_possessives())
                                    {
                                        goto lab13_13;
                                    }
                                    goto lab12_12;
                                }
                                lab13_13: ;
                                cursor = limit - v_8;
                                if (!r_mark_sU())
                                {
                                    goto lab11_11;
                                }
                            }
                            lab12_12: ;
                            bra = cursor;
                            slice_del();
                            int v_9 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_9;
                                    goto lab14_14;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_9;
                                    goto lab14_14;
                                }
                            }
                            lab14_14: ;
                            goto lab9_9;
                        }
                        lab11_11: ;
                        cursor = limit - v_7;
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_6;
                            goto lab8_8;
                        }
                    }
                    lab9_9: ;
                }
                lab8_8: ;
                goto lab0_0;
            }
            lab7_7: ;
            cursor = limit - v_1;
            if (!r_mark_ndA())
            {
                return false;
            }
            {
                int v_10 = limit - cursor;
                {
                    if (!r_mark_lArI())
                    {
                        goto lab16_16;
                    }
                    bra = cursor;
                    slice_del();
                    goto lab15_15;
                }
                lab16_16: ;
                cursor = limit - v_10;
                {
                    if (!r_mark_sU())
                    {
                        goto lab17_17;
                    }
                    bra = cursor;
                    slice_del();
                    int v_11 = limit - cursor;
                    {
                        ket = cursor;
                        if (!r_mark_lAr())
                        {
                            cursor = limit - v_11;
                            goto lab18_18;
                        }
                        bra = cursor;
                        slice_del();
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_11;
                            goto lab18_18;
                        }
                    }
                    lab18_18: ;
                    goto lab15_15;
                }
                lab17_17: ;
                cursor = limit - v_10;
                if (!r_stem_suffix_chain_before_ki())
                {
                    return false;
                }
            }
            lab15_15: ;
        }
        lab0_0: ;
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_continue_stemming_noun_suffixes;
        {
            int v_1 = cursor;
            {
                bra = cursor;
                while (true)
                {
                    int v_2 = cursor;
                    {
                        {
                            if (!(eq_s("'")))
                            {
                                goto lab4_4;
                            }
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = v_2;
                        goto golab2_2;
                    }
                    lab3_3: ;
                    cursor = v_2;
                    if (cursor >= limit)
                    {
                        goto lab1_1;
                    }
                    cursor++;
                }
                golab2_2: ;
                ket = cursor;
                slice_del();
            }
            lab1_1: ;
            cursor = v_1;
            int v_3 = cursor;
            {
                {
                    int c = cursor + 2;
                    if (c > limit)
                    {
                        goto lab5_5;
                    }
                    cursor = c;
                }
                while (true)
                {
                    int v_4 = cursor;
                    {
                        if (!(eq_s("'")))
                        {
                            goto lab7_7;
                        }
                        cursor = v_4;
                        goto golab6_6;
                    }
                    lab7_7: ;
                    cursor = v_4;
                    if (cursor >= limit)
                    {
                        goto lab5_5;
                    }
                    cursor++;
                }
                golab6_6: ;
                bra = cursor;
                cursor = limit;
                ket = cursor;
                slice_del();
            }
            lab5_5: ;
            cursor = v_3;
        }
        int v_5 = cursor;
        for (int v_6 = 2; v_6 > 0; v_6--)
        {
            if (!go_out_grouping(g_vowel, 97, 305))
            {
                return false;
            }
            cursor++;
        }
        cursor = v_5;
        limit_backward = cursor;
        cursor = limit;
        int v_7 = limit - cursor;
        {
            ket = cursor;
            B_continue_stemming_noun_suffixes = true;
            {
                int v_8 = limit - cursor;
                {
                    {
                        int v_9 = limit - cursor;
                        {
                            if (!r_mark_ymUs_())
                            {
                                goto lab12_12;
                            }
                            goto lab11_11;
                        }
                        lab12_12: ;
                        cursor = limit - v_9;
                        {
                            if (!r_mark_yDU())
                            {
                                goto lab13_13;
                            }
                            goto lab11_11;
                        }
                        lab13_13: ;
                        cursor = limit - v_9;
                        {
                            if (!r_mark_ysA())
                            {
                                goto lab14_14;
                            }
                            goto lab11_11;
                        }
                        lab14_14: ;
                        cursor = limit - v_9;
                        if (!(eq_s_b("ken")))
                        {
                            goto lab10_10;
                        }
                        if (!r_mark_suffix_with_optional_y_consonant())
                        {
                            goto lab10_10;
                        }
                    }
                    lab11_11: ;
                    goto lab9_9;
                }
                lab10_10: ;
                cursor = limit - v_8;
                {
                    if (find_among_b(a_19) == 0)
                    {
                        goto lab15_15;
                    }
                    {
                        int v_10 = limit - cursor;
                        {
                            if (!r_mark_sUnUz())
                            {
                                goto lab17_17;
                            }
                            goto lab16_16;
                        }
                        lab17_17: ;
                        cursor = limit - v_10;
                        {
                            if (!r_mark_lAr())
                            {
                                goto lab18_18;
                            }
                            goto lab16_16;
                        }
                        lab18_18: ;
                        cursor = limit - v_10;
                        {
                            if (!r_mark_yUm())
                            {
                                goto lab19_19;
                            }
                            goto lab16_16;
                        }
                        lab19_19: ;
                        cursor = limit - v_10;
                        {
                            if (!r_mark_sUn())
                            {
                                goto lab20_20;
                            }
                            goto lab16_16;
                        }
                        lab20_20: ;
                        cursor = limit - v_10;
                        {
                            if (!r_mark_yUz())
                            {
                                goto lab21_21;
                            }
                            goto lab16_16;
                        }
                        lab21_21: ;
                        cursor = limit - v_10;
                    }
                    lab16_16: ;
                    if (!r_mark_ymUs_())
                    {
                        goto lab15_15;
                    }
                    goto lab9_9;
                }
                lab15_15: ;
                cursor = limit - v_8;
                {
                    if (!r_mark_lAr())
                    {
                        goto lab22_22;
                    }
                    bra = cursor;
                    slice_del();
                    int v_11 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_12 = limit - cursor;
                            {
                                if (!r_mark_DUr())
                                {
                                    goto lab25_25;
                                }
                                goto lab24_24;
                            }
                            lab25_25: ;
                            cursor = limit - v_12;
                            {
                                if (!r_mark_yDU())
                                {
                                    goto lab26_26;
                                }
                                goto lab24_24;
                            }
                            lab26_26: ;
                            cursor = limit - v_12;
                            {
                                if (!r_mark_ysA())
                                {
                                    goto lab27_27;
                                }
                                goto lab24_24;
                            }
                            lab27_27: ;
                            cursor = limit - v_12;
                            if (!r_mark_ymUs_())
                            {
                                cursor = limit - v_11;
                                goto lab23_23;
                            }
                        }
                        lab24_24: ;
                    }
                    lab23_23: ;
                    B_continue_stemming_noun_suffixes = false;
                    goto lab9_9;
                }
                lab22_22: ;
                cursor = limit - v_8;
                {
                    if (!r_check_vowel_harmony())
                    {
                        goto lab28_28;
                    }
                    if (find_among_b(a_17) == 0)
                    {
                        goto lab28_28;
                    }
                    {
                        int v_13 = limit - cursor;
                        {
                            if (!r_mark_yDU())
                            {
                                goto lab30_30;
                            }
                            goto lab29_29;
                        }
                        lab30_30: ;
                        cursor = limit - v_13;
                        if (!r_mark_ysA())
                        {
                            goto lab28_28;
                        }
                    }
                    lab29_29: ;
                    goto lab9_9;
                }
                lab28_28: ;
                cursor = limit - v_8;
                {
                    {
                        int v_14 = limit - cursor;
                        {
                            if (!r_mark_sUnUz())
                            {
                                goto lab33_33;
                            }
                            goto lab32_32;
                        }
                        lab33_33: ;
                        cursor = limit - v_14;
                        {
                            if (!r_mark_yUz())
                            {
                                goto lab34_34;
                            }
                            goto lab32_32;
                        }
                        lab34_34: ;
                        cursor = limit - v_14;
                        {
                            if (!r_mark_sUn())
                            {
                                goto lab35_35;
                            }
                            goto lab32_32;
                        }
                        lab35_35: ;
                        cursor = limit - v_14;
                        if (!r_mark_yUm())
                        {
                            goto lab31_31;
                        }
                    }
                    lab32_32: ;
                    bra = cursor;
                    slice_del();
                    int v_15 = limit - cursor;
                    {
                        ket = cursor;
                        if (!r_mark_ymUs_())
                        {
                            cursor = limit - v_15;
                            goto lab36_36;
                        }
                    }
                    lab36_36: ;
                    goto lab9_9;
                }
                lab31_31: ;
                cursor = limit - v_8;
                if (!r_mark_DUr())
                {
                    goto lab8_8;
                }
                bra = cursor;
                slice_del();
                int v_16 = limit - cursor;
                {
                    ket = cursor;
                    {
                        int v_17 = limit - cursor;
                        {
                            if (!r_mark_sUnUz())
                            {
                                goto lab39_39;
                            }
                            goto lab38_38;
                        }
                        lab39_39: ;
                        cursor = limit - v_17;
                        {
                            if (!r_mark_lAr())
                            {
                                goto lab40_40;
                            }
                            goto lab38_38;
                        }
                        lab40_40: ;
                        cursor = limit - v_17;
                        {
                            if (!r_mark_yUm())
                            {
                                goto lab41_41;
                            }
                            goto lab38_38;
                        }
                        lab41_41: ;
                        cursor = limit - v_17;
                        {
                            if (!r_mark_sUn())
                            {
                                goto lab42_42;
                            }
                            goto lab38_38;
                        }
                        lab42_42: ;
                        cursor = limit - v_17;
                        {
                            if (!r_mark_yUz())
                            {
                                goto lab43_43;
                            }
                            goto lab38_38;
                        }
                        lab43_43: ;
                        cursor = limit - v_17;
                    }
                    lab38_38: ;
                    if (!r_mark_ymUs_())
                    {
                        cursor = limit - v_16;
                        goto lab37_37;
                    }
                }
                lab37_37: ;
            }
            lab9_9: ;
            bra = cursor;
            slice_del();
        }
        lab8_8: ;
        cursor = limit - v_7;
        if (!B_continue_stemming_noun_suffixes)
        {
            return false;
        }
        int v_18 = limit - cursor;
        {
            {
                int v_19 = limit - cursor;
                {
                    ket = cursor;
                    if (!r_mark_lAr())
                    {
                        goto lab46_46;
                    }
                    bra = cursor;
                    slice_del();
                    int v_20 = limit - cursor;
                    {
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_20;
                            goto lab47_47;
                        }
                    }
                    lab47_47: ;
                    goto lab45_45;
                }
                lab46_46: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    if (!r_check_vowel_harmony())
                    {
                        goto lab48_48;
                    }
                    if (find_among_b(a_11) == 0)
                    {
                        goto lab48_48;
                    }
                    if (!r_mark_suffix_with_optional_n_consonant())
                    {
                        goto lab48_48;
                    }
                    bra = cursor;
                    slice_del();
                    int v_21 = limit - cursor;
                    {
                        {
                            int v_22 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lArI())
                                {
                                    goto lab51_51;
                                }
                                bra = cursor;
                                slice_del();
                                goto lab50_50;
                            }
                            lab51_51: ;
                            cursor = limit - v_22;
                            {
                                ket = cursor;
                                {
                                    int v_23 = limit - cursor;
                                    {
                                        if (!r_mark_possessives())
                                        {
                                            goto lab54_54;
                                        }
                                        goto lab53_53;
                                    }
                                    lab54_54: ;
                                    cursor = limit - v_23;
                                    if (!r_mark_sU())
                                    {
                                        goto lab52_52;
                                    }
                                }
                                lab53_53: ;
                                bra = cursor;
                                slice_del();
                                int v_24 = limit - cursor;
                                {
                                    ket = cursor;
                                    if (!r_mark_lAr())
                                    {
                                        cursor = limit - v_24;
                                        goto lab55_55;
                                    }
                                    bra = cursor;
                                    slice_del();
                                    if (!r_stem_suffix_chain_before_ki())
                                    {
                                        cursor = limit - v_24;
                                        goto lab55_55;
                                    }
                                }
                                lab55_55: ;
                                goto lab50_50;
                            }
                            lab52_52: ;
                            cursor = limit - v_22;
                            ket = cursor;
                            if (!r_mark_lAr())
                            {
                                cursor = limit - v_21;
                                goto lab49_49;
                            }
                            bra = cursor;
                            slice_del();
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                cursor = limit - v_21;
                                goto lab49_49;
                            }
                        }
                        lab50_50: ;
                    }
                    lab49_49: ;
                    goto lab45_45;
                }
                lab48_48: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    {
                        int v_25 = limit - cursor;
                        {
                            if (!r_mark_ndA())
                            {
                                goto lab58_58;
                            }
                            goto lab57_57;
                        }
                        lab58_58: ;
                        cursor = limit - v_25;
                        if (!r_check_vowel_harmony())
                        {
                            goto lab56_56;
                        }
                        if (find_among_b(a_5) == 0)
                        {
                            goto lab56_56;
                        }
                    }
                    lab57_57: ;
                    {
                        int v_26 = limit - cursor;
                        {
                            if (!r_mark_lArI())
                            {
                                goto lab60_60;
                            }
                            bra = cursor;
                            slice_del();
                            goto lab59_59;
                        }
                        lab60_60: ;
                        cursor = limit - v_26;
                        {
                            if (!r_mark_sU())
                            {
                                goto lab61_61;
                            }
                            bra = cursor;
                            slice_del();
                            int v_27 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_27;
                                    goto lab62_62;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_27;
                                    goto lab62_62;
                                }
                            }
                            lab62_62: ;
                            goto lab59_59;
                        }
                        lab61_61: ;
                        cursor = limit - v_26;
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            goto lab56_56;
                        }
                    }
                    lab59_59: ;
                    goto lab45_45;
                }
                lab56_56: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    {
                        int v_28 = limit - cursor;
                        {
                            if (!r_check_vowel_harmony())
                            {
                                goto lab65_65;
                            }
                            if (find_among_b(a_9) == 0)
                            {
                                goto lab65_65;
                            }
                            goto lab64_64;
                        }
                        lab65_65: ;
                        cursor = limit - v_28;
                        if (!r_check_vowel_harmony())
                        {
                            goto lab63_63;
                        }
                        if (find_among_b(a_2) == 0)
                        {
                            goto lab63_63;
                        }
                    }
                    lab64_64: ;
                    {
                        int v_29 = limit - cursor;
                        {
                            if (!r_mark_sU())
                            {
                                goto lab67_67;
                            }
                            bra = cursor;
                            slice_del();
                            int v_30 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_30;
                                    goto lab68_68;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_30;
                                    goto lab68_68;
                                }
                            }
                            lab68_68: ;
                            goto lab66_66;
                        }
                        lab67_67: ;
                        cursor = limit - v_29;
                        if (!r_mark_lArI())
                        {
                            goto lab63_63;
                        }
                    }
                    lab66_66: ;
                    goto lab45_45;
                }
                lab63_63: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    if (!r_check_vowel_harmony())
                    {
                        goto lab69_69;
                    }
                    if (find_among_b(a_8) == 0)
                    {
                        goto lab69_69;
                    }
                    bra = cursor;
                    slice_del();
                    int v_31 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_32 = limit - cursor;
                            {
                                if (!r_mark_possessives())
                                {
                                    goto lab72_72;
                                }
                                bra = cursor;
                                slice_del();
                                int v_33 = limit - cursor;
                                {
                                    ket = cursor;
                                    if (!r_mark_lAr())
                                    {
                                        cursor = limit - v_33;
                                        goto lab73_73;
                                    }
                                    bra = cursor;
                                    slice_del();
                                    if (!r_stem_suffix_chain_before_ki())
                                    {
                                        cursor = limit - v_33;
                                        goto lab73_73;
                                    }
                                }
                                lab73_73: ;
                                goto lab71_71;
                            }
                            lab72_72: ;
                            cursor = limit - v_32;
                            {
                                if (!r_mark_lAr())
                                {
                                    goto lab74_74;
                                }
                                bra = cursor;
                                slice_del();
                                int v_34 = limit - cursor;
                                {
                                    if (!r_stem_suffix_chain_before_ki())
                                    {
                                        cursor = limit - v_34;
                                        goto lab75_75;
                                    }
                                }
                                lab75_75: ;
                                goto lab71_71;
                            }
                            lab74_74: ;
                            cursor = limit - v_32;
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                cursor = limit - v_31;
                                goto lab70_70;
                            }
                        }
                        lab71_71: ;
                    }
                    lab70_70: ;
                    goto lab45_45;
                }
                lab69_69: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    {
                        int v_35 = limit - cursor;
                        {
                            if (!r_mark_nUn())
                            {
                                goto lab78_78;
                            }
                            goto lab77_77;
                        }
                        lab78_78: ;
                        cursor = limit - v_35;
                        if (!r_check_vowel_harmony())
                        {
                            goto lab76_76;
                        }
                        if (find_among_b(a_10) == 0)
                        {
                            goto lab76_76;
                        }
                        if (!r_mark_suffix_with_optional_y_consonant())
                        {
                            goto lab76_76;
                        }
                    }
                    lab77_77: ;
                    bra = cursor;
                    slice_del();
                    int v_36 = limit - cursor;
                    {
                        {
                            int v_37 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    goto lab81_81;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    goto lab81_81;
                                }
                                goto lab80_80;
                            }
                            lab81_81: ;
                            cursor = limit - v_37;
                            {
                                ket = cursor;
                                {
                                    int v_38 = limit - cursor;
                                    {
                                        if (!r_mark_possessives())
                                        {
                                            goto lab84_84;
                                        }
                                        goto lab83_83;
                                    }
                                    lab84_84: ;
                                    cursor = limit - v_38;
                                    if (!r_mark_sU())
                                    {
                                        goto lab82_82;
                                    }
                                }
                                lab83_83: ;
                                bra = cursor;
                                slice_del();
                                int v_39 = limit - cursor;
                                {
                                    ket = cursor;
                                    if (!r_mark_lAr())
                                    {
                                        cursor = limit - v_39;
                                        goto lab85_85;
                                    }
                                    bra = cursor;
                                    slice_del();
                                    if (!r_stem_suffix_chain_before_ki())
                                    {
                                        cursor = limit - v_39;
                                        goto lab85_85;
                                    }
                                }
                                lab85_85: ;
                                goto lab80_80;
                            }
                            lab82_82: ;
                            cursor = limit - v_37;
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                cursor = limit - v_36;
                                goto lab79_79;
                            }
                        }
                        lab80_80: ;
                    }
                    lab79_79: ;
                    goto lab45_45;
                }
                lab76_76: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    if (!r_mark_lArI())
                    {
                        goto lab86_86;
                    }
                    bra = cursor;
                    slice_del();
                    goto lab45_45;
                }
                lab86_86: ;
                cursor = limit - v_19;
                {
                    if (!r_stem_suffix_chain_before_ki())
                    {
                        goto lab87_87;
                    }
                    goto lab45_45;
                }
                lab87_87: ;
                cursor = limit - v_19;
                {
                    ket = cursor;
                    {
                        int v_40 = limit - cursor;
                        {
                            if (!r_mark_DA())
                            {
                                goto lab90_90;
                            }
                            goto lab89_89;
                        }
                        lab90_90: ;
                        cursor = limit - v_40;
                        {
                            if (!r_check_vowel_harmony())
                            {
                                goto lab91_91;
                            }
                            if (!(in_grouping_b(g_U, 105, 305)))
                            {
                                goto lab91_91;
                            }
                            if (!r_mark_suffix_with_optional_y_consonant())
                            {
                                goto lab91_91;
                            }
                            goto lab89_89;
                        }
                        lab91_91: ;
                        cursor = limit - v_40;
                        if (!r_check_vowel_harmony())
                        {
                            goto lab88_88;
                        }
                        if (find_among_b(a_4) == 0)
                        {
                            goto lab88_88;
                        }
                        if (!r_mark_suffix_with_optional_y_consonant())
                        {
                            goto lab88_88;
                        }
                    }
                    lab89_89: ;
                    bra = cursor;
                    slice_del();
                    int v_41 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_42 = limit - cursor;
                            {
                                if (!r_mark_possessives())
                                {
                                    goto lab94_94;
                                }
                                bra = cursor;
                                slice_del();
                                int v_43 = limit - cursor;
                                {
                                    ket = cursor;
                                    if (!r_mark_lAr())
                                    {
                                        cursor = limit - v_43;
                                        goto lab95_95;
                                    }
                                }
                                lab95_95: ;
                                goto lab93_93;
                            }
                            lab94_94: ;
                            cursor = limit - v_42;
                            if (!r_mark_lAr())
                            {
                                cursor = limit - v_41;
                                goto lab92_92;
                            }
                        }
                        lab93_93: ;
                        bra = cursor;
                        slice_del();
                        ket = cursor;
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_41;
                            goto lab92_92;
                        }
                    }
                    lab92_92: ;
                    goto lab45_45;
                }
                lab88_88: ;
                cursor = limit - v_19;
                ket = cursor;
                {
                    int v_44 = limit - cursor;
                    {
                        if (!r_mark_possessives())
                        {
                            goto lab97_97;
                        }
                        goto lab96_96;
                    }
                    lab97_97: ;
                    cursor = limit - v_44;
                    if (!r_mark_sU())
                    {
                        goto lab44_44;
                    }
                }
                lab96_96: ;
                bra = cursor;
                slice_del();
                int v_45 = limit - cursor;
                {
                    ket = cursor;
                    if (!r_mark_lAr())
                    {
                        cursor = limit - v_45;
                        goto lab98_98;
                    }
                    bra = cursor;
                    slice_del();
                    if (!r_stem_suffix_chain_before_ki())
                    {
                        cursor = limit - v_45;
                        goto lab98_98;
                    }
                }
                lab98_98: ;
            }
            lab45_45: ;
        }
        lab44_44: ;
        cursor = limit - v_18;
        cursor = limit_backward;
        limit_backward = cursor;
        cursor = limit;
        {
            int v_46 = limit - cursor;
            {
                if (!(eq_s_b("ad")))
                {
                    goto lab99_99;
                }
                int v_47 = limit - cursor;
                {
                    if (!(eq_s_b("soy")))
                    {
                        cursor = limit - v_47;
                        goto lab100_100;
                    }
                }
                lab100_100: ;
                if (cursor > limit_backward)
                {
                    goto lab99_99;
                }
                return false;
            }
            lab99_99: ;
            cursor = limit - v_46;
        }
        int v_48 = limit - cursor;
        {
            ket = cursor;
            bra = cursor;
            {
                {
                    if (!(eq_s_b("d")))
                    {
                        goto lab103_103;
                    }
                    goto lab102_102;
                }
                lab103_103: ;
                if (!(eq_s_b("g")))
                {
                    goto lab101_101;
                }
            }
            lab102_102: ;
            if (!go_out_grouping_b(g_vowel, 97, 305))
            {
                goto lab101_101;
            }
            {
                int v_49 = limit - cursor;
                {
                    {
                        {
                            if (!(eq_s_b("a")))
                            {
                                goto lab107_107;
                            }
                            goto lab106_106;
                        }
                        lab107_107: ;
                        if (!(eq_s_b("\u0131")))
                        {
                            goto lab105_105;
                        }
                    }
                    lab106_106: ;
                    slice_from("\u0131");
                    goto lab104_104;
                }
                lab105_105: ;
                cursor = limit - v_49;
                {
                    {
                        {
                            if (!(eq_s_b("e")))
                            {
                                goto lab110_110;
                            }
                            goto lab109_109;
                        }
                        lab110_110: ;
                        if (!(eq_s_b("i")))
                        {
                            goto lab108_108;
                        }
                    }
                    lab109_109: ;
                    slice_from("i");
                    goto lab104_104;
                }
                lab108_108: ;
                cursor = limit - v_49;
                {
                    {
                        {
                            if (!(eq_s_b("o")))
                            {
                                goto lab113_113;
                            }
                            goto lab112_112;
                        }
                        lab113_113: ;
                        if (!(eq_s_b("u")))
                        {
                            goto lab111_111;
                        }
                    }
                    lab112_112: ;
                    slice_from("u");
                    goto lab104_104;
                }
                lab111_111: ;
                cursor = limit - v_49;
                {
                    {
                        if (!(eq_s_b("\u00F6")))
                        {
                            goto lab115_115;
                        }
                        goto lab114_114;
                    }
                    lab115_115: ;
                    if (!(eq_s_b("\u00FC")))
                    {
                        goto lab101_101;
                    }
                }
                lab114_114: ;
                slice_from("\u00FC");
            }
            lab104_104: ;
        }
        lab101_101: ;
        cursor = limit - v_48;
        int v_50 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_23);
            if (among_var == 0)
            {
                goto lab116_116;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("p");
                    break;
                case 2:
                    slice_from("\u00E7");
                    break;
                case 3:
                    slice_from("t");
                    break;
                case 4:
                    slice_from("k");
                    break;
            }
        }
        lab116_116: ;
        cursor = limit - v_50;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is TurkishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(TurkishStemmer).FullName!.GetHashCode();
    }
}
