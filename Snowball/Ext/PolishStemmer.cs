// Generated from polish.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class PolishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("by\u015Bcie", -1, -1),
        new Among("bym", -1, -1),
        new Among("by", -1, -1),
        new Among("by\u015Bmy", -1, -1),
        new Among("by\u015B", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("\u0105c", -1, 1),
        new Among("aj\u0105c", 0, 1),
        new Among("sz\u0105c", 0, 2),
        new Among("sz", -1, 1),
        new Among("iejsz", 3, 1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("a", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("\u0105ca", 0, 1),
        new Among("aj\u0105ca", 1, 1),
        new Among("sz\u0105ca", 1, 2),
        new Among("ia", 0, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("sza", 0, 1),
        new Among("iejsza", 5, 1),
        new Among("a\u0142a", 0, 1),
        new Among("ia\u0142a", 7, 1),
        new Among("i\u0142a", 0, 1),
        new Among("\u0105c", -1, 1),
        new Among("aj\u0105c", 10, 1),
        new Among("e", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("\u0105ce", 12, 1),
        new Among("aj\u0105ce", 13, 1),
        new Among("sz\u0105ce", 13, 2),
        new Among("ie", 12, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("cie", 16, 1),
        new Among("acie", 17, 1),
        new Among("ecie", 17, 1),
        new Among("icie", 17, 1),
        new Among("ajcie", 17, 1),
        new Among("li\u015Bcie", 17, 4),
        new Among("ali\u015Bcie", 22, 1),
        new Among("ieli\u015Bcie", 22, 1),
        new Among("ili\u015Bcie", 22, 1),
        new Among("\u0142y\u015Bcie", 17, 4),
        new Among("a\u0142y\u015Bcie", 26, 1),
        new Among("ia\u0142y\u015Bcie", 27, 1),
        new Among("i\u0142y\u015Bcie", 26, 1),
        new Among("sze", 12, 1),
        new Among("iejsze", 30, 1),
        new Among("ach", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("iach", 32, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("ich", -1, 5),
        new Among("ych", -1, 5),
        new Among("i", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("ali", 36, 1),
        new Among("ieli", 36, 1),
        new Among("ili", 36, 1),
        new Among("ami", 36, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("iami", 40, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("imi", 36, 5),
        new Among("ymi", 36, 5),
        new Among("owi", 36, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("iowi", 44, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("aj", -1, 1),
        new Among("ej", -1, 5),
        new Among("iej", 47, 5),
        new Among("am", -1, 1),
        new Among("a\u0142am", 49, 1),
        new Among("ia\u0142am", 50, 1),
        new Among("i\u0142am", 49, 1),
        new Among("em", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("iem", 53, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("a\u0142em", 53, 1),
        new Among("ia\u0142em", 55, 1),
        new Among("i\u0142em", 53, 1),
        new Among("im", -1, 5),
        new Among("om", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("iom", 59, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("ym", -1, 5),
        new Among("o", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("ego", 62, 5),
        new Among("iego", 63, 5),
        new Among("a\u0142o", 62, 1),
        new Among("ia\u0142o", 65, 1),
        new Among("i\u0142o", 62, 1),
        new Among("u", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("iu", 68, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("emu", 68, 5),
        new Among("iemu", 70, 5),
        new Among("\u00F3w", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("y", -1, 5),
        new Among("amy", 73, 1),
        new Among("emy", 73, 1),
        new Among("imy", 73, 1),
        new Among("li\u015Bmy", 73, 4),
        new Among("ali\u015Bmy", 77, 1),
        new Among("ieli\u015Bmy", 77, 1),
        new Among("ili\u015Bmy", 77, 1),
        new Among("\u0142y\u015Bmy", 73, 4),
        new Among("a\u0142y\u015Bmy", 81, 1),
        new Among("ia\u0142y\u015Bmy", 82, 1),
        new Among("i\u0142y\u015Bmy", 81, 1),
        new Among("a\u0142y", 73, 1),
        new Among("ia\u0142y", 85, 1),
        new Among("i\u0142y", 73, 1),
        new Among("asz", -1, 1),
        new Among("esz", -1, 1),
        new Among("isz", -1, 1),
        new Among("\u0105", -1, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("\u0105c\u0105", 91, 1),
        new Among("aj\u0105c\u0105", 92, 1),
        new Among("sz\u0105c\u0105", 92, 2),
        new Among("i\u0105", 91, 1, static s => ((PolishStemmer)s).r_R1()),
        new Among("aj\u0105", 91, 1),
        new Among("sz\u0105", 91, 3),
        new Among("iejsz\u0105", 97, 1),
        new Among("a\u0107", -1, 1),
        new Among("ie\u0107", -1, 1),
        new Among("i\u0107", -1, 1),
        new Among("\u0105\u0107", -1, 1),
        new Among("a\u015B\u0107", -1, 1),
        new Among("e\u015B\u0107", -1, 1),
        new Among("\u0119", -1, 1),
        new Among("sz\u0119", 105, 2),
        new Among("a\u0142", -1, 1),
        new Among("ia\u0142", 107, 1),
        new Among("i\u0142", -1, 1),
        new Among("\u0142a\u015B", -1, 4),
        new Among("a\u0142a\u015B", 110, 1),
        new Among("ia\u0142a\u015B", 111, 1),
        new Among("i\u0142a\u015B", 110, 1),
        new Among("\u0142e\u015B", -1, 4),
        new Among("a\u0142e\u015B", 114, 1),
        new Among("ia\u0142e\u015B", 115, 1),
        new Among("i\u0142e\u015B", 114, 1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("\u0107", -1, 1),
        new Among("\u0144", -1, 2),
        new Among("\u015B", -1, 3),
        new Among("\u017A", -1, 4)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)4, (char)0, (char)16, (char)0, (char)0, (char)1
    };
    private int I_p1;

    private bool r_R1()
    {
        return I_p1 <= cursor;
    }

    public override bool Stem()
    {
        int among_var;
        int v_1 = cursor;
        {
            I_p1 = limit;
            if (!go_out_grouping(g_v, 97, 281))
            {
                goto lab0_0;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 281))
            {
                goto lab0_0;
            }
            cursor++;
            I_p1 = cursor;
        }
        lab0_0: ;
        cursor = v_1;
        {
            int v_2 = cursor;
            {
                {
                    int c = cursor + 2;
                    if (c > limit)
                    {
                        goto lab2_2;
                    }
                    cursor = c;
                }
                limit_backward = cursor;
                cursor = limit;
                int v_3 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab3_3;
                    }
                    int v_4 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    if (find_among_b(a_0) == 0)
                    {
                        limit_backward = v_4;
                        goto lab3_3;
                    }
                    bra = cursor;
                    limit_backward = v_4;
                    slice_del();
                }
                lab3_3: ;
                cursor = limit - v_3;
                ket = cursor;
                among_var = find_among_b(a_2);
                if (among_var == 0)
                {
                    goto lab2_2;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_del();
                        break;
                    case 2:
                        slice_from("s");
                        break;
                    case 3:
                        {
                            int v_5 = limit - cursor;
                            {
                                if (I_p1 > cursor)
                                {
                                    goto lab5_5;
                                }
                                slice_del();
                                goto lab4_4;
                            }
                            lab5_5: ;
                            cursor = limit - v_5;
                            slice_from("s");
                        }
                        lab4_4: ;
                        break;
                    case 4:
                        slice_from("\u0142");
                        break;
                    case 5:
                        slice_del();
                        int v_6 = limit - cursor;
                        {
                            ket = cursor;
                            among_var = find_among_b(a_1);
                            if (among_var == 0)
                            {
                                cursor = limit - v_6;
                                goto lab6_6;
                            }
                            bra = cursor;
                            switch (among_var)
                            {
                                case 1:
                                    slice_del();
                                    break;
                                case 2:
                                    slice_from("s");
                                    break;
                            }
                        }
                        lab6_6: ;
                        break;
                }
                int v_7 = limit - cursor;
                {
                    ket = cursor;
                    if (!(eq_s_b("'")))
                    {
                        cursor = limit - v_7;
                        goto lab7_7;
                    }
                    bra = cursor;
                    slice_del();
                }
                lab7_7: ;
                cursor = limit_backward;
                goto lab1_1;
            }
            lab2_2: ;
            cursor = v_2;
            limit_backward = cursor;
            cursor = limit;
            ket = cursor;
            among_var = find_among_b(a_3);
            if (among_var == 0)
            {
                return false;
            }
            bra = cursor;
            if (cursor <= limit_backward)
            {
                return false;
            }
            switch (among_var)
            {
                case 1:
                    slice_from("c");
                    break;
                case 2:
                    slice_from("n");
                    break;
                case 3:
                    slice_from("s");
                    break;
                case 4:
                    slice_from("z");
                    break;
            }
            cursor = limit_backward;
        }
        lab1_1: ;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is PolishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(PolishStemmer).FullName!.GetHashCode();
    }
}
