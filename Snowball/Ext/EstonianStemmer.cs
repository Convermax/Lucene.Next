// Generated from estonian.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class EstonianStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("gi", -1, 1),
        new Among("ki", -1, 2)
    };

    private static readonly Among[] a_1 =
    {
        new Among("da", -1, 3),
        new Among("mata", -1, 1),
        new Among("b", -1, 3),
        new Among("ksid", -1, 1),
        new Among("nuksid", 3, 1),
        new Among("me", -1, 3),
        new Among("sime", 5, 1),
        new Among("ksime", 6, 1),
        new Among("nuksime", 7, 1),
        new Among("akse", -1, 2),
        new Among("dakse", 9, 1),
        new Among("takse", 9, 1),
        new Among("site", -1, 1),
        new Among("ksite", 12, 1),
        new Among("nuksite", 13, 1),
        new Among("n", -1, 3),
        new Among("sin", 15, 1),
        new Among("ksin", 16, 1),
        new Among("nuksin", 17, 1),
        new Among("daks", -1, 1),
        new Among("taks", -1, 1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("aa", -1, -1),
        new Among("ee", -1, -1),
        new Among("ii", -1, -1),
        new Among("oo", -1, -1),
        new Among("uu", -1, -1),
        new Among("\u00E4\u00E4", -1, -1),
        new Among("\u00F5\u00F5", -1, -1),
        new Among("\u00F6\u00F6", -1, -1),
        new Among("\u00FC\u00FC", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("lane", -1, 1),
        new Among("line", -1, 3),
        new Among("mine", -1, 2),
        new Among("lasse", -1, 1),
        new Among("lisse", -1, 3),
        new Among("misse", -1, 2),
        new Among("lasi", -1, 1),
        new Among("lisi", -1, 3),
        new Among("misi", -1, 2),
        new Among("last", -1, 1),
        new Among("list", -1, 3),
        new Among("mist", -1, 2)
    };

    private static readonly Among[] a_4 =
    {
        new Among("ga", -1, 1),
        new Among("ta", -1, 1),
        new Among("le", -1, 1),
        new Among("sse", -1, 1),
        new Among("l", -1, 1),
        new Among("s", -1, 1),
        new Among("ks", 5, 1),
        new Among("t", -1, 2),
        new Among("lt", 7, 1),
        new Among("st", 7, 1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("", -1, 2),
        new Among("las", 0, 1),
        new Among("lis", 0, 1),
        new Among("mis", 0, 1),
        new Among("t", 0, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("d", -1, 4),
        new Among("sid", 0, 2),
        new Among("de", -1, 4),
        new Among("ikkude", 2, 1),
        new Among("ike", -1, 1),
        new Among("ikke", -1, 1),
        new Among("te", -1, 3)
    };

    private static readonly Among[] a_7 =
    {
        new Among("va", -1, -1),
        new Among("du", -1, -1),
        new Among("nu", -1, -1),
        new Among("tu", -1, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("kk", -1, 1),
        new Among("pp", -1, 2),
        new Among("tt", -1, 3)
    };

    private static readonly Among[] a_9 =
    {
        new Among("ma", -1, -1),
        new Among("mai", -1, 1),
        new Among("m", -1, 1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("joob", -1, 1),
        new Among("jood", -1, 1),
        new Among("joodakse", 1, 1),
        new Among("jooma", -1, 1),
        new Among("joomata", 3, 1),
        new Among("joome", -1, 1),
        new Among("joon", -1, 1),
        new Among("joote", -1, 1),
        new Among("joovad", -1, 1),
        new Among("juua", -1, 1),
        new Among("juuakse", 9, 1),
        new Among("j\u00E4i", -1, 12),
        new Among("j\u00E4id", 11, 12),
        new Among("j\u00E4ime", 11, 12),
        new Among("j\u00E4in", 11, 12),
        new Among("j\u00E4ite", 11, 12),
        new Among("j\u00E4\u00E4b", -1, 12),
        new Among("j\u00E4\u00E4d", -1, 12),
        new Among("j\u00E4\u00E4da", 17, 12),
        new Among("j\u00E4\u00E4dakse", 18, 12),
        new Among("j\u00E4\u00E4di", 17, 12),
        new Among("j\u00E4\u00E4ks", -1, 12),
        new Among("j\u00E4\u00E4ksid", 21, 12),
        new Among("j\u00E4\u00E4ksime", 21, 12),
        new Among("j\u00E4\u00E4ksin", 21, 12),
        new Among("j\u00E4\u00E4ksite", 21, 12),
        new Among("j\u00E4\u00E4ma", -1, 12),
        new Among("j\u00E4\u00E4mata", 26, 12),
        new Among("j\u00E4\u00E4me", -1, 12),
        new Among("j\u00E4\u00E4n", -1, 12),
        new Among("j\u00E4\u00E4te", -1, 12),
        new Among("j\u00E4\u00E4vad", -1, 12),
        new Among("j\u00F5i", -1, 1),
        new Among("j\u00F5id", 32, 1),
        new Among("j\u00F5ime", 32, 1),
        new Among("j\u00F5in", 32, 1),
        new Among("j\u00F5ite", 32, 1),
        new Among("keeb", -1, 4),
        new Among("keed", -1, 4),
        new Among("keedakse", 38, 4),
        new Among("keeks", -1, 4),
        new Among("keeksid", 40, 4),
        new Among("keeksime", 40, 4),
        new Among("keeksin", 40, 4),
        new Among("keeksite", 40, 4),
        new Among("keema", -1, 4),
        new Among("keemata", 45, 4),
        new Among("keeme", -1, 4),
        new Among("keen", -1, 4),
        new Among("kees", -1, 4),
        new Among("keeta", -1, 4),
        new Among("keete", -1, 4),
        new Among("keevad", -1, 4),
        new Among("k\u00E4ia", -1, 8),
        new Among("k\u00E4iakse", 53, 8),
        new Among("k\u00E4ib", -1, 8),
        new Among("k\u00E4id", -1, 8),
        new Among("k\u00E4idi", 56, 8),
        new Among("k\u00E4iks", -1, 8),
        new Among("k\u00E4iksid", 58, 8),
        new Among("k\u00E4iksime", 58, 8),
        new Among("k\u00E4iksin", 58, 8),
        new Among("k\u00E4iksite", 58, 8),
        new Among("k\u00E4ima", -1, 8),
        new Among("k\u00E4imata", 63, 8),
        new Among("k\u00E4ime", -1, 8),
        new Among("k\u00E4in", -1, 8),
        new Among("k\u00E4is", -1, 8),
        new Among("k\u00E4ite", -1, 8),
        new Among("k\u00E4ivad", -1, 8),
        new Among("laob", -1, 16),
        new Among("laod", -1, 16),
        new Among("laoks", -1, 16),
        new Among("laoksid", 72, 16),
        new Among("laoksime", 72, 16),
        new Among("laoksin", 72, 16),
        new Among("laoksite", 72, 16),
        new Among("laome", -1, 16),
        new Among("laon", -1, 16),
        new Among("laote", -1, 16),
        new Among("laovad", -1, 16),
        new Among("loeb", -1, 14),
        new Among("loed", -1, 14),
        new Among("loeks", -1, 14),
        new Among("loeksid", 83, 14),
        new Among("loeksime", 83, 14),
        new Among("loeksin", 83, 14),
        new Among("loeksite", 83, 14),
        new Among("loeme", -1, 14),
        new Among("loen", -1, 14),
        new Among("loete", -1, 14),
        new Among("loevad", -1, 14),
        new Among("loob", -1, 7),
        new Among("lood", -1, 7),
        new Among("loodi", 93, 7),
        new Among("looks", -1, 7),
        new Among("looksid", 95, 7),
        new Among("looksime", 95, 7),
        new Among("looksin", 95, 7),
        new Among("looksite", 95, 7),
        new Among("looma", -1, 7),
        new Among("loomata", 100, 7),
        new Among("loome", -1, 7),
        new Among("loon", -1, 7),
        new Among("loote", -1, 7),
        new Among("loovad", -1, 7),
        new Among("luua", -1, 7),
        new Among("luuakse", 106, 7),
        new Among("l\u00F5i", -1, 6),
        new Among("l\u00F5id", 108, 6),
        new Among("l\u00F5ime", 108, 6),
        new Among("l\u00F5in", 108, 6),
        new Among("l\u00F5ite", 108, 6),
        new Among("l\u00F6\u00F6b", -1, 5),
        new Among("l\u00F6\u00F6d", -1, 5),
        new Among("l\u00F6\u00F6dakse", 114, 5),
        new Among("l\u00F6\u00F6di", 114, 5),
        new Among("l\u00F6\u00F6ks", -1, 5),
        new Among("l\u00F6\u00F6ksid", 117, 5),
        new Among("l\u00F6\u00F6ksime", 117, 5),
        new Among("l\u00F6\u00F6ksin", 117, 5),
        new Among("l\u00F6\u00F6ksite", 117, 5),
        new Among("l\u00F6\u00F6ma", -1, 5),
        new Among("l\u00F6\u00F6mata", 122, 5),
        new Among("l\u00F6\u00F6me", -1, 5),
        new Among("l\u00F6\u00F6n", -1, 5),
        new Among("l\u00F6\u00F6te", -1, 5),
        new Among("l\u00F6\u00F6vad", -1, 5),
        new Among("l\u00FC\u00FCa", -1, 5),
        new Among("l\u00FC\u00FCakse", 128, 5),
        new Among("m\u00FC\u00FCa", -1, 13),
        new Among("m\u00FC\u00FCakse", 130, 13),
        new Among("m\u00FC\u00FCb", -1, 13),
        new Among("m\u00FC\u00FCd", -1, 13),
        new Among("m\u00FC\u00FCdi", 133, 13),
        new Among("m\u00FC\u00FCks", -1, 13),
        new Among("m\u00FC\u00FCksid", 135, 13),
        new Among("m\u00FC\u00FCksime", 135, 13),
        new Among("m\u00FC\u00FCksin", 135, 13),
        new Among("m\u00FC\u00FCksite", 135, 13),
        new Among("m\u00FC\u00FCma", -1, 13),
        new Among("m\u00FC\u00FCmata", 140, 13),
        new Among("m\u00FC\u00FCme", -1, 13),
        new Among("m\u00FC\u00FCn", -1, 13),
        new Among("m\u00FC\u00FCs", -1, 13),
        new Among("m\u00FC\u00FCte", -1, 13),
        new Among("m\u00FC\u00FCvad", -1, 13),
        new Among("n\u00E4eb", -1, 18),
        new Among("n\u00E4ed", -1, 18),
        new Among("n\u00E4eks", -1, 18),
        new Among("n\u00E4eksid", 149, 18),
        new Among("n\u00E4eksime", 149, 18),
        new Among("n\u00E4eksin", 149, 18),
        new Among("n\u00E4eksite", 149, 18),
        new Among("n\u00E4eme", -1, 18),
        new Among("n\u00E4en", -1, 18),
        new Among("n\u00E4ete", -1, 18),
        new Among("n\u00E4evad", -1, 18),
        new Among("n\u00E4gema", -1, 18),
        new Among("n\u00E4gemata", 158, 18),
        new Among("n\u00E4ha", -1, 18),
        new Among("n\u00E4hakse", 160, 18),
        new Among("n\u00E4hti", -1, 18),
        new Among("p\u00F5eb", -1, 15),
        new Among("p\u00F5ed", -1, 15),
        new Among("p\u00F5eks", -1, 15),
        new Among("p\u00F5eksid", 165, 15),
        new Among("p\u00F5eksime", 165, 15),
        new Among("p\u00F5eksin", 165, 15),
        new Among("p\u00F5eksite", 165, 15),
        new Among("p\u00F5eme", -1, 15),
        new Among("p\u00F5en", -1, 15),
        new Among("p\u00F5ete", -1, 15),
        new Among("p\u00F5evad", -1, 15),
        new Among("saab", -1, 2),
        new Among("saad", -1, 2),
        new Among("saada", 175, 2),
        new Among("saadakse", 176, 2),
        new Among("saadi", 175, 2),
        new Among("saaks", -1, 2),
        new Among("saaksid", 179, 2),
        new Among("saaksime", 179, 2),
        new Among("saaksin", 179, 2),
        new Among("saaksite", 179, 2),
        new Among("saama", -1, 2),
        new Among("saamata", 184, 2),
        new Among("saame", -1, 2),
        new Among("saan", -1, 2),
        new Among("saate", -1, 2),
        new Among("saavad", -1, 2),
        new Among("sai", -1, 2),
        new Among("said", 190, 2),
        new Among("saime", 190, 2),
        new Among("sain", 190, 2),
        new Among("saite", 190, 2),
        new Among("s\u00F5i", -1, 9),
        new Among("s\u00F5id", 195, 9),
        new Among("s\u00F5ime", 195, 9),
        new Among("s\u00F5in", 195, 9),
        new Among("s\u00F5ite", 195, 9),
        new Among("s\u00F6\u00F6b", -1, 9),
        new Among("s\u00F6\u00F6d", -1, 9),
        new Among("s\u00F6\u00F6dakse", 201, 9),
        new Among("s\u00F6\u00F6di", 201, 9),
        new Among("s\u00F6\u00F6ks", -1, 9),
        new Among("s\u00F6\u00F6ksid", 204, 9),
        new Among("s\u00F6\u00F6ksime", 204, 9),
        new Among("s\u00F6\u00F6ksin", 204, 9),
        new Among("s\u00F6\u00F6ksite", 204, 9),
        new Among("s\u00F6\u00F6ma", -1, 9),
        new Among("s\u00F6\u00F6mata", 209, 9),
        new Among("s\u00F6\u00F6me", -1, 9),
        new Among("s\u00F6\u00F6n", -1, 9),
        new Among("s\u00F6\u00F6te", -1, 9),
        new Among("s\u00F6\u00F6vad", -1, 9),
        new Among("s\u00FC\u00FCa", -1, 9),
        new Among("s\u00FC\u00FCakse", 215, 9),
        new Among("teeb", -1, 17),
        new Among("teed", -1, 17),
        new Among("teeks", -1, 17),
        new Among("teeksid", 219, 17),
        new Among("teeksime", 219, 17),
        new Among("teeksin", 219, 17),
        new Among("teeksite", 219, 17),
        new Among("teeme", -1, 17),
        new Among("teen", -1, 17),
        new Among("teete", -1, 17),
        new Among("teevad", -1, 17),
        new Among("tegema", -1, 17),
        new Among("tegemata", 228, 17),
        new Among("teha", -1, 17),
        new Among("tehakse", 230, 17),
        new Among("tehti", -1, 17),
        new Among("toob", -1, 10),
        new Among("tood", -1, 10),
        new Among("toodi", 234, 10),
        new Among("tooks", -1, 10),
        new Among("tooksid", 236, 10),
        new Among("tooksime", 236, 10),
        new Among("tooksin", 236, 10),
        new Among("tooksite", 236, 10),
        new Among("tooma", -1, 10),
        new Among("toomata", 241, 10),
        new Among("toome", -1, 10),
        new Among("toon", -1, 10),
        new Among("toote", -1, 10),
        new Among("toovad", -1, 10),
        new Among("tuua", -1, 10),
        new Among("tuuakse", 247, 10),
        new Among("t\u00F5i", -1, 10),
        new Among("t\u00F5id", 249, 10),
        new Among("t\u00F5ime", 249, 10),
        new Among("t\u00F5in", 249, 10),
        new Among("t\u00F5ite", 249, 10),
        new Among("viia", -1, 3),
        new Among("viiakse", 254, 3),
        new Among("viib", -1, 3),
        new Among("viid", -1, 3),
        new Among("viidi", 257, 3),
        new Among("viiks", -1, 3),
        new Among("viiksid", 259, 3),
        new Among("viiksime", 259, 3),
        new Among("viiksin", 259, 3),
        new Among("viiksite", 259, 3),
        new Among("viima", -1, 3),
        new Among("viimata", 264, 3),
        new Among("viime", -1, 3),
        new Among("viin", -1, 3),
        new Among("viisime", -1, 3),
        new Among("viisin", -1, 3),
        new Among("viisite", -1, 3),
        new Among("viite", -1, 3),
        new Among("viivad", -1, 3),
        new Among("v\u00F5ib", -1, 11),
        new Among("v\u00F5id", -1, 11),
        new Among("v\u00F5ida", 274, 11),
        new Among("v\u00F5idakse", 275, 11),
        new Among("v\u00F5idi", 274, 11),
        new Among("v\u00F5iks", -1, 11),
        new Among("v\u00F5iksid", 278, 11),
        new Among("v\u00F5iksime", 278, 11),
        new Among("v\u00F5iksin", 278, 11),
        new Among("v\u00F5iksite", 278, 11),
        new Among("v\u00F5ima", -1, 11),
        new Among("v\u00F5imata", 283, 11),
        new Among("v\u00F5ime", -1, 11),
        new Among("v\u00F5in", -1, 11),
        new Among("v\u00F5is", -1, 11),
        new Among("v\u00F5ite", -1, 11),
        new Among("v\u00F5ivad", -1, 11)
    };

    private static readonly char[] g_V1 =
    {
        (char)17, (char)65, (char)16, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)48, (char)8
    };

    private static readonly char[] g_RV = { (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)68, (char)4, (char)65 };

    private static readonly char[] g_KI =
    {
        (char)117, (char)66, (char)6, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)128, (char)0, (char)0, (char)0, (char)16
    };

    private static readonly char[] g_GI =
    {
        (char)21, (char)123, (char)243, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)48, (char)8
    };

    private bool r_LONGV()
    {
        return find_among_b(a_2) != 0;
    }

    public override bool Stem()
    {
        int among_var;
        int I_p1;
        {
            int v_1 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_10);
                if (among_var == 0)
                {
                    goto lab0_0;
                }
                ket = cursor;
                if (cursor < limit)
                {
                    goto lab0_0;
                }
                switch (among_var)
                {
                    case 1:
                        slice_from("joo");
                        break;
                    case 2:
                        slice_from("saa");
                        break;
                    case 3:
                        slice_from("viima");
                        break;
                    case 4:
                        slice_from("keesi");
                        break;
                    case 5:
                        slice_from("l\u00F6\u00F6");
                        break;
                    case 6:
                        slice_from("l\u00F5i");
                        break;
                    case 7:
                        slice_from("loo");
                        break;
                    case 8:
                        slice_from("k\u00E4isi");
                        break;
                    case 9:
                        slice_from("s\u00F6\u00F6");
                        break;
                    case 10:
                        slice_from("too");
                        break;
                    case 11:
                        slice_from("v\u00F5isi");
                        break;
                    case 12:
                        slice_from("j\u00E4\u00E4ma");
                        break;
                    case 13:
                        slice_from("m\u00FC\u00FCsi");
                        break;
                    case 14:
                        slice_from("luge");
                        break;
                    case 15:
                        slice_from("p\u00F5de");
                        break;
                    case 16:
                        slice_from("ladu");
                        break;
                    case 17:
                        slice_from("tegi");
                        break;
                    case 18:
                        slice_from("n\u00E4gi");
                        break;
                }
                return false;
            }
            lab0_0: ;
            cursor = v_1;
        }
        int v_2 = cursor;
        {
            I_p1 = limit;
            {
                int v_3 = cursor;
                {
                    {
                        int c = cursor + 2;
                        if (c > limit)
                        {
                            goto lab3_3;
                        }
                        cursor = c;
                    }
                    while (true)
                    {
                        {
                            if (!(eq_s("'")))
                            {
                                goto lab5_5;
                            }
                            goto golab4_4;
                        }
                        lab5_5: ;
                        if (cursor >= limit)
                        {
                            goto lab3_3;
                        }
                        cursor++;
                    }
                    golab4_4: ;
                    goto lab2_2;
                }
                lab3_3: ;
                cursor = v_3;
                if (!go_out_grouping(g_V1, 97, 252))
                {
                    goto lab1_1;
                }
                cursor++;
                if (!go_in_grouping(g_V1, 97, 252))
                {
                    goto lab1_1;
                }
                cursor++;
            }
            lab2_2: ;
            I_p1 = cursor;
        }
        lab1_1: ;
        cursor = v_2;
        limit_backward = cursor;
        cursor = limit;
        int v_4 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab6_6;
            }
            int v_5 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_0);
            if (among_var == 0)
            {
                limit_backward = v_5;
                goto lab6_6;
            }
            bra = cursor;
            limit_backward = v_5;
            int v_6 = limit - cursor;
            {
                int c = cursor - 4;
                if (c < limit_backward)
                {
                    goto lab6_6;
                }
                cursor = c;
            }
            cursor = limit - v_6;
            switch (among_var)
            {
                case 1:
                    int v_7 = limit - cursor;
                    if (!(in_grouping_b(g_GI, 97, 252)))
                    {
                        goto lab6_6;
                    }
                    cursor = limit - v_7;
                    {
                        int v_8 = limit - cursor;
                        {
                            if (!r_LONGV())
                            {
                                goto lab7_7;
                            }
                            goto lab6_6;
                        }
                        lab7_7: ;
                        cursor = limit - v_8;
                    }
                    break;
                case 2:
                    if (!(in_grouping_b(g_KI, 98, 382)))
                    {
                        goto lab6_6;
                    }
                    break;
            }
            slice_del();
        }
        lab6_6: ;
        cursor = limit - v_4;
        int v_9 = limit - cursor;
        {
            {
                int v_10 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab10_10;
                    }
                    int v_11 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    among_var = find_among_b(a_1);
                    if (among_var == 0)
                    {
                        limit_backward = v_11;
                        goto lab10_10;
                    }
                    bra = cursor;
                    limit_backward = v_11;
                    switch (among_var)
                    {
                        case 1:
                            slice_del();
                            break;
                        case 2:
                            slice_from("a");
                            break;
                        case 3:
                            if (!(in_grouping_b(g_V1, 97, 252)))
                            {
                                goto lab10_10;
                            }
                            slice_del();
                            break;
                    }
                    goto lab9_9;
                }
                lab10_10: ;
                cursor = limit - v_10;
                int v_12 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab11_11;
                    }
                    int v_13 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    among_var = find_among_b(a_3);
                    if (among_var == 0)
                    {
                        limit_backward = v_13;
                        goto lab11_11;
                    }
                    bra = cursor;
                    limit_backward = v_13;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("lase");
                            break;
                        case 2:
                            slice_from("mise");
                            break;
                        case 3:
                            slice_from("lise");
                            break;
                    }
                }
                lab11_11: ;
                cursor = limit - v_12;
                int v_14 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab12_12;
                    }
                    int v_15 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    among_var = find_among_b(a_4);
                    if (among_var == 0)
                    {
                        limit_backward = v_15;
                        goto lab12_12;
                    }
                    bra = cursor;
                    limit_backward = v_15;
                    switch (among_var)
                    {
                        case 1:
                            {
                                {
                                    if (!(in_grouping_b(g_RV, 39, 117)))
                                    {
                                        goto lab14_14;
                                    }
                                    goto lab13_13;
                                }
                                lab14_14: ;
                                if (!r_LONGV())
                                {
                                    goto lab12_12;
                                }
                            }
                            lab13_13: ;
                            break;
                        case 2:
                            int v_16 = limit - cursor;
                            {
                                int c = cursor - 4;
                                if (c < limit_backward)
                                {
                                    goto lab12_12;
                                }
                                cursor = c;
                            }
                            cursor = limit - v_16;
                            break;
                    }
                    slice_del();
                }
                lab12_12: ;
                cursor = limit - v_14;
                int v_17 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab15_15;
                    }
                    int v_18 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    among_var = find_among_b(a_6);
                    if (among_var == 0)
                    {
                        limit_backward = v_18;
                        goto lab15_15;
                    }
                    bra = cursor;
                    limit_backward = v_18;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("iku");
                            break;
                        case 2:
                            {
                                int v_19 = limit - cursor;
                                {
                                    if (!r_LONGV())
                                    {
                                        goto lab16_16;
                                    }
                                    goto lab15_15;
                                }
                                lab16_16: ;
                                cursor = limit - v_19;
                            }
                            slice_del();
                            break;
                        case 3:
                            {
                                int v_20 = limit - cursor;
                                {
                                    int v_21 = limit - cursor;
                                    {
                                        int c = cursor - 4;
                                        if (c < limit_backward)
                                        {
                                            goto lab18_18;
                                        }
                                        cursor = c;
                                    }
                                    cursor = limit - v_21;
                                    among_var = find_among_b(a_5);
                                    switch (among_var)
                                    {
                                        case 1:
                                            slice_from("e");
                                            break;
                                        case 2:
                                            slice_del();
                                            break;
                                    }
                                    goto lab17_17;
                                }
                                lab18_18: ;
                                cursor = limit - v_20;
                                slice_from("t");
                            }
                            lab17_17: ;
                            break;
                        case 4:
                            {
                                {
                                    if (!(in_grouping_b(g_RV, 39, 117)))
                                    {
                                        goto lab20_20;
                                    }
                                    goto lab19_19;
                                }
                                lab20_20: ;
                                if (!r_LONGV())
                                {
                                    goto lab15_15;
                                }
                            }
                            lab19_19: ;
                            slice_del();
                            break;
                    }
                }
                lab15_15: ;
                cursor = limit - v_17;
                int v_22 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab21_21;
                    }
                    int v_23 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    among_var = find_among_b(a_9);
                    if (among_var == 0)
                    {
                        limit_backward = v_23;
                        goto lab21_21;
                    }
                    bra = cursor;
                    limit_backward = v_23;
                    switch (among_var)
                    {
                        case 1:
                            if (!(in_grouping_b(g_RV, 39, 117)))
                            {
                                goto lab21_21;
                            }
                            break;
                    }
                    slice_del();
                }
                lab21_21: ;
                cursor = limit - v_22;
                int v_24 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab22_22;
                    }
                    int v_25 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    if (!(eq_s_b("i")))
                    {
                        limit_backward = v_25;
                        goto lab22_22;
                    }
                    bra = cursor;
                    limit_backward = v_25;
                    if (!(in_grouping_b(g_RV, 39, 117)))
                    {
                        goto lab22_22;
                    }
                    slice_del();
                }
                lab22_22: ;
                cursor = limit - v_24;
                int v_26 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab23_23;
                    }
                    int v_27 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    if (find_among_b(a_7) == 0)
                    {
                        limit_backward = v_27;
                        goto lab23_23;
                    }
                    bra = cursor;
                    limit_backward = v_27;
                    slice_del();
                }
                lab23_23: ;
                cursor = limit - v_26;
            }
            lab9_9: ;
        }
        cursor = limit - v_9;
        int v_28 = limit - cursor;
        {
            if (!(in_grouping_b(g_V1, 97, 252)))
            {
                goto lab24_24;
            }
            if (I_p1 > cursor)
            {
                goto lab24_24;
            }
            ket = cursor;
            among_var = find_among_b(a_8);
            if (among_var == 0)
            {
                goto lab24_24;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("k");
                    break;
                case 2:
                    slice_from("p");
                    break;
                case 3:
                    slice_from("t");
                    break;
            }
        }
        lab24_24: ;
        cursor = limit - v_28;
        ket = cursor;
        if (!(eq_s_b("'")))
        {
            return false;
        }
        bra = cursor;
        slice_del();
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is EstonianStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(EstonianStemmer).FullName!.GetHashCode();
    }
}
