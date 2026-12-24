// Generated from romanian.sbl by Snowball 3.0.0 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class RomanianStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("\u015F", -1, 1),
        new Among("\u0163", -1, 2)
    };

    private static readonly Among[] a_1 =
    {
        new Among("", -1, 3),
        new Among("I", 0, 1),
        new Among("U", 0, 2)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ea", -1, 3),
        new Among("a\u021Bia", -1, 7),
        new Among("aua", -1, 2),
        new Among("iua", -1, 4),
        new Among("a\u021Bie", -1, 7),
        new Among("ele", -1, 3),
        new Among("ile", -1, 5),
        new Among("iile", 6, 4),
        new Among("iei", -1, 4),
        new Among("atei", -1, 6),
        new Among("ii", -1, 4),
        new Among("ului", -1, 1),
        new Among("ul", -1, 1),
        new Among("elor", -1, 3),
        new Among("ilor", -1, 4),
        new Among("iilor", 14, 4)
    };

    private static readonly Among[] a_3 =
    {
        new Among("icala", -1, 4),
        new Among("iciva", -1, 4),
        new Among("ativa", -1, 5),
        new Among("itiva", -1, 6),
        new Among("icale", -1, 4),
        new Among("a\u021Biune", -1, 5),
        new Among("i\u021Biune", -1, 6),
        new Among("atoare", -1, 5),
        new Among("itoare", -1, 6),
        new Among("\u0103toare", -1, 5),
        new Among("icitate", -1, 4),
        new Among("abilitate", -1, 1),
        new Among("ibilitate", -1, 2),
        new Among("ivitate", -1, 3),
        new Among("icive", -1, 4),
        new Among("ative", -1, 5),
        new Among("itive", -1, 6),
        new Among("icali", -1, 4),
        new Among("atori", -1, 5),
        new Among("icatori", 18, 4),
        new Among("itori", -1, 6),
        new Among("\u0103tori", -1, 5),
        new Among("icitati", -1, 4),
        new Among("abilitati", -1, 1),
        new Among("ivitati", -1, 3),
        new Among("icivi", -1, 4),
        new Among("ativi", -1, 5),
        new Among("itivi", -1, 6),
        new Among("icit\u0103i", -1, 4),
        new Among("abilit\u0103i", -1, 1),
        new Among("ivit\u0103i", -1, 3),
        new Among("icit\u0103\u021Bi", -1, 4),
        new Among("abilit\u0103\u021Bi", -1, 1),
        new Among("ivit\u0103\u021Bi", -1, 3),
        new Among("ical", -1, 4),
        new Among("ator", -1, 5),
        new Among("icator", 35, 4),
        new Among("itor", -1, 6),
        new Among("\u0103tor", -1, 5),
        new Among("iciv", -1, 4),
        new Among("ativ", -1, 5),
        new Among("itiv", -1, 6),
        new Among("ical\u0103", -1, 4),
        new Among("iciv\u0103", -1, 4),
        new Among("ativ\u0103", -1, 5),
        new Among("itiv\u0103", -1, 6)
    };

    private static readonly Among[] a_4 =
    {
        new Among("ica", -1, 1),
        new Among("abila", -1, 1),
        new Among("ibila", -1, 1),
        new Among("oasa", -1, 1),
        new Among("ata", -1, 1),
        new Among("ita", -1, 1),
        new Among("anta", -1, 1),
        new Among("ista", -1, 3),
        new Among("uta", -1, 1),
        new Among("iva", -1, 1),
        new Among("ic", -1, 1),
        new Among("ice", -1, 1),
        new Among("abile", -1, 1),
        new Among("ibile", -1, 1),
        new Among("isme", -1, 3),
        new Among("iune", -1, 2),
        new Among("oase", -1, 1),
        new Among("ate", -1, 1),
        new Among("itate", 17, 1),
        new Among("ite", -1, 1),
        new Among("ante", -1, 1),
        new Among("iste", -1, 3),
        new Among("ute", -1, 1),
        new Among("ive", -1, 1),
        new Among("ici", -1, 1),
        new Among("abili", -1, 1),
        new Among("ibili", -1, 1),
        new Among("iuni", -1, 2),
        new Among("atori", -1, 1),
        new Among("osi", -1, 1),
        new Among("ati", -1, 1),
        new Among("itati", 30, 1),
        new Among("iti", -1, 1),
        new Among("anti", -1, 1),
        new Among("isti", -1, 3),
        new Among("uti", -1, 1),
        new Among("i\u0219ti", -1, 3),
        new Among("ivi", -1, 1),
        new Among("it\u0103i", -1, 1),
        new Among("o\u0219i", -1, 1),
        new Among("it\u0103\u021Bi", -1, 1),
        new Among("abil", -1, 1),
        new Among("ibil", -1, 1),
        new Among("ism", -1, 3),
        new Among("ator", -1, 1),
        new Among("os", -1, 1),
        new Among("at", -1, 1),
        new Among("it", -1, 1),
        new Among("ant", -1, 1),
        new Among("ist", -1, 3),
        new Among("ut", -1, 1),
        new Among("iv", -1, 1),
        new Among("ic\u0103", -1, 1),
        new Among("abil\u0103", -1, 1),
        new Among("ibil\u0103", -1, 1),
        new Among("oas\u0103", -1, 1),
        new Among("at\u0103", -1, 1),
        new Among("it\u0103", -1, 1),
        new Among("ant\u0103", -1, 1),
        new Among("ist\u0103", -1, 3),
        new Among("ut\u0103", -1, 1),
        new Among("iv\u0103", -1, 1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("ea", -1, 1),
        new Among("ia", -1, 1),
        new Among("esc", -1, 1),
        new Among("\u0103sc", -1, 1),
        new Among("ind", -1, 1),
        new Among("\u00E2nd", -1, 1),
        new Among("are", -1, 1),
        new Among("ere", -1, 1),
        new Among("ire", -1, 1),
        new Among("\u00E2re", -1, 1),
        new Among("se", -1, 2),
        new Among("ase", 10, 1),
        new Among("sese", 10, 2),
        new Among("ise", 10, 1),
        new Among("use", 10, 1),
        new Among("\u00E2se", 10, 1),
        new Among("e\u0219te", -1, 1),
        new Among("\u0103\u0219te", -1, 1),
        new Among("eze", -1, 1),
        new Among("ai", -1, 1),
        new Among("eai", 19, 1),
        new Among("iai", 19, 1),
        new Among("sei", -1, 2),
        new Among("e\u0219ti", -1, 1),
        new Among("\u0103\u0219ti", -1, 1),
        new Among("ui", -1, 1),
        new Among("ezi", -1, 1),
        new Among("\u00E2i", -1, 1),
        new Among("a\u0219i", -1, 1),
        new Among("se\u0219i", -1, 2),
        new Among("ase\u0219i", 29, 1),
        new Among("sese\u0219i", 29, 2),
        new Among("ise\u0219i", 29, 1),
        new Among("use\u0219i", 29, 1),
        new Among("\u00E2se\u0219i", 29, 1),
        new Among("i\u0219i", -1, 1),
        new Among("u\u0219i", -1, 1),
        new Among("\u00E2\u0219i", -1, 1),
        new Among("a\u021Bi", -1, 2),
        new Among("ea\u021Bi", 38, 1),
        new Among("ia\u021Bi", 38, 1),
        new Among("e\u021Bi", -1, 2),
        new Among("i\u021Bi", -1, 2),
        new Among("\u00E2\u021Bi", -1, 2),
        new Among("ar\u0103\u021Bi", -1, 1),
        new Among("ser\u0103\u021Bi", -1, 2),
        new Among("aser\u0103\u021Bi", 45, 1),
        new Among("seser\u0103\u021Bi", 45, 2),
        new Among("iser\u0103\u021Bi", 45, 1),
        new Among("user\u0103\u021Bi", 45, 1),
        new Among("\u00E2ser\u0103\u021Bi", 45, 1),
        new Among("ir\u0103\u021Bi", -1, 1),
        new Among("ur\u0103\u021Bi", -1, 1),
        new Among("\u00E2r\u0103\u021Bi", -1, 1),
        new Among("am", -1, 1),
        new Among("eam", 54, 1),
        new Among("iam", 54, 1),
        new Among("em", -1, 2),
        new Among("asem", 57, 1),
        new Among("sesem", 57, 2),
        new Among("isem", 57, 1),
        new Among("usem", 57, 1),
        new Among("\u00E2sem", 57, 1),
        new Among("im", -1, 2),
        new Among("\u00E2m", -1, 2),
        new Among("\u0103m", -1, 2),
        new Among("ar\u0103m", 65, 1),
        new Among("ser\u0103m", 65, 2),
        new Among("aser\u0103m", 67, 1),
        new Among("seser\u0103m", 67, 2),
        new Among("iser\u0103m", 67, 1),
        new Among("user\u0103m", 67, 1),
        new Among("\u00E2ser\u0103m", 67, 1),
        new Among("ir\u0103m", 65, 1),
        new Among("ur\u0103m", 65, 1),
        new Among("\u00E2r\u0103m", 65, 1),
        new Among("au", -1, 1),
        new Among("eau", 76, 1),
        new Among("iau", 76, 1),
        new Among("indu", -1, 1),
        new Among("\u00E2ndu", -1, 1),
        new Among("ez", -1, 1),
        new Among("easc\u0103", -1, 1),
        new Among("ar\u0103", -1, 1),
        new Among("ser\u0103", -1, 2),
        new Among("aser\u0103", 84, 1),
        new Among("seser\u0103", 84, 2),
        new Among("iser\u0103", 84, 1),
        new Among("user\u0103", 84, 1),
        new Among("\u00E2ser\u0103", 84, 1),
        new Among("ir\u0103", -1, 1),
        new Among("ur\u0103", -1, 1),
        new Among("\u00E2r\u0103", -1, 1),
        new Among("eaz\u0103", -1, 1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("a", -1, 1),
        new Among("e", -1, 1),
        new Among("ie", 1, 1),
        new Among("i", -1, 1),
        new Among("\u0103", -1, 1)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)2, (char)32, (char)0, (char)0, (char)4
    };
    private bool B_standard_suffix_removed;
    private int I_p2;
    private int I_p1;
    private int I_pV;

    private bool r_norm()
    {
        int among_var;
        int v_1 = cursor;
        {
            while (true)
            {
                int v_2 = cursor;
                {
                    while (true)
                    {
                        int v_3 = cursor;
                        {
                            bra = cursor;
                            among_var = find_among(a_0);
                            if (among_var == 0)
                            {
                                goto lab3_3;
                            }
                            ket = cursor;
                            switch (among_var)
                            {
                                case 1:
                                    slice_from("\u0219");
                                    break;
                                case 2:
                                    slice_from("\u021B");
                                    break;
                            }
                            cursor = v_3;
                            goto golab2_2;
                        }
                        lab3_3: ;
                        cursor = v_3;
                        if (cursor >= limit)
                        {
                            goto lab1_1;
                        }
                        cursor++;
                    }
                    golab2_2: ;
                    continue;
                }
                lab1_1: ;
                cursor = v_2;
                break;
            }
        }
        cursor = v_1;
        return true;
    }

    private bool r_prelude()
    {
        while (true)
        {
            int v_1 = cursor;
            {
                while (true)
                {
                    int v_2 = cursor;
                    {
                        if (!(in_grouping(g_v, 97, 259)))
                        {
                            goto lab2_2;
                        }
                        bra = cursor;
                        {
                            int v_3 = cursor;
                            {
                                if (!(eq_s("u")))
                                {
                                    goto lab4_4;
                                }
                                ket = cursor;
                                if (!(in_grouping(g_v, 97, 259)))
                                {
                                    goto lab4_4;
                                }
                                slice_from("U");
                                goto lab3_3;
                            }
                            lab4_4: ;
                            cursor = v_3;
                            if (!(eq_s("i")))
                            {
                                goto lab2_2;
                            }
                            ket = cursor;
                            if (!(in_grouping(g_v, 97, 259)))
                            {
                                goto lab2_2;
                            }
                            slice_from("I");
                        }
                        lab3_3: ;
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
                continue;
            }
            lab0_0: ;
            cursor = v_1;
            break;
        }
        return true;
    }

    private bool r_mark_regions()
    {
        I_pV = limit;
        I_p1 = limit;
        I_p2 = limit;
        int v_1 = cursor;
        {
            {
                int v_2 = cursor;
                {
                    if (!(in_grouping(g_v, 97, 259)))
                    {
                        goto lab2_2;
                    }
                    {
                        int v_3 = cursor;
                        {
                            if (!(out_grouping(g_v, 97, 259)))
                            {
                                goto lab4_4;
                            }
                            if (!go_out_grouping(g_v, 97, 259))
                            {
                                goto lab4_4;
                            }
                            cursor++;
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = v_3;
                        if (!(in_grouping(g_v, 97, 259)))
                        {
                            goto lab2_2;
                        }
                        if (!go_in_grouping(g_v, 97, 259))
                        {
                            goto lab2_2;
                        }
                        cursor++;
                    }
                    lab3_3: ;
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = v_2;
                if (!(out_grouping(g_v, 97, 259)))
                {
                    goto lab0_0;
                }
                {
                    int v_4 = cursor;
                    {
                        if (!(out_grouping(g_v, 97, 259)))
                        {
                            goto lab6_6;
                        }
                        if (!go_out_grouping(g_v, 97, 259))
                        {
                            goto lab6_6;
                        }
                        cursor++;
                        goto lab5_5;
                    }
                    lab6_6: ;
                    cursor = v_4;
                    if (!(in_grouping(g_v, 97, 259)))
                    {
                        goto lab0_0;
                    }
                    if (cursor >= limit)
                    {
                        goto lab0_0;
                    }
                    cursor++;
                }
                lab5_5: ;
            }
            lab1_1: ;
            I_pV = cursor;
        }
        lab0_0: ;
        cursor = v_1;
        int v_5 = cursor;
        {
            if (!go_out_grouping(g_v, 97, 259))
            {
                goto lab7_7;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 259))
            {
                goto lab7_7;
            }
            cursor++;
            I_p1 = cursor;
            if (!go_out_grouping(g_v, 97, 259))
            {
                goto lab7_7;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 259))
            {
                goto lab7_7;
            }
            cursor++;
            I_p2 = cursor;
        }
        lab7_7: ;
        cursor = v_5;
        return true;
    }

    private bool r_postlude()
    {
        int among_var;
        while (true)
        {
            int v_1 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_1);
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("i");
                        break;
                    case 2:
                        slice_from("u");
                        break;
                    case 3:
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
            cursor = v_1;
            break;
        }
        return true;
    }

    private bool r_RV()
    {
        return I_pV <= cursor;
    }

    private bool r_R1()
    {
        return I_p1 <= cursor;
    }

    private bool r_R2()
    {
        return I_p2 <= cursor;
    }

    private bool r_step_0()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_2);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        if (!r_R1())
        {
            return false;
        }
        switch (among_var)
        {
            case 1:
                slice_del();
                break;
            case 2:
                slice_from("a");
                break;
            case 3:
                slice_from("e");
                break;
            case 4:
                slice_from("i");
                break;
            case 5:
                {
                    int v_1 = limit - cursor;
                    {
                        if (!(eq_s_b("ab")))
                        {
                            goto lab0_0;
                        }
                        return false;
                    }
                    lab0_0: ;
                    cursor = limit - v_1;
                }
                slice_from("i");
                break;
            case 6:
                slice_from("at");
                break;
            case 7:
                slice_from("a\u021Bi");
                break;
        }
        return true;
    }

    private bool r_combo_suffix()
    {
        int among_var;
        int v_1 = limit - cursor;
        ket = cursor;
        among_var = find_among_b(a_3);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        if (!r_R1())
        {
            return false;
        }
        switch (among_var)
        {
            case 1:
                slice_from("abil");
                break;
            case 2:
                slice_from("ibil");
                break;
            case 3:
                slice_from("iv");
                break;
            case 4:
                slice_from("ic");
                break;
            case 5:
                slice_from("at");
                break;
            case 6:
                slice_from("it");
                break;
        }
        B_standard_suffix_removed = true;
        cursor = limit - v_1;
        return true;
    }

    private bool r_standard_suffix()
    {
        int among_var;
        B_standard_suffix_removed = false;
        while (true)
        {
            int v_1 = limit - cursor;
            {
                if (!r_combo_suffix())
                {
                    goto lab0_0;
                }
                continue;
            }
            lab0_0: ;
            cursor = limit - v_1;
            break;
        }
        ket = cursor;
        among_var = find_among_b(a_4);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        if (!r_R2())
        {
            return false;
        }
        switch (among_var)
        {
            case 1:
                slice_del();
                break;
            case 2:
                if (!(eq_s_b("\u021B")))
                {
                    return false;
                }
                bra = cursor;
                slice_from("t");
                break;
            case 3:
                slice_from("ist");
                break;
        }
        B_standard_suffix_removed = true;
        return true;
    }

    private bool r_verb_suffix()
    {
        int among_var;
        if (cursor < I_pV)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_pV;
        ket = cursor;
        among_var = find_among_b(a_5);
        if (among_var == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                {
                    int v_2 = limit - cursor;
                    {
                        if (!(out_grouping_b(g_v, 97, 259)))
                        {
                            goto lab1_1;
                        }
                        goto lab0_0;
                    }
                    lab1_1: ;
                    cursor = limit - v_2;
                    if (!(eq_s_b("u")))
                    {
                        limit_backward = v_1;
                        return false;
                    }
                }
                lab0_0: ;
                slice_del();
                break;
            case 2:
                slice_del();
                break;
        }
        limit_backward = v_1;
        return true;
    }

    private bool r_vowel_suffix()
    {
        ket = cursor;
        if (find_among_b(a_6) == 0)
        {
            return false;
        }
        bra = cursor;
        if (!r_RV())
        {
            return false;
        }
        slice_del();
        return true;
    }

    public override bool Stem()
    {
        r_norm();
        int v_1 = cursor;
        r_prelude();
        cursor = v_1;
        r_mark_regions();
        limit_backward = cursor;
        cursor = limit;
        int v_2 = limit - cursor;
        r_step_0();
        cursor = limit - v_2;
        int v_3 = limit - cursor;
        r_standard_suffix();
        cursor = limit - v_3;
        int v_4 = limit - cursor;
        {
            {
                int v_5 = limit - cursor;
                {
                    if (!B_standard_suffix_removed)
                    {
                        goto lab2_2;
                    }
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = limit - v_5;
                if (!r_verb_suffix())
                {
                    goto lab0_0;
                }
            }
            lab1_1: ;
        }
        lab0_0: ;
        cursor = limit - v_4;
        int v_6 = limit - cursor;
        r_vowel_suffix();
        cursor = limit - v_6;
        cursor = limit_backward;
        int v_7 = cursor;
        r_postlude();
        cursor = v_7;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is RomanianStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(RomanianStemmer).FullName!.GetHashCode();
    }
}
