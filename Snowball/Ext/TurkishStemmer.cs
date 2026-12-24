// Generated from turkish.sbl by Snowball 3.0.0 - https://snowballstem.org/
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
    private bool B_continue_stemming_noun_suffixes;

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
                int v_3 = limit - cursor;
                {
                    if (!(eq_s_b("n")))
                    {
                        goto lab2_2;
                    }
                    return false;
                }
                lab2_2: ;
                cursor = limit - v_3;
            }
            int v_4 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(in_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_4;
        }
        lab0_0: ;
        return true;
    }

    private bool r_mark_suffix_with_optional_s_consonant()
    {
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
                int v_3 = limit - cursor;
                {
                    if (!(eq_s_b("s")))
                    {
                        goto lab2_2;
                    }
                    return false;
                }
                lab2_2: ;
                cursor = limit - v_3;
            }
            int v_4 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(in_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_4;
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
                int v_3 = limit - cursor;
                {
                    if (!(eq_s_b("y")))
                    {
                        goto lab2_2;
                    }
                    return false;
                }
                lab2_2: ;
                cursor = limit - v_3;
            }
            int v_4 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(in_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_4;
        }
        lab0_0: ;
        return true;
    }

    private bool r_mark_suffix_with_optional_U_vowel()
    {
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
                int v_3 = limit - cursor;
                {
                    if (!(in_grouping_b(g_U, 105, 305)))
                    {
                        goto lab2_2;
                    }
                    return false;
                }
                lab2_2: ;
                cursor = limit - v_3;
            }
            int v_4 = limit - cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            cursor--;
            if (!(out_grouping_b(g_vowel, 97, 305)))
            {
                return false;
            }
            cursor = limit - v_4;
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
        return r_mark_suffix_with_optional_U_vowel();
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
        return r_mark_suffix_with_optional_s_consonant();
    }

    private bool r_mark_lArI()
    {
        return find_among_b(a_1) != 0;
    }

    private bool r_mark_yU()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (!(in_grouping_b(g_U, 105, 305)))
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_nU()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_2) != 0;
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

    private bool r_mark_yA()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_4) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_nA()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_5) != 0;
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

    private bool r_mark_DAn()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_8) != 0;
    }

    private bool r_mark_ndAn()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_9) != 0;
    }

    private bool r_mark_ylA()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_10) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_mark_ki()
    {
        return eq_s_b("ki");
    }

    private bool r_mark_ncA()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        if (find_among_b(a_11) == 0)
        {
            return false;
        }
        return r_mark_suffix_with_optional_n_consonant();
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

    private bool r_mark_nUz()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_17) != 0;
    }

    private bool r_mark_DUr()
    {
        if (!r_check_vowel_harmony())
        {
            return false;
        }
        return find_among_b(a_18) != 0;
    }

    private bool r_mark_cAsInA()
    {
        return find_among_b(a_19) != 0;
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

    private bool r_mark_yken()
    {
        if (!(eq_s_b("ken")))
        {
            return false;
        }
        return r_mark_suffix_with_optional_y_consonant();
    }

    private bool r_stem_nominal_verb_suffixes()
    {
        ket = cursor;
        B_continue_stemming_noun_suffixes = true;
        {
            int v_1 = limit - cursor;
            {
                {
                    int v_2 = limit - cursor;
                    {
                        if (!r_mark_ymUs_())
                        {
                            goto lab3_3;
                        }
                        goto lab2_2;
                    }
                    lab3_3: ;
                    cursor = limit - v_2;
                    {
                        if (!r_mark_yDU())
                        {
                            goto lab4_4;
                        }
                        goto lab2_2;
                    }
                    lab4_4: ;
                    cursor = limit - v_2;
                    {
                        if (!r_mark_ysA())
                        {
                            goto lab5_5;
                        }
                        goto lab2_2;
                    }
                    lab5_5: ;
                    cursor = limit - v_2;
                    if (!r_mark_yken())
                    {
                        goto lab1_1;
                    }
                }
                lab2_2: ;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                if (!r_mark_cAsInA())
                {
                    goto lab6_6;
                }
                {
                    int v_3 = limit - cursor;
                    {
                        if (!r_mark_sUnUz())
                        {
                            goto lab8_8;
                        }
                        goto lab7_7;
                    }
                    lab8_8: ;
                    cursor = limit - v_3;
                    {
                        if (!r_mark_lAr())
                        {
                            goto lab9_9;
                        }
                        goto lab7_7;
                    }
                    lab9_9: ;
                    cursor = limit - v_3;
                    {
                        if (!r_mark_yUm())
                        {
                            goto lab10_10;
                        }
                        goto lab7_7;
                    }
                    lab10_10: ;
                    cursor = limit - v_3;
                    {
                        if (!r_mark_sUn())
                        {
                            goto lab11_11;
                        }
                        goto lab7_7;
                    }
                    lab11_11: ;
                    cursor = limit - v_3;
                    {
                        if (!r_mark_yUz())
                        {
                            goto lab12_12;
                        }
                        goto lab7_7;
                    }
                    lab12_12: ;
                    cursor = limit - v_3;
                }
                lab7_7: ;
                if (!r_mark_ymUs_())
                {
                    goto lab6_6;
                }
                goto lab0_0;
            }
            lab6_6: ;
            cursor = limit - v_1;
            {
                if (!r_mark_lAr())
                {
                    goto lab13_13;
                }
                bra = cursor;
                slice_del();
                int v_4 = limit - cursor;
                {
                    ket = cursor;
                    {
                        int v_5 = limit - cursor;
                        {
                            if (!r_mark_DUr())
                            {
                                goto lab16_16;
                            }
                            goto lab15_15;
                        }
                        lab16_16: ;
                        cursor = limit - v_5;
                        {
                            if (!r_mark_yDU())
                            {
                                goto lab17_17;
                            }
                            goto lab15_15;
                        }
                        lab17_17: ;
                        cursor = limit - v_5;
                        {
                            if (!r_mark_ysA())
                            {
                                goto lab18_18;
                            }
                            goto lab15_15;
                        }
                        lab18_18: ;
                        cursor = limit - v_5;
                        if (!r_mark_ymUs_())
                        {
                            cursor = limit - v_4;
                            goto lab14_14;
                        }
                    }
                    lab15_15: ;
                }
                lab14_14: ;
                B_continue_stemming_noun_suffixes = false;
                goto lab0_0;
            }
            lab13_13: ;
            cursor = limit - v_1;
            {
                if (!r_mark_nUz())
                {
                    goto lab19_19;
                }
                {
                    int v_6 = limit - cursor;
                    {
                        if (!r_mark_yDU())
                        {
                            goto lab21_21;
                        }
                        goto lab20_20;
                    }
                    lab21_21: ;
                    cursor = limit - v_6;
                    if (!r_mark_ysA())
                    {
                        goto lab19_19;
                    }
                }
                lab20_20: ;
                goto lab0_0;
            }
            lab19_19: ;
            cursor = limit - v_1;
            {
                {
                    int v_7 = limit - cursor;
                    {
                        if (!r_mark_sUnUz())
                        {
                            goto lab24_24;
                        }
                        goto lab23_23;
                    }
                    lab24_24: ;
                    cursor = limit - v_7;
                    {
                        if (!r_mark_yUz())
                        {
                            goto lab25_25;
                        }
                        goto lab23_23;
                    }
                    lab25_25: ;
                    cursor = limit - v_7;
                    {
                        if (!r_mark_sUn())
                        {
                            goto lab26_26;
                        }
                        goto lab23_23;
                    }
                    lab26_26: ;
                    cursor = limit - v_7;
                    if (!r_mark_yUm())
                    {
                        goto lab22_22;
                    }
                }
                lab23_23: ;
                bra = cursor;
                slice_del();
                int v_8 = limit - cursor;
                {
                    ket = cursor;
                    if (!r_mark_ymUs_())
                    {
                        cursor = limit - v_8;
                        goto lab27_27;
                    }
                }
                lab27_27: ;
                goto lab0_0;
            }
            lab22_22: ;
            cursor = limit - v_1;
            if (!r_mark_DUr())
            {
                return false;
            }
            bra = cursor;
            slice_del();
            int v_9 = limit - cursor;
            {
                ket = cursor;
                {
                    int v_10 = limit - cursor;
                    {
                        if (!r_mark_sUnUz())
                        {
                            goto lab30_30;
                        }
                        goto lab29_29;
                    }
                    lab30_30: ;
                    cursor = limit - v_10;
                    {
                        if (!r_mark_lAr())
                        {
                            goto lab31_31;
                        }
                        goto lab29_29;
                    }
                    lab31_31: ;
                    cursor = limit - v_10;
                    {
                        if (!r_mark_yUm())
                        {
                            goto lab32_32;
                        }
                        goto lab29_29;
                    }
                    lab32_32: ;
                    cursor = limit - v_10;
                    {
                        if (!r_mark_sUn())
                        {
                            goto lab33_33;
                        }
                        goto lab29_29;
                    }
                    lab33_33: ;
                    cursor = limit - v_10;
                    {
                        if (!r_mark_yUz())
                        {
                            goto lab34_34;
                        }
                        goto lab29_29;
                    }
                    lab34_34: ;
                    cursor = limit - v_10;
                }
                lab29_29: ;
                if (!r_mark_ymUs_())
                {
                    cursor = limit - v_9;
                    goto lab28_28;
                }
            }
            lab28_28: ;
        }
        lab0_0: ;
        bra = cursor;
        slice_del();
        return true;
    }

    private bool r_stem_suffix_chain_before_ki()
    {
        ket = cursor;
        if (!r_mark_ki())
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

    private bool r_stem_noun_suffixes()
    {
        {
            int v_1 = limit - cursor;
            {
                ket = cursor;
                if (!r_mark_lAr())
                {
                    goto lab1_1;
                }
                bra = cursor;
                slice_del();
                int v_2 = limit - cursor;
                {
                    if (!r_stem_suffix_chain_before_ki())
                    {
                        cursor = limit - v_2;
                        goto lab2_2;
                    }
                }
                lab2_2: ;
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                if (!r_mark_ncA())
                {
                    goto lab3_3;
                }
                bra = cursor;
                slice_del();
                int v_3 = limit - cursor;
                {
                    {
                        int v_4 = limit - cursor;
                        {
                            ket = cursor;
                            if (!r_mark_lArI())
                            {
                                goto lab6_6;
                            }
                            bra = cursor;
                            slice_del();
                            goto lab5_5;
                        }
                        lab6_6: ;
                        cursor = limit - v_4;
                        {
                            ket = cursor;
                            {
                                int v_5 = limit - cursor;
                                {
                                    if (!r_mark_possessives())
                                    {
                                        goto lab9_9;
                                    }
                                    goto lab8_8;
                                }
                                lab9_9: ;
                                cursor = limit - v_5;
                                if (!r_mark_sU())
                                {
                                    goto lab7_7;
                                }
                            }
                            lab8_8: ;
                            bra = cursor;
                            slice_del();
                            int v_6 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_6;
                                    goto lab10_10;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_6;
                                    goto lab10_10;
                                }
                            }
                            lab10_10: ;
                            goto lab5_5;
                        }
                        lab7_7: ;
                        cursor = limit - v_4;
                        ket = cursor;
                        if (!r_mark_lAr())
                        {
                            cursor = limit - v_3;
                            goto lab4_4;
                        }
                        bra = cursor;
                        slice_del();
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_3;
                            goto lab4_4;
                        }
                    }
                    lab5_5: ;
                }
                lab4_4: ;
                goto lab0_0;
            }
            lab3_3: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                {
                    int v_7 = limit - cursor;
                    {
                        if (!r_mark_ndA())
                        {
                            goto lab13_13;
                        }
                        goto lab12_12;
                    }
                    lab13_13: ;
                    cursor = limit - v_7;
                    if (!r_mark_nA())
                    {
                        goto lab11_11;
                    }
                }
                lab12_12: ;
                {
                    int v_8 = limit - cursor;
                    {
                        if (!r_mark_lArI())
                        {
                            goto lab15_15;
                        }
                        bra = cursor;
                        slice_del();
                        goto lab14_14;
                    }
                    lab15_15: ;
                    cursor = limit - v_8;
                    {
                        if (!r_mark_sU())
                        {
                            goto lab16_16;
                        }
                        bra = cursor;
                        slice_del();
                        int v_9 = limit - cursor;
                        {
                            ket = cursor;
                            if (!r_mark_lAr())
                            {
                                cursor = limit - v_9;
                                goto lab17_17;
                            }
                            bra = cursor;
                            slice_del();
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                cursor = limit - v_9;
                                goto lab17_17;
                            }
                        }
                        lab17_17: ;
                        goto lab14_14;
                    }
                    lab16_16: ;
                    cursor = limit - v_8;
                    if (!r_stem_suffix_chain_before_ki())
                    {
                        goto lab11_11;
                    }
                }
                lab14_14: ;
                goto lab0_0;
            }
            lab11_11: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                {
                    int v_10 = limit - cursor;
                    {
                        if (!r_mark_ndAn())
                        {
                            goto lab20_20;
                        }
                        goto lab19_19;
                    }
                    lab20_20: ;
                    cursor = limit - v_10;
                    if (!r_mark_nU())
                    {
                        goto lab18_18;
                    }
                }
                lab19_19: ;
                {
                    int v_11 = limit - cursor;
                    {
                        if (!r_mark_sU())
                        {
                            goto lab22_22;
                        }
                        bra = cursor;
                        slice_del();
                        int v_12 = limit - cursor;
                        {
                            ket = cursor;
                            if (!r_mark_lAr())
                            {
                                cursor = limit - v_12;
                                goto lab23_23;
                            }
                            bra = cursor;
                            slice_del();
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                cursor = limit - v_12;
                                goto lab23_23;
                            }
                        }
                        lab23_23: ;
                        goto lab21_21;
                    }
                    lab22_22: ;
                    cursor = limit - v_11;
                    if (!r_mark_lArI())
                    {
                        goto lab18_18;
                    }
                }
                lab21_21: ;
                goto lab0_0;
            }
            lab18_18: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                if (!r_mark_DAn())
                {
                    goto lab24_24;
                }
                bra = cursor;
                slice_del();
                int v_13 = limit - cursor;
                {
                    ket = cursor;
                    {
                        int v_14 = limit - cursor;
                        {
                            if (!r_mark_possessives())
                            {
                                goto lab27_27;
                            }
                            bra = cursor;
                            slice_del();
                            int v_15 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_15;
                                    goto lab28_28;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_15;
                                    goto lab28_28;
                                }
                            }
                            lab28_28: ;
                            goto lab26_26;
                        }
                        lab27_27: ;
                        cursor = limit - v_14;
                        {
                            if (!r_mark_lAr())
                            {
                                goto lab29_29;
                            }
                            bra = cursor;
                            slice_del();
                            int v_16 = limit - cursor;
                            {
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_16;
                                    goto lab30_30;
                                }
                            }
                            lab30_30: ;
                            goto lab26_26;
                        }
                        lab29_29: ;
                        cursor = limit - v_14;
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_13;
                            goto lab25_25;
                        }
                    }
                    lab26_26: ;
                }
                lab25_25: ;
                goto lab0_0;
            }
            lab24_24: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                {
                    int v_17 = limit - cursor;
                    {
                        if (!r_mark_nUn())
                        {
                            goto lab33_33;
                        }
                        goto lab32_32;
                    }
                    lab33_33: ;
                    cursor = limit - v_17;
                    if (!r_mark_ylA())
                    {
                        goto lab31_31;
                    }
                }
                lab32_32: ;
                bra = cursor;
                slice_del();
                int v_18 = limit - cursor;
                {
                    {
                        int v_19 = limit - cursor;
                        {
                            ket = cursor;
                            if (!r_mark_lAr())
                            {
                                goto lab36_36;
                            }
                            bra = cursor;
                            slice_del();
                            if (!r_stem_suffix_chain_before_ki())
                            {
                                goto lab36_36;
                            }
                            goto lab35_35;
                        }
                        lab36_36: ;
                        cursor = limit - v_19;
                        {
                            ket = cursor;
                            {
                                int v_20 = limit - cursor;
                                {
                                    if (!r_mark_possessives())
                                    {
                                        goto lab39_39;
                                    }
                                    goto lab38_38;
                                }
                                lab39_39: ;
                                cursor = limit - v_20;
                                if (!r_mark_sU())
                                {
                                    goto lab37_37;
                                }
                            }
                            lab38_38: ;
                            bra = cursor;
                            slice_del();
                            int v_21 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_21;
                                    goto lab40_40;
                                }
                                bra = cursor;
                                slice_del();
                                if (!r_stem_suffix_chain_before_ki())
                                {
                                    cursor = limit - v_21;
                                    goto lab40_40;
                                }
                            }
                            lab40_40: ;
                            goto lab35_35;
                        }
                        lab37_37: ;
                        cursor = limit - v_19;
                        if (!r_stem_suffix_chain_before_ki())
                        {
                            cursor = limit - v_18;
                            goto lab34_34;
                        }
                    }
                    lab35_35: ;
                }
                lab34_34: ;
                goto lab0_0;
            }
            lab31_31: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                if (!r_mark_lArI())
                {
                    goto lab41_41;
                }
                bra = cursor;
                slice_del();
                goto lab0_0;
            }
            lab41_41: ;
            cursor = limit - v_1;
            {
                if (!r_stem_suffix_chain_before_ki())
                {
                    goto lab42_42;
                }
                goto lab0_0;
            }
            lab42_42: ;
            cursor = limit - v_1;
            {
                ket = cursor;
                {
                    int v_22 = limit - cursor;
                    {
                        if (!r_mark_DA())
                        {
                            goto lab45_45;
                        }
                        goto lab44_44;
                    }
                    lab45_45: ;
                    cursor = limit - v_22;
                    {
                        if (!r_mark_yU())
                        {
                            goto lab46_46;
                        }
                        goto lab44_44;
                    }
                    lab46_46: ;
                    cursor = limit - v_22;
                    if (!r_mark_yA())
                    {
                        goto lab43_43;
                    }
                }
                lab44_44: ;
                bra = cursor;
                slice_del();
                int v_23 = limit - cursor;
                {
                    ket = cursor;
                    {
                        int v_24 = limit - cursor;
                        {
                            if (!r_mark_possessives())
                            {
                                goto lab49_49;
                            }
                            bra = cursor;
                            slice_del();
                            int v_25 = limit - cursor;
                            {
                                ket = cursor;
                                if (!r_mark_lAr())
                                {
                                    cursor = limit - v_25;
                                    goto lab50_50;
                                }
                            }
                            lab50_50: ;
                            goto lab48_48;
                        }
                        lab49_49: ;
                        cursor = limit - v_24;
                        if (!r_mark_lAr())
                        {
                            cursor = limit - v_23;
                            goto lab47_47;
                        }
                    }
                    lab48_48: ;
                    bra = cursor;
                    slice_del();
                    ket = cursor;
                    if (!r_stem_suffix_chain_before_ki())
                    {
                        cursor = limit - v_23;
                        goto lab47_47;
                    }
                }
                lab47_47: ;
                goto lab0_0;
            }
            lab43_43: ;
            cursor = limit - v_1;
            ket = cursor;
            {
                int v_26 = limit - cursor;
                {
                    if (!r_mark_possessives())
                    {
                        goto lab52_52;
                    }
                    goto lab51_51;
                }
                lab52_52: ;
                cursor = limit - v_26;
                if (!r_mark_sU())
                {
                    return false;
                }
            }
            lab51_51: ;
            bra = cursor;
            slice_del();
            int v_27 = limit - cursor;
            {
                ket = cursor;
                if (!r_mark_lAr())
                {
                    cursor = limit - v_27;
                    goto lab53_53;
                }
                bra = cursor;
                slice_del();
                if (!r_stem_suffix_chain_before_ki())
                {
                    cursor = limit - v_27;
                    goto lab53_53;
                }
            }
            lab53_53: ;
        }
        lab0_0: ;
        return true;
    }

    private bool r_post_process_last_consonants()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_23);
        if (among_var == 0)
        {
            return false;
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
        return true;
    }

    private bool r_append_U_to_stems_ending_with_d_or_g()
    {
        ket = cursor;
        bra = cursor;
        {
            int v_1 = limit - cursor;
            {
                if (!(eq_s_b("d")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            if (!(eq_s_b("g")))
            {
                return false;
            }
        }
        lab0_0: ;
        if (!go_out_grouping_b(g_vowel, 97, 305))
        {
            return false;
        }
        {
            int v_2 = limit - cursor;
            {
                {
                    int v_3 = limit - cursor;
                    {
                        if (!(eq_s_b("a")))
                        {
                            goto lab5_5;
                        }
                        goto lab4_4;
                    }
                    lab5_5: ;
                    cursor = limit - v_3;
                    if (!(eq_s_b("\u0131")))
                    {
                        goto lab3_3;
                    }
                }
                lab4_4: ;
                slice_from("\u0131");
                goto lab2_2;
            }
            lab3_3: ;
            cursor = limit - v_2;
            {
                {
                    int v_4 = limit - cursor;
                    {
                        if (!(eq_s_b("e")))
                        {
                            goto lab8_8;
                        }
                        goto lab7_7;
                    }
                    lab8_8: ;
                    cursor = limit - v_4;
                    if (!(eq_s_b("i")))
                    {
                        goto lab6_6;
                    }
                }
                lab7_7: ;
                slice_from("i");
                goto lab2_2;
            }
            lab6_6: ;
            cursor = limit - v_2;
            {
                {
                    int v_5 = limit - cursor;
                    {
                        if (!(eq_s_b("o")))
                        {
                            goto lab11_11;
                        }
                        goto lab10_10;
                    }
                    lab11_11: ;
                    cursor = limit - v_5;
                    if (!(eq_s_b("u")))
                    {
                        goto lab9_9;
                    }
                }
                lab10_10: ;
                slice_from("u");
                goto lab2_2;
            }
            lab9_9: ;
            cursor = limit - v_2;
            {
                int v_6 = limit - cursor;
                {
                    if (!(eq_s_b("\u00F6")))
                    {
                        goto lab13_13;
                    }
                    goto lab12_12;
                }
                lab13_13: ;
                cursor = limit - v_6;
                if (!(eq_s_b("\u00FC")))
                {
                    return false;
                }
            }
            lab12_12: ;
            slice_from("\u00FC");
        }
        lab2_2: ;
        return true;
    }

    private bool r_is_reserved_word()
    {
        if (!(eq_s_b("ad")))
        {
            return false;
        }
        int v_1 = limit - cursor;
        {
            if (!(eq_s_b("soy")))
            {
                cursor = limit - v_1;
                goto lab0_0;
            }
        }
        lab0_0: ;
        if (cursor > limit_backward)
        {
            return false;
        }
        return true;
    }

    private bool r_remove_proper_noun_suffix()
    {
        int v_1 = cursor;
        {
            bra = cursor;
            while (true)
            {
                int v_2 = cursor;
                {
                    {
                        int v_3 = cursor;
                        {
                            if (!(eq_s("'")))
                            {
                                goto lab3_3;
                            }
                            goto lab2_2;
                        }
                        lab3_3: ;
                        cursor = v_3;
                    }
                    cursor = v_2;
                    goto golab1_1;
                }
                lab2_2: ;
                cursor = v_2;
                if (cursor >= limit)
                {
                    goto lab0_0;
                }
                cursor++;
            }
            golab1_1: ;
            ket = cursor;
            slice_del();
        }
        lab0_0: ;
        cursor = v_1;
        int v_4 = cursor;
        {
            {
                int c = cursor + 2;
                if (c > limit)
                {
                    goto lab4_4;
                }
                cursor = c;
            }
            while (true)
            {
                int v_5 = cursor;
                {
                    if (!(eq_s("'")))
                    {
                        goto lab6_6;
                    }
                    cursor = v_5;
                    goto golab5_5;
                }
                lab6_6: ;
                cursor = v_5;
                if (cursor >= limit)
                {
                    goto lab4_4;
                }
                cursor++;
            }
            golab5_5: ;
            bra = cursor;
            cursor = limit;
            ket = cursor;
            slice_del();
        }
        lab4_4: ;
        cursor = v_4;
        return true;
    }

    private bool r_more_than_one_syllable_word()
    {
        int v_1 = cursor;
        for (int v_2 = 2; v_2 > 0; v_2--)
        {
            if (!go_out_grouping(g_vowel, 97, 305))
            {
                return false;
            }
            cursor++;
        }
        cursor = v_1;
        return true;
    }

    private bool r_postlude()
    {
        limit_backward = cursor;
        cursor = limit;
        {
            int v_1 = limit - cursor;
            {
                if (!r_is_reserved_word())
                {
                    goto lab0_0;
                }
                return false;
            }
            lab0_0: ;
            cursor = limit - v_1;
        }
        int v_2 = limit - cursor;
        r_append_U_to_stems_ending_with_d_or_g();
        cursor = limit - v_2;
        int v_3 = limit - cursor;
        r_post_process_last_consonants();
        cursor = limit - v_3;
        cursor = limit_backward;
        return true;
    }

    public override bool Stem()
    {
        r_remove_proper_noun_suffix();
        if (!r_more_than_one_syllable_word())
        {
            return false;
        }
        limit_backward = cursor;
        cursor = limit;
        int v_1 = limit - cursor;
        r_stem_nominal_verb_suffixes();
        cursor = limit - v_1;
        if (!B_continue_stemming_noun_suffixes)
        {
            return false;
        }
        int v_2 = limit - cursor;
        r_stem_noun_suffixes();
        cursor = limit - v_2;
        cursor = limit_backward;
        return r_postlude();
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
