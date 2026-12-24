// Generated from greek.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class GreekStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("", -1, 25),
        new Among("\u0386", 0, 1),
        new Among("\u0388", 0, 5),
        new Among("\u0389", 0, 7),
        new Among("\u038A", 0, 9),
        new Among("\u038C", 0, 15),
        new Among("\u038E", 0, 20),
        new Among("\u038F", 0, 24),
        new Among("\u0390", 0, 7),
        new Among("\u0391", 0, 1),
        new Among("\u0392", 0, 2),
        new Among("\u0393", 0, 3),
        new Among("\u0394", 0, 4),
        new Among("\u0395", 0, 5),
        new Among("\u0396", 0, 6),
        new Among("\u0397", 0, 7),
        new Among("\u0398", 0, 8),
        new Among("\u0399", 0, 9),
        new Among("\u039A", 0, 10),
        new Among("\u039B", 0, 11),
        new Among("\u039C", 0, 12),
        new Among("\u039D", 0, 13),
        new Among("\u039E", 0, 14),
        new Among("\u039F", 0, 15),
        new Among("\u03A0", 0, 16),
        new Among("\u03A1", 0, 17),
        new Among("\u03A3", 0, 18),
        new Among("\u03A4", 0, 19),
        new Among("\u03A5", 0, 20),
        new Among("\u03A6", 0, 21),
        new Among("\u03A7", 0, 22),
        new Among("\u03A8", 0, 23),
        new Among("\u03A9", 0, 24),
        new Among("\u03AA", 0, 9),
        new Among("\u03AB", 0, 20),
        new Among("\u03AC", 0, 1),
        new Among("\u03AD", 0, 5),
        new Among("\u03AE", 0, 7),
        new Among("\u03AF", 0, 9),
        new Among("\u03B0", 0, 20),
        new Among("\u03C2", 0, 18),
        new Among("\u03CA", 0, 7),
        new Among("\u03CB", 0, 20),
        new Among("\u03CC", 0, 15),
        new Among("\u03CD", 0, 20),
        new Among("\u03CE", 0, 24)
    };

    private static readonly Among[] a_1 =
    {
        new Among("\u03C3\u03BA\u03B1\u03B3\u03B9\u03B1", -1, 2),
        new Among("\u03C6\u03B1\u03B3\u03B9\u03B1", -1, 1),
        new Among("\u03BF\u03BB\u03BF\u03B3\u03B9\u03B1", -1, 3),
        new Among("\u03C3\u03BF\u03B3\u03B9\u03B1", -1, 4),
        new Among("\u03C4\u03B1\u03C4\u03BF\u03B3\u03B9\u03B1", -1, 5),
        new Among("\u03BA\u03C1\u03B5\u03B1\u03C4\u03B1", -1, 6),
        new Among("\u03C0\u03B5\u03C1\u03B1\u03C4\u03B1", -1, 7),
        new Among("\u03C4\u03B5\u03C1\u03B1\u03C4\u03B1", -1, 8),
        new Among("\u03B3\u03B5\u03B3\u03BF\u03BD\u03BF\u03C4\u03B1", -1, 11),
        new Among("\u03BA\u03B1\u03B8\u03B5\u03C3\u03C4\u03C9\u03C4\u03B1", -1, 10),
        new Among("\u03C6\u03C9\u03C4\u03B1", -1, 9),
        new Among("\u03C0\u03B5\u03C1\u03B1\u03C4\u03B7", -1, 7),
        new Among("\u03C3\u03BA\u03B1\u03B3\u03B9\u03C9\u03BD", -1, 2),
        new Among("\u03C6\u03B1\u03B3\u03B9\u03C9\u03BD", -1, 1),
        new Among("\u03BF\u03BB\u03BF\u03B3\u03B9\u03C9\u03BD", -1, 3),
        new Among("\u03C3\u03BF\u03B3\u03B9\u03C9\u03BD", -1, 4),
        new Among("\u03C4\u03B1\u03C4\u03BF\u03B3\u03B9\u03C9\u03BD", -1, 5),
        new Among("\u03BA\u03C1\u03B5\u03B1\u03C4\u03C9\u03BD", -1, 6),
        new Among("\u03C0\u03B5\u03C1\u03B1\u03C4\u03C9\u03BD", -1, 7),
        new Among("\u03C4\u03B5\u03C1\u03B1\u03C4\u03C9\u03BD", -1, 8),
        new Among("\u03B3\u03B5\u03B3\u03BF\u03BD\u03BF\u03C4\u03C9\u03BD", -1, 11),
        new Among("\u03BA\u03B1\u03B8\u03B5\u03C3\u03C4\u03C9\u03C4\u03C9\u03BD", -1, 10),
        new Among("\u03C6\u03C9\u03C4\u03C9\u03BD", -1, 9),
        new Among("\u03BA\u03C1\u03B5\u03B1\u03C3", -1, 6),
        new Among("\u03C0\u03B5\u03C1\u03B1\u03C3", -1, 7),
        new Among("\u03C4\u03B5\u03C1\u03B1\u03C3", -1, 8),
        new Among("\u03B3\u03B5\u03B3\u03BF\u03BD\u03BF\u03C3", -1, 11),
        new Among("\u03BA\u03C1\u03B5\u03B1\u03C4\u03BF\u03C3", -1, 6),
        new Among("\u03C0\u03B5\u03C1\u03B1\u03C4\u03BF\u03C3", -1, 7),
        new Among("\u03C4\u03B5\u03C1\u03B1\u03C4\u03BF\u03C3", -1, 8),
        new Among("\u03B3\u03B5\u03B3\u03BF\u03BD\u03BF\u03C4\u03BF\u03C3", -1, 11),
        new Among("\u03BA\u03B1\u03B8\u03B5\u03C3\u03C4\u03C9\u03C4\u03BF\u03C3", -1, 10),
        new Among("\u03C6\u03C9\u03C4\u03BF\u03C3", -1, 9),
        new Among("\u03BA\u03B1\u03B8\u03B5\u03C3\u03C4\u03C9\u03C3", -1, 10),
        new Among("\u03C6\u03C9\u03C3", -1, 9),
        new Among("\u03C3\u03BA\u03B1\u03B3\u03B9\u03BF\u03C5", -1, 2),
        new Among("\u03C6\u03B1\u03B3\u03B9\u03BF\u03C5", -1, 1),
        new Among("\u03BF\u03BB\u03BF\u03B3\u03B9\u03BF\u03C5", -1, 3),
        new Among("\u03C3\u03BF\u03B3\u03B9\u03BF\u03C5", -1, 4),
        new Among("\u03C4\u03B1\u03C4\u03BF\u03B3\u03B9\u03BF\u03C5", -1, 5)
    };

    private static readonly Among[] a_2 =
    {
        new Among("\u03C0\u03B1", -1, 1),
        new Among("\u03BE\u03B1\u03BD\u03B1\u03C0\u03B1", 0, 1),
        new Among("\u03B5\u03C0\u03B1", 0, 1),
        new Among("\u03C0\u03B5\u03C1\u03B9\u03C0\u03B1", 0, 1),
        new Among("\u03B1\u03BD\u03B1\u03BC\u03C0\u03B1", 0, 1),
        new Among("\u03B5\u03BC\u03C0\u03B1", 0, 1),
        new Among("\u03B2", -1, 2),
        new Among("\u03B4\u03B1\u03BD\u03B5", -1, 1),
        new Among("\u03B2\u03B1\u03B8\u03C5\u03C1\u03B9", -1, 2),
        new Among("\u03B2\u03B1\u03C1\u03BA", -1, 2),
        new Among("\u03BC\u03B1\u03C1\u03BA", -1, 2),
        new Among("\u03BB", -1, 2),
        new Among("\u03BC", -1, 2),
        new Among("\u03BA\u03BF\u03C1\u03BD", -1, 2),
        new Among("\u03B1\u03B8\u03C1\u03BF", -1, 1),
        new Among("\u03C3\u03C5\u03BD\u03B1\u03B8\u03C1\u03BF", 14, 1),
        new Among("\u03C0", -1, 2),
        new Among("\u03B9\u03BC\u03C0", 16, 2),
        new Among("\u03C1", -1, 2),
        new Among("\u03BC\u03B1\u03C1", 18, 2),
        new Among("\u03B1\u03BC\u03C0\u03B1\u03C1", 18, 2),
        new Among("\u03B3\u03BA\u03C1", 18, 2),
        new Among("\u03B2\u03BF\u03BB\u03B2\u03BF\u03C1", 18, 2),
        new Among("\u03B3\u03BB\u03C5\u03BA\u03BF\u03C1", 18, 2),
        new Among("\u03C0\u03B9\u03C0\u03B5\u03C1\u03BF\u03C1", 18, 2),
        new Among("\u03C0\u03C1", 18, 2),
        new Among("\u03BC\u03C0\u03C1", 25, 2),
        new Among("\u03B1\u03C1\u03C1", 18, 2),
        new Among("\u03B3\u03BB\u03C5\u03BA\u03C5\u03C1", 18, 2),
        new Among("\u03C0\u03BF\u03BB\u03C5\u03C1", 18, 2),
        new Among("\u03BB\u03BF\u03C5", -1, 2)
    };

    private static readonly Among[] a_3 =
    {
        new Among("\u03B9\u03B6\u03B1", -1, -1),
        new Among("\u03B9\u03B6\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03B1\u03BC\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03BF\u03C5\u03BC\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03BF\u03C5\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03B1\u03C4\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03B5\u03C4\u03B5", -1, -1),
        new Among("\u03B9\u03B6\u03B5\u03B9", -1, -1),
        new Among("\u03B9\u03B6\u03B1\u03BD", -1, -1),
        new Among("\u03B9\u03B6\u03BF\u03C5\u03BD", -1, -1),
        new Among("\u03B9\u03B6\u03B5\u03C3", -1, -1),
        new Among("\u03B9\u03B6\u03B5\u03B9\u03C3", -1, -1),
        new Among("\u03B9\u03B6\u03C9", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("\u03B2\u03B9", -1, -1),
        new Among("\u03BB\u03B9", -1, -1),
        new Among("\u03B1\u03BB", -1, -1),
        new Among("\u03B5\u03BD", -1, -1),
        new Among("\u03C3", -1, -1),
        new Among("\u03C7", -1, -1),
        new Among("\u03C5\u03C8", -1, -1),
        new Among("\u03B6\u03C9", -1, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B1", -1, -1),
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B5", -1, -1),
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B1\u03BC\u03B5", -1, -1),
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B1\u03C4\u03B5", -1, -1),
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B1\u03BD", -1, -1),
        new Among("\u03C9\u03B8\u03B7\u03BA\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("\u03BE\u03B1\u03BD\u03B1\u03C0\u03B1", -1, 1),
        new Among("\u03B5\u03C0\u03B1", -1, 1),
        new Among("\u03C0\u03B5\u03C1\u03B9\u03C0\u03B1", -1, 1),
        new Among("\u03B1\u03BD\u03B1\u03BC\u03C0\u03B1", -1, 1),
        new Among("\u03B5\u03BC\u03C0\u03B1", -1, 1),
        new Among("\u03C7\u03B1\u03C1\u03C4\u03BF\u03C0\u03B1", -1, 1),
        new Among("\u03B5\u03BE\u03B1\u03C1\u03C7\u03B1", -1, 1),
        new Among("\u03B3\u03B5", -1, 2),
        new Among("\u03B3\u03BA\u03B5", -1, 2),
        new Among("\u03BA\u03BB\u03B5", -1, 1),
        new Among("\u03B5\u03BA\u03BB\u03B5", 9, 1),
        new Among("\u03B1\u03C0\u03B5\u03BA\u03BB\u03B5", 10, 1),
        new Among("\u03B1\u03C0\u03BF\u03BA\u03BB\u03B5", 9, 1),
        new Among("\u03B5\u03C3\u03C9\u03BA\u03BB\u03B5", 9, 1),
        new Among("\u03B4\u03B1\u03BD\u03B5", -1, 1),
        new Among("\u03C0\u03B5", -1, 1),
        new Among("\u03B5\u03C0\u03B5", 15, 1),
        new Among("\u03BC\u03B5\u03C4\u03B5\u03C0\u03B5", 16, 1),
        new Among("\u03B5\u03C3\u03B5", -1, 1),
        new Among("\u03B3\u03BA", -1, 2),
        new Among("\u03BC", -1, 2),
        new Among("\u03C0\u03BF\u03C5\u03BA\u03B1\u03BC", 20, 2),
        new Among("\u03BA\u03BF\u03BC", 20, 2),
        new Among("\u03B1\u03BD", -1, 2),
        new Among("\u03BF\u03BB\u03BF", -1, 2),
        new Among("\u03B1\u03B8\u03C1\u03BF", -1, 1),
        new Among("\u03C3\u03C5\u03BD\u03B1\u03B8\u03C1\u03BF", 25, 1),
        new Among("\u03C0", -1, 2),
        new Among("\u03BB\u03B1\u03C1", -1, 2),
        new Among("\u03B4\u03B7\u03BC\u03BF\u03BA\u03C1\u03B1\u03C4", -1, 2),
        new Among("\u03B1\u03C6", -1, 2),
        new Among("\u03B3\u03B9\u03B3\u03B1\u03BD\u03C4\u03BF\u03B1\u03C6", 30, 2)
    };

    private static readonly Among[] a_7 =
    {
        new Among("\u03B9\u03C3\u03B1", -1, -1),
        new Among("\u03B9\u03C3\u03B1\u03BC\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03B1\u03C4\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03B1\u03BD", -1, -1),
        new Among("\u03B9\u03C3\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("\u03BE\u03B1\u03BD\u03B1\u03C0\u03B1", -1, -1),
        new Among("\u03B5\u03C0\u03B1", -1, -1),
        new Among("\u03C0\u03B5\u03C1\u03B9\u03C0\u03B1", -1, -1),
        new Among("\u03B1\u03BD\u03B1\u03BC\u03C0\u03B1", -1, -1),
        new Among("\u03B5\u03BC\u03C0\u03B1", -1, -1),
        new Among("\u03C7\u03B1\u03C1\u03C4\u03BF\u03C0\u03B1", -1, -1),
        new Among("\u03B5\u03BE\u03B1\u03C1\u03C7\u03B1", -1, -1),
        new Among("\u03BA\u03BB\u03B5", -1, -1),
        new Among("\u03B5\u03BA\u03BB\u03B5", 7, -1),
        new Among("\u03B1\u03C0\u03B5\u03BA\u03BB\u03B5", 8, -1),
        new Among("\u03B1\u03C0\u03BF\u03BA\u03BB\u03B5", 7, -1),
        new Among("\u03B5\u03C3\u03C9\u03BA\u03BB\u03B5", 7, -1),
        new Among("\u03B4\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03C0\u03B5", -1, -1),
        new Among("\u03B5\u03C0\u03B5", 13, -1),
        new Among("\u03BC\u03B5\u03C4\u03B5\u03C0\u03B5", 14, -1),
        new Among("\u03B5\u03C3\u03B5", -1, -1),
        new Among("\u03B1\u03B8\u03C1\u03BF", -1, -1),
        new Among("\u03C3\u03C5\u03BD\u03B1\u03B8\u03C1\u03BF", 17, -1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("\u03B9\u03C3\u03BF\u03C5\u03BC\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03BF\u03C5\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03B5\u03C4\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03B5\u03B9", -1, -1),
        new Among("\u03B9\u03C3\u03BF\u03C5\u03BD", -1, -1),
        new Among("\u03B9\u03C3\u03B5\u03B9\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03C9", -1, -1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("\u03B1\u03C4\u03B1", -1, 2),
        new Among("\u03C6\u03B1", -1, 2),
        new Among("\u03B7\u03C6\u03B1", 1, 2),
        new Among("\u03BC\u03B5\u03B3", -1, 2),
        new Among("\u03BB\u03C5\u03B3", -1, 2),
        new Among("\u03B7\u03B4", -1, 2),
        new Among("\u03BA\u03BB\u03B5", -1, 1),
        new Among("\u03B5\u03C3\u03C9\u03BA\u03BB\u03B5", 6, 1),
        new Among("\u03C0\u03BB\u03B5", -1, 1),
        new Among("\u03B4\u03B1\u03BD\u03B5", -1, 1),
        new Among("\u03C3\u03B5", -1, 1),
        new Among("\u03B1\u03C3\u03B5", 10, 1),
        new Among("\u03BA\u03B1\u03B8", -1, 2),
        new Among("\u03B5\u03C7\u03B8", -1, 2),
        new Among("\u03BA\u03B1\u03BA", -1, 2),
        new Among("\u03BC\u03B1\u03BA", -1, 2),
        new Among("\u03C3\u03BA", -1, 2),
        new Among("\u03C6\u03B9\u03BB", -1, 2),
        new Among("\u03BA\u03C5\u03BB", -1, 2),
        new Among("\u03BC", -1, 2),
        new Among("\u03B3\u03B5\u03BC", 19, 2),
        new Among("\u03B1\u03C7\u03BD", -1, 2),
        new Among("\u03C3\u03C5\u03BD\u03B1\u03B8\u03C1\u03BF", -1, 1),
        new Among("\u03C0", -1, 2),
        new Among("\u03B1\u03C0", 23, 2),
        new Among("\u03B5\u03BC\u03C0", 23, 2),
        new Among("\u03B5\u03C5\u03C0", 23, 2),
        new Among("\u03B1\u03C1", -1, 2),
        new Among("\u03B1\u03BF\u03C1", -1, 2),
        new Among("\u03B3\u03C5\u03C1", -1, 2),
        new Among("\u03C7\u03C1", -1, 2),
        new Among("\u03C7\u03C9\u03C1", -1, 2),
        new Among("\u03BA\u03C4", -1, 2),
        new Among("\u03B1\u03BA\u03C4", 32, 2),
        new Among("\u03C7\u03C4", -1, 2),
        new Among("\u03B1\u03C7\u03C4", 34, 2),
        new Among("\u03C4\u03B1\u03C7", -1, 2),
        new Among("\u03C3\u03C7", -1, 2),
        new Among("\u03B1\u03C3\u03C7", 37, 2),
        new Among("\u03C5\u03C8", -1, 2)
    };

    private static readonly Among[] a_11 =
    {
        new Among("\u03B9\u03C3\u03C4\u03B1", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03B7", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03BF\u03B9", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03C9\u03BD", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03BF", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03B5\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03B7\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03BF\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03BF\u03C5\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03C4\u03BF\u03C5", -1, -1)
    };

    private static readonly Among[] a_12 =
    {
        new Among("\u03B5\u03B3\u03BA\u03BB\u03B5", -1, 1),
        new Among("\u03B1\u03C0\u03BF\u03BA\u03BB\u03B5", -1, 1),
        new Among("\u03B4\u03B1\u03BD\u03B5", -1, 2),
        new Among("\u03B1\u03BD\u03C4\u03B9\u03B4\u03B1\u03BD\u03B5", 2, 2),
        new Among("\u03C3\u03B5", -1, 1),
        new Among("\u03BC\u03B5\u03C4\u03B1\u03C3\u03B5", 4, 1),
        new Among("\u03BC\u03B9\u03BA\u03C1\u03BF\u03C3\u03B5", 4, 1)
    };

    private static readonly Among[] a_13 =
    {
        new Among("\u03B1\u03C4\u03BF\u03BC\u03B9\u03BA", -1, 2),
        new Among("\u03B5\u03B8\u03BD\u03B9\u03BA", -1, 4),
        new Among("\u03C4\u03BF\u03C0\u03B9\u03BA", -1, 7),
        new Among("\u03B5\u03BA\u03BB\u03B5\u03BA\u03C4\u03B9\u03BA", -1, 5),
        new Among("\u03C3\u03BA\u03B5\u03C0\u03C4\u03B9\u03BA", -1, 6),
        new Among("\u03B3\u03BD\u03C9\u03C3\u03C4\u03B9\u03BA", -1, 3),
        new Among("\u03B1\u03B3\u03BD\u03C9\u03C3\u03C4\u03B9\u03BA", 5, 1),
        new Among("\u03B1\u03BB\u03B5\u03BE\u03B1\u03BD\u03B4\u03C1\u03B9\u03BD", -1, 8),
        new Among("\u03B8\u03B5\u03B1\u03C4\u03C1\u03B9\u03BD", -1, 10),
        new Among("\u03B2\u03C5\u03B6\u03B1\u03BD\u03C4\u03B9\u03BD", -1, 9)
    };

    private static readonly Among[] a_14 =
    {
        new Among("\u03B9\u03C3\u03BC\u03BF\u03B9", -1, -1),
        new Among("\u03B9\u03C3\u03BC\u03C9\u03BD", -1, -1),
        new Among("\u03B9\u03C3\u03BC\u03BF", -1, -1),
        new Among("\u03B9\u03C3\u03BC\u03BF\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03BC\u03BF\u03C5\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03BC\u03BF\u03C5", -1, -1)
    };

    private static readonly Among[] a_15 =
    {
        new Among("\u03C3", -1, -1),
        new Among("\u03C7", -1, -1)
    };

    private static readonly Among[] a_16 =
    {
        new Among("\u03BF\u03C5\u03B4\u03B1\u03BA\u03B9\u03B1", -1, -1),
        new Among("\u03B1\u03C1\u03B1\u03BA\u03B9\u03B1", -1, -1),
        new Among("\u03BF\u03C5\u03B4\u03B1\u03BA\u03B9", -1, -1),
        new Among("\u03B1\u03C1\u03B1\u03BA\u03B9", -1, -1)
    };

    private static readonly Among[] a_17 =
    {
        new Among("\u03B2", -1, 2),
        new Among("\u03B2\u03B1\u03BC\u03B2", 0, 1),
        new Among("\u03C3\u03BB\u03BF\u03B2", 0, 1),
        new Among("\u03C4\u03C3\u03B5\u03C7\u03BF\u03C3\u03BB\u03BF\u03B2", 2, 1),
        new Among("\u03BA\u03B1\u03C1\u03B4", -1, 2),
        new Among("\u03B6", -1, 2),
        new Among("\u03C4\u03B6", 5, 1),
        new Among("\u03BA", -1, 1),
        new Among("\u03BA\u03B1\u03C0\u03B1\u03BA", 7, 1),
        new Among("\u03C3\u03BF\u03BA", 7, 1),
        new Among("\u03C3\u03BA", 7, 1),
        new Among("\u03B2\u03B1\u03BB", -1, 2),
        new Among("\u03BC\u03B1\u03BB", -1, 1),
        new Among("\u03B3\u03BB", -1, 2),
        new Among("\u03C4\u03C1\u03B9\u03C0\u03BF\u03BB", -1, 2),
        new Among("\u03C0\u03BB", -1, 1),
        new Among("\u03BB\u03BF\u03C5\u03BB", -1, 1),
        new Among("\u03C6\u03C5\u03BB", -1, 1),
        new Among("\u03BA\u03B1\u03B9\u03BC", -1, 1),
        new Among("\u03BA\u03BB\u03B9\u03BC", -1, 1),
        new Among("\u03C6\u03B1\u03C1\u03BC", -1, 1),
        new Among("\u03B3\u03B9\u03B1\u03BD", -1, 2),
        new Among("\u03C3\u03C0\u03B1\u03BD", -1, 1),
        new Among("\u03B7\u03B3\u03BF\u03C5\u03BC\u03B5\u03BD", -1, 2),
        new Among("\u03BA\u03BF\u03BD", -1, 1),
        new Among("\u03BC\u03B1\u03BA\u03C1\u03C5\u03BD", -1, 2),
        new Among("\u03C0", -1, 2),
        new Among("\u03BA\u03B1\u03C4\u03C1\u03B1\u03C0", 26, 1),
        new Among("\u03C1", -1, 1),
        new Among("\u03B2\u03C1", 28, 1),
        new Among("\u03BB\u03B1\u03B2\u03C1", 29, 1),
        new Among("\u03B1\u03BC\u03B2\u03C1", 29, 1),
        new Among("\u03BC\u03B5\u03C1", 28, 1),
        new Among("\u03C0\u03B1\u03C4\u03B5\u03C1", 28, 2),
        new Among("\u03B1\u03BD\u03B8\u03C1", 28, 1),
        new Among("\u03BA\u03BF\u03C1", 28, 1),
        new Among("\u03C3", -1, 1),
        new Among("\u03BD\u03B1\u03B3\u03BA\u03B1\u03C3", 36, 1),
        new Among("\u03C4\u03BF\u03C3", 36, 2),
        new Among("\u03BC\u03BF\u03C5\u03C3\u03C4", -1, 1),
        new Among("\u03C1\u03C5", -1, 1),
        new Among("\u03C6", -1, 1),
        new Among("\u03C3\u03C6", 41, 1),
        new Among("\u03B1\u03BB\u03B9\u03C3\u03C6", 42, 1),
        new Among("\u03BD\u03C5\u03C6", 41, 2),
        new Among("\u03C7", -1, 1)
    };

    private static readonly Among[] a_18 =
    {
        new Among("\u03B1\u03BA\u03B9\u03B1", -1, -1),
        new Among("\u03B1\u03C1\u03B1\u03BA\u03B9\u03B1", 0, -1),
        new Among("\u03B9\u03C4\u03C3\u03B1", -1, -1),
        new Among("\u03B1\u03BA\u03B9", -1, -1),
        new Among("\u03B1\u03C1\u03B1\u03BA\u03B9", 3, -1),
        new Among("\u03B9\u03C4\u03C3\u03C9\u03BD", -1, -1),
        new Among("\u03B9\u03C4\u03C3\u03B1\u03C3", -1, -1),
        new Among("\u03B9\u03C4\u03C3\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_19 =
    {
        new Among("\u03C8\u03B1\u03BB", -1, -1),
        new Among("\u03B1\u03B9\u03C6\u03BD", -1, -1),
        new Among("\u03BF\u03BB\u03BF", -1, -1),
        new Among("\u03B9\u03C1", -1, -1)
    };

    private static readonly Among[] a_20 =
    {
        new Among("\u03B5", -1, -1),
        new Among("\u03C0\u03B1\u03B9\u03C7\u03BD", -1, -1)
    };

    private static readonly Among[] a_21 =
    {
        new Among("\u03B9\u03B4\u03B9\u03B1", -1, -1),
        new Among("\u03B9\u03B4\u03B9\u03C9\u03BD", -1, -1),
        new Among("\u03B9\u03B4\u03B9\u03BF", -1, -1)
    };

    private static readonly Among[] a_22 =
    {
        new Among("\u03B9\u03B2", -1, -1),
        new Among("\u03B4", -1, -1),
        new Among("\u03C6\u03C1\u03B1\u03B3\u03BA", -1, -1),
        new Among("\u03BB\u03C5\u03BA", -1, -1),
        new Among("\u03BF\u03B2\u03B5\u03BB", -1, -1),
        new Among("\u03BC\u03B7\u03BD", -1, -1),
        new Among("\u03C1", -1, -1)
    };

    private static readonly Among[] a_23 =
    {
        new Among("\u03B9\u03C3\u03BA\u03B5", -1, -1),
        new Among("\u03B9\u03C3\u03BA\u03BF", -1, -1),
        new Among("\u03B9\u03C3\u03BA\u03BF\u03C3", -1, -1),
        new Among("\u03B9\u03C3\u03BA\u03BF\u03C5", -1, -1)
    };

    private static readonly Among[] a_24 =
    {
        new Among("\u03B1\u03B4\u03C9\u03BD", -1, -1),
        new Among("\u03B1\u03B4\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_25 =
    {
        new Among("\u03B3\u03B9\u03B1\u03B3\u03B9", -1, -1),
        new Among("\u03B8\u03B5\u03B9", -1, -1),
        new Among("\u03BF\u03BA", -1, -1),
        new Among("\u03BC\u03B1\u03BC", -1, -1),
        new Among("\u03BC\u03B1\u03BD", -1, -1),
        new Among("\u03BC\u03C0\u03B1\u03BC\u03C0", -1, -1),
        new Among("\u03C0\u03B5\u03B8\u03B5\u03C1", -1, -1),
        new Among("\u03C0\u03B1\u03C4\u03B5\u03C1", -1, -1),
        new Among("\u03BA\u03C5\u03C1", -1, -1),
        new Among("\u03BD\u03C4\u03B1\u03BD\u03C4", -1, -1)
    };

    private static readonly Among[] a_26 =
    {
        new Among("\u03B5\u03B4\u03C9\u03BD", -1, -1),
        new Among("\u03B5\u03B4\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_27 =
    {
        new Among("\u03BC\u03B9\u03BB", -1, -1),
        new Among("\u03B4\u03B1\u03C0", -1, -1),
        new Among("\u03B3\u03B7\u03C0", -1, -1),
        new Among("\u03B9\u03C0", -1, -1),
        new Among("\u03B5\u03BC\u03C0", -1, -1),
        new Among("\u03BF\u03C0", -1, -1),
        new Among("\u03BA\u03C1\u03B1\u03C3\u03C0", -1, -1),
        new Among("\u03C5\u03C0", -1, -1)
    };

    private static readonly Among[] a_28 =
    {
        new Among("\u03BF\u03C5\u03B4\u03C9\u03BD", -1, -1),
        new Among("\u03BF\u03C5\u03B4\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_29 =
    {
        new Among("\u03C4\u03C1\u03B1\u03B3", -1, -1),
        new Among("\u03C6\u03B5", -1, -1),
        new Among("\u03BA\u03B1\u03BB\u03B9\u03B1\u03BA", -1, -1),
        new Among("\u03B1\u03C1\u03BA", -1, -1),
        new Among("\u03C3\u03BA", -1, -1),
        new Among("\u03C0\u03B5\u03C4\u03B1\u03BB", -1, -1),
        new Among("\u03B2\u03B5\u03BB", -1, -1),
        new Among("\u03BB\u03BF\u03C5\u03BB", -1, -1),
        new Among("\u03C6\u03BB", -1, -1),
        new Among("\u03C7\u03BD", -1, -1),
        new Among("\u03C0\u03BB\u03B5\u03BE", -1, -1),
        new Among("\u03C3\u03C0", -1, -1),
        new Among("\u03C6\u03C1", -1, -1),
        new Among("\u03C3", -1, -1),
        new Among("\u03BB\u03B9\u03C7", -1, -1)
    };

    private static readonly Among[] a_30 =
    {
        new Among("\u03B5\u03C9\u03BD", -1, -1),
        new Among("\u03B5\u03C9\u03C3", -1, -1)
    };

    private static readonly Among[] a_31 =
    {
        new Among("\u03B4", -1, -1),
        new Among("\u03B9\u03B4", 0, -1),
        new Among("\u03B8", -1, -1),
        new Among("\u03B3\u03B1\u03BB", -1, -1),
        new Among("\u03B5\u03BB", -1, -1),
        new Among("\u03BD", -1, -1),
        new Among("\u03C0", -1, -1),
        new Among("\u03C0\u03B1\u03C1", -1, -1)
    };

    private static readonly Among[] a_32 =
    {
        new Among("\u03B9\u03B1", -1, -1),
        new Among("\u03B9\u03C9\u03BD", -1, -1),
        new Among("\u03B9\u03BF\u03C5", -1, -1)
    };

    private static readonly Among[] a_33 =
    {
        new Among("\u03B9\u03BA\u03B1", -1, -1),
        new Among("\u03B9\u03BA\u03C9\u03BD", -1, -1),
        new Among("\u03B9\u03BA\u03BF", -1, -1),
        new Among("\u03B9\u03BA\u03BF\u03C5", -1, -1)
    };

    private static readonly Among[] a_34 =
    {
        new Among("\u03B1\u03B4", -1, -1),
        new Among("\u03C3\u03C5\u03BD\u03B1\u03B4", 0, -1),
        new Among("\u03BA\u03B1\u03C4\u03B1\u03B4", 0, -1),
        new Among("\u03B1\u03BD\u03C4\u03B9\u03B4", -1, -1),
        new Among("\u03B5\u03BD\u03B4", -1, -1),
        new Among("\u03C6\u03C5\u03BB\u03BF\u03B4", -1, -1),
        new Among("\u03C5\u03C0\u03BF\u03B4", -1, -1),
        new Among("\u03C0\u03C1\u03C9\u03C4\u03BF\u03B4", -1, -1),
        new Among("\u03B5\u03BE\u03C9\u03B4", -1, -1),
        new Among("\u03B7\u03B8", -1, -1),
        new Among("\u03B1\u03BD\u03B7\u03B8", 9, -1),
        new Among("\u03BE\u03B9\u03BA", -1, -1),
        new Among("\u03B1\u03BB", -1, -1),
        new Among("\u03B1\u03BC\u03BC\u03BF\u03C7\u03B1\u03BB", 12, -1),
        new Among("\u03C3\u03C5\u03BD\u03BF\u03BC\u03B7\u03BB", -1, -1),
        new Among("\u03BC\u03C0\u03BF\u03BB", -1, -1),
        new Among("\u03BC\u03BF\u03C5\u03BB", -1, -1),
        new Among("\u03C4\u03C3\u03B1\u03BC", -1, -1),
        new Among("\u03B2\u03C1\u03C9\u03BC", -1, -1),
        new Among("\u03B1\u03BC\u03B1\u03BD", -1, -1),
        new Among("\u03BC\u03C0\u03B1\u03BD", -1, -1),
        new Among("\u03BA\u03B1\u03BB\u03BB\u03B9\u03BD", -1, -1),
        new Among("\u03C0\u03BF\u03C3\u03C4\u03B5\u03BB\u03BD", -1, -1),
        new Among("\u03C6\u03B9\u03BB\u03BF\u03BD", -1, -1),
        new Among("\u03BA\u03B1\u03BB\u03C0", -1, -1),
        new Among("\u03B3\u03B5\u03C1", -1, -1),
        new Among("\u03C7\u03B1\u03C3", -1, -1),
        new Among("\u03BC\u03C0\u03BF\u03C3", -1, -1),
        new Among("\u03C0\u03BB\u03B9\u03B1\u03C4\u03C3", -1, -1),
        new Among("\u03C0\u03B5\u03C4\u03C3", -1, -1),
        new Among("\u03C0\u03B9\u03C4\u03C3", -1, -1),
        new Among("\u03C6\u03C5\u03C3", -1, -1),
        new Among("\u03BC\u03C0\u03B1\u03B3\u03B9\u03B1\u03C4", -1, -1),
        new Among("\u03BD\u03B9\u03C4", -1, -1),
        new Among("\u03C0\u03B9\u03BA\u03B1\u03BD\u03C4", -1, -1),
        new Among("\u03C3\u03B5\u03C1\u03C4", -1, -1)
    };

    private static readonly Among[] a_35 =
    {
        new Among("\u03B1\u03B3\u03B1\u03BC\u03B5", -1, -1),
        new Among("\u03B7\u03BA\u03B1\u03BC\u03B5", -1, -1),
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B1\u03BC\u03B5", 1, -1),
        new Among("\u03B7\u03C3\u03B1\u03BC\u03B5", -1, -1),
        new Among("\u03BF\u03C5\u03C3\u03B1\u03BC\u03B5", -1, -1)
    };

    private static readonly Among[] a_36 =
    {
        new Among("\u03B2\u03BF\u03C5\u03B2", -1, -1),
        new Among("\u03BE\u03B5\u03B8", -1, -1),
        new Among("\u03C0\u03B5\u03B8", -1, -1),
        new Among("\u03B1\u03C0\u03BF\u03B8", -1, -1),
        new Among("\u03B1\u03C0\u03BF\u03BA", -1, -1),
        new Among("\u03BF\u03C5\u03BB", -1, -1),
        new Among("\u03B1\u03BD\u03B1\u03C0", -1, -1),
        new Among("\u03C0\u03B9\u03BA\u03C1", -1, -1),
        new Among("\u03C0\u03BF\u03C4", -1, -1),
        new Among("\u03B1\u03C0\u03BF\u03C3\u03C4", -1, -1),
        new Among("\u03C7", -1, -1),
        new Among("\u03C3\u03B9\u03C7", 10, -1)
    };

    private static readonly Among[] a_37 =
    {
        new Among("\u03C4\u03C1", -1, -1),
        new Among("\u03C4\u03C3", -1, -1)
    };

    private static readonly Among[] a_38 =
    {
        new Among("\u03B1\u03B3\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B7\u03BA\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B1\u03BD\u03B5", 1, -1),
        new Among("\u03B7\u03C3\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03BF\u03C5\u03C3\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03BF\u03BD\u03C4\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03BF\u03BD\u03C4\u03B1\u03BD\u03B5", 5, -1),
        new Among("\u03BF\u03C5\u03BD\u03C4\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03BF\u03C5\u03BD\u03C4\u03B1\u03BD\u03B5", 7, -1),
        new Among("\u03BF\u03C4\u03B1\u03BD\u03B5", -1, -1),
        new Among("\u03B9\u03BF\u03C4\u03B1\u03BD\u03B5", 9, -1)
    };

    private static readonly Among[] a_39 =
    {
        new Among("\u03C4\u03B1\u03B2", -1, -1),
        new Among("\u03BD\u03C4\u03B1\u03B2", 0, -1),
        new Among("\u03C8\u03B7\u03BB\u03BF\u03C4\u03B1\u03B2", 0, -1),
        new Among("\u03BB\u03B9\u03B2", -1, -1),
        new Among("\u03BA\u03BB\u03B9\u03B2", 3, -1),
        new Among("\u03BE\u03B7\u03C1\u03BF\u03BA\u03BB\u03B9\u03B2", 4, -1),
        new Among("\u03B3", -1, -1),
        new Among("\u03B1\u03B3", 6, -1),
        new Among("\u03C4\u03C1\u03B1\u03B3", 7, -1),
        new Among("\u03C4\u03C3\u03B1\u03B3", 7, -1),
        new Among("\u03B1\u03B8\u03B9\u03B3\u03B3", 6, -1),
        new Among("\u03C4\u03C3\u03B9\u03B3\u03B3", 6, -1),
        new Among("\u03B1\u03C4\u03C3\u03B9\u03B3\u03B3", 11, -1),
        new Among("\u03C3\u03C4\u03B5\u03B3", 6, -1),
        new Among("\u03B1\u03C0\u03B7\u03B3", 6, -1),
        new Among("\u03C3\u03B9\u03B3", 6, -1),
        new Among("\u03B1\u03BD\u03BF\u03C1\u03B3", 6, -1),
        new Among("\u03B5\u03BD\u03BF\u03C1\u03B3", 6, -1),
        new Among("\u03BA\u03B1\u03BB\u03C0\u03BF\u03C5\u03B6", -1, -1),
        new Among("\u03B8", -1, -1),
        new Among("\u03BC\u03C9\u03B1\u03BC\u03B5\u03B8", 19, -1),
        new Among("\u03C0\u03B9\u03B8", 19, -1),
        new Among("\u03B1\u03C0\u03B9\u03B8", 21, -1),
        new Among("\u03B4\u03B5\u03BA", -1, -1),
        new Among("\u03C0\u03B5\u03BB\u03B5\u03BA", -1, -1),
        new Among("\u03B9\u03BA", -1, -1),
        new Among("\u03B1\u03BD\u03B9\u03BA", 25, -1),
        new Among("\u03B2\u03BF\u03C5\u03BB\u03BA", -1, -1),
        new Among("\u03B2\u03B1\u03C3\u03BA", -1, -1),
        new Among("\u03B2\u03C1\u03B1\u03C7\u03C5\u03BA", -1, -1),
        new Among("\u03B3\u03B1\u03BB", -1, -1),
        new Among("\u03BA\u03B1\u03C4\u03B1\u03B3\u03B1\u03BB", 30, -1),
        new Among("\u03BF\u03BB\u03BF\u03B3\u03B1\u03BB", 30, -1),
        new Among("\u03B2\u03B1\u03B8\u03C5\u03B3\u03B1\u03BB", 30, -1),
        new Among("\u03BC\u03B5\u03BB", -1, -1),
        new Among("\u03BA\u03B1\u03C3\u03C4\u03B5\u03BB", -1, -1),
        new Among("\u03C0\u03BF\u03C1\u03C4\u03BF\u03BB", -1, -1),
        new Among("\u03C0\u03BB", -1, -1),
        new Among("\u03B4\u03B9\u03C0\u03BB", 37, -1),
        new Among("\u03BB\u03B1\u03BF\u03C0\u03BB", 37, -1),
        new Among("\u03C8\u03C5\u03C7\u03BF\u03C0\u03BB", 37, -1),
        new Among("\u03BF\u03C5\u03BB", -1, -1),
        new Among("\u03BC", -1, -1),
        new Among("\u03BF\u03BB\u03B9\u03B3\u03BF\u03B4\u03B1\u03BC", 42, -1),
        new Among("\u03BC\u03BF\u03C5\u03C3\u03BF\u03C5\u03BB\u03BC", 42, -1),
        new Among("\u03B4\u03C1\u03B1\u03B4\u03BF\u03C5\u03BC", 42, -1),
        new Among("\u03B2\u03C1\u03B1\u03C7\u03BC", 42, -1),
        new Among("\u03BD", -1, -1),
        new Among("\u03B1\u03BC\u03B5\u03C1\u03B9\u03BA\u03B1\u03BD", 47, -1),
        new Among("\u03C0", -1, -1),
        new Among("\u03B1\u03B4\u03B1\u03C0", 49, -1),
        new Among("\u03C7\u03B1\u03BC\u03B7\u03BB\u03BF\u03B4\u03B1\u03C0", 49, -1),
        new Among("\u03C0\u03BF\u03BB\u03C5\u03B4\u03B1\u03C0", 49, -1),
        new Among("\u03BA\u03BF\u03C0", 49, -1),
        new Among("\u03C5\u03C0\u03BF\u03BA\u03BF\u03C0", 53, -1),
        new Among("\u03C4\u03C3\u03BF\u03C0", 49, -1),
        new Among("\u03C3\u03C0", 49, -1),
        new Among("\u03B5\u03C1", -1, -1),
        new Among("\u03B3\u03B5\u03C1", 57, -1),
        new Among("\u03B2\u03B5\u03C4\u03B5\u03C1", 57, -1),
        new Among("\u03BB\u03BF\u03C5\u03B8\u03B7\u03C1", -1, -1),
        new Among("\u03BA\u03BF\u03C1\u03BC\u03BF\u03C1", -1, -1),
        new Among("\u03C0\u03B5\u03C1\u03B9\u03C4\u03C1", -1, -1),
        new Among("\u03BF\u03C5\u03C1", -1, -1),
        new Among("\u03C3", -1, -1),
        new Among("\u03B2\u03B1\u03C3", 64, -1),
        new Among("\u03C0\u03BF\u03BB\u03B9\u03C3", 64, -1),
        new Among("\u03C3\u03B1\u03C1\u03B1\u03BA\u03B1\u03C4\u03C3", 64, -1),
        new Among("\u03B8\u03C5\u03C3", 64, -1),
        new Among("\u03B4\u03B9\u03B1\u03C4", -1, -1),
        new Among("\u03C0\u03BB\u03B1\u03C4", -1, -1),
        new Among("\u03C4\u03C3\u03B1\u03C1\u03BB\u03B1\u03C4", -1, -1),
        new Among("\u03C4\u03B5\u03C4", -1, -1),
        new Among("\u03C0\u03BF\u03C5\u03C1\u03B9\u03C4", -1, -1),
        new Among("\u03C3\u03BF\u03C5\u03BB\u03C4", -1, -1),
        new Among("\u03BC\u03B1\u03B9\u03BD\u03C4", -1, -1),
        new Among("\u03B6\u03C9\u03BD\u03C4", -1, -1),
        new Among("\u03BA\u03B1\u03C3\u03C4", -1, -1),
        new Among("\u03C6", -1, -1),
        new Among("\u03B4\u03B9\u03B1\u03C6", 78, -1),
        new Among("\u03C3\u03C4\u03B5\u03C6", 78, -1),
        new Among("\u03C6\u03C9\u03C4\u03BF\u03C3\u03C4\u03B5\u03C6", 80, -1),
        new Among("\u03C0\u03B5\u03C1\u03B7\u03C6", 78, -1),
        new Among("\u03C5\u03C0\u03B5\u03C1\u03B7\u03C6", 82, -1),
        new Among("\u03BA\u03BF\u03B9\u03BB\u03B1\u03C1\u03C6", 78, -1),
        new Among("\u03C0\u03B5\u03BD\u03C4\u03B1\u03C1\u03C6", 78, -1),
        new Among("\u03BF\u03C1\u03C6", 78, -1),
        new Among("\u03C7", -1, -1),
        new Among("\u03B1\u03BC\u03B7\u03C7", 87, -1),
        new Among("\u03B2\u03B9\u03BF\u03BC\u03B7\u03C7", 87, -1),
        new Among("\u03BC\u03B5\u03B3\u03BB\u03BF\u03B2\u03B9\u03BF\u03BC\u03B7\u03C7", 89, -1),
        new Among("\u03BA\u03B1\u03C0\u03BD\u03BF\u03B2\u03B9\u03BF\u03BC\u03B7\u03C7", 89, -1),
        new Among("\u03BC\u03B9\u03BA\u03C1\u03BF\u03B2\u03B9\u03BF\u03BC\u03B7\u03C7", 89, -1),
        new Among("\u03C0\u03BF\u03BB\u03C5\u03BC\u03B7\u03C7", 87, -1),
        new Among("\u03BB\u03B9\u03C7", 87, -1)
    };

    private static readonly Among[] a_40 =
    {
        new Among("\u03B5\u03BD\u03B4", -1, -1),
        new Among("\u03C3\u03C5\u03BD\u03B4", -1, -1),
        new Among("\u03BF\u03B4", -1, -1),
        new Among("\u03B4\u03B9\u03B1\u03B8", -1, -1),
        new Among("\u03BA\u03B1\u03B8", -1, -1),
        new Among("\u03C1\u03B1\u03B8", -1, -1),
        new Among("\u03C4\u03B1\u03B8", -1, -1),
        new Among("\u03C4\u03B9\u03B8", -1, -1),
        new Among("\u03B5\u03BA\u03B8", -1, -1),
        new Among("\u03B5\u03BD\u03B8", -1, -1),
        new Among("\u03C3\u03C5\u03BD\u03B8", -1, -1),
        new Among("\u03C1\u03BF\u03B8", -1, -1),
        new Among("\u03C5\u03C0\u03B5\u03C1\u03B8", -1, -1),
        new Among("\u03C3\u03B8", -1, -1),
        new Among("\u03B5\u03C5\u03B8", -1, -1),
        new Among("\u03B1\u03C1\u03BA", -1, -1),
        new Among("\u03C9\u03C6\u03B5\u03BB", -1, -1),
        new Among("\u03B2\u03BF\u03BB", -1, -1),
        new Among("\u03B1\u03B9\u03BD", -1, -1),
        new Among("\u03C0\u03BF\u03BD", -1, -1),
        new Among("\u03C1\u03BF\u03BD", -1, -1),
        new Among("\u03C3\u03C5\u03BD", -1, -1),
        new Among("\u03B2\u03B1\u03C1", -1, -1),
        new Among("\u03B2\u03C1", -1, -1),
        new Among("\u03B1\u03B9\u03C1", -1, -1),
        new Among("\u03C6\u03BF\u03C1", -1, -1),
        new Among("\u03B5\u03C5\u03C1", -1, -1),
        new Among("\u03C0\u03C5\u03C1", -1, -1),
        new Among("\u03C7\u03C9\u03C1", -1, -1),
        new Among("\u03BD\u03B5\u03C4", -1, -1),
        new Among("\u03C3\u03C7", -1, -1)
    };

    private static readonly Among[] a_41 =
    {
        new Among("\u03C0\u03B1\u03B3", -1, -1),
        new Among("\u03B4", -1, -1),
        new Among("\u03B1\u03B4", 1, -1),
        new Among("\u03B8", -1, -1),
        new Among("\u03B1\u03B8", 3, -1),
        new Among("\u03C4\u03BF\u03BA", -1, -1),
        new Among("\u03C3\u03BA", -1, -1),
        new Among("\u03C0\u03B1\u03C1\u03B1\u03BA\u03B1\u03BB", -1, -1),
        new Among("\u03C3\u03BA\u03B5\u03BB", -1, -1),
        new Among("\u03B1\u03C0\u03BB", -1, -1),
        new Among("\u03B5\u03BC", -1, -1),
        new Among("\u03B1\u03BD", -1, -1),
        new Among("\u03B2\u03B5\u03BD", -1, -1),
        new Among("\u03B2\u03B1\u03C1\u03BF\u03BD", -1, -1),
        new Among("\u03BA\u03BF\u03C0", -1, -1),
        new Among("\u03C3\u03B5\u03C1\u03C0", -1, -1),
        new Among("\u03B1\u03B2\u03B1\u03C1", -1, -1),
        new Among("\u03B5\u03BD\u03B1\u03C1", -1, -1),
        new Among("\u03B1\u03B2\u03C1", -1, -1),
        new Among("\u03BC\u03C0\u03BF\u03C1", -1, -1),
        new Among("\u03B8\u03B1\u03C1\u03C1", -1, -1),
        new Among("\u03BD\u03C4\u03C1", -1, -1),
        new Among("\u03C5", -1, -1),
        new Among("\u03BD\u03B9\u03C6", -1, -1),
        new Among("\u03C3\u03C5\u03C1\u03C6", -1, -1)
    };

    private static readonly Among[] a_42 =
    {
        new Among("\u03BF\u03BD\u03C4\u03B1\u03C3", -1, -1),
        new Among("\u03C9\u03BD\u03C4\u03B1\u03C3", -1, -1)
    };

    private static readonly Among[] a_43 =
    {
        new Among("\u03BF\u03BC\u03B1\u03C3\u03C4\u03B5", -1, -1),
        new Among("\u03B9\u03BF\u03BC\u03B1\u03C3\u03C4\u03B5", 0, -1)
    };

    private static readonly Among[] a_44 =
    {
        new Among("\u03C0", -1, -1),
        new Among("\u03B1\u03C0", 0, -1),
        new Among("\u03B1\u03BA\u03B1\u03C4\u03B1\u03C0", 1, -1),
        new Among("\u03C3\u03C5\u03BC\u03C0", 0, -1),
        new Among("\u03B1\u03C3\u03C5\u03BC\u03C0", 3, -1),
        new Among("\u03B1\u03BC\u03B5\u03C4\u03B1\u03BC\u03C6", -1, -1)
    };

    private static readonly Among[] a_45 =
    {
        new Among("\u03B6", -1, -1),
        new Among("\u03B1\u03BB", -1, -1),
        new Among("\u03C0\u03B1\u03C1\u03B1\u03BA\u03B1\u03BB", 1, -1),
        new Among("\u03B5\u03BA\u03C4\u03B5\u03BB", -1, -1),
        new Among("\u03BC", -1, -1),
        new Among("\u03BE", -1, -1),
        new Among("\u03C0\u03C1\u03BF", -1, -1),
        new Among("\u03B1\u03C1", -1, -1),
        new Among("\u03BD\u03B9\u03C3", -1, -1)
    };

    private static readonly Among[] a_46 =
    {
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B1", -1, -1),
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B5", -1, -1),
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_47 =
    {
        new Among("\u03C0\u03B9\u03B8", -1, -1),
        new Among("\u03BF\u03B8", -1, -1),
        new Among("\u03BD\u03B1\u03C1\u03B8", -1, -1),
        new Among("\u03C3\u03BA\u03BF\u03C5\u03BB", -1, -1),
        new Among("\u03C3\u03BA\u03C9\u03BB", -1, -1),
        new Among("\u03C3\u03C6", -1, -1)
    };

    private static readonly Among[] a_48 =
    {
        new Among("\u03B8", -1, -1),
        new Among("\u03B4\u03B9\u03B1\u03B8", 0, -1),
        new Among("\u03C0\u03B1\u03C1\u03B1\u03BA\u03B1\u03C4\u03B1\u03B8", 0, -1),
        new Among("\u03C3\u03C5\u03BD\u03B8", 0, -1),
        new Among("\u03C0\u03C1\u03BF\u03C3\u03B8", 0, -1)
    };

    private static readonly Among[] a_49 =
    {
        new Among("\u03B7\u03BA\u03B1", -1, -1),
        new Among("\u03B7\u03BA\u03B5", -1, -1),
        new Among("\u03B7\u03BA\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_50 =
    {
        new Among("\u03C6\u03B1\u03B3", -1, -1),
        new Among("\u03BB\u03B7\u03B3", -1, -1),
        new Among("\u03C6\u03C1\u03C5\u03B4", -1, -1),
        new Among("\u03BC\u03B1\u03BD\u03C4\u03B9\u03BB", -1, -1),
        new Among("\u03BC\u03B1\u03BB\u03BB", -1, -1),
        new Among("\u03BF\u03BC", -1, -1),
        new Among("\u03B2\u03BB\u03B5\u03C0", -1, -1),
        new Among("\u03C0\u03BF\u03B4\u03B1\u03C1", -1, -1),
        new Among("\u03BA\u03C5\u03BC\u03B1\u03C4", -1, -1),
        new Among("\u03C0\u03C1\u03C9\u03C4", -1, -1),
        new Among("\u03BB\u03B1\u03C7", -1, -1),
        new Among("\u03C0\u03B1\u03BD\u03C4\u03B1\u03C7", -1, -1)
    };

    private static readonly Among[] a_51 =
    {
        new Among("\u03C4\u03C3\u03B1", -1, -1),
        new Among("\u03C7\u03B1\u03B4", -1, -1),
        new Among("\u03BC\u03B5\u03B4", -1, -1),
        new Among("\u03BB\u03B1\u03BC\u03C0\u03B9\u03B4", -1, -1),
        new Among("\u03B4\u03B5", -1, -1),
        new Among("\u03C0\u03BB\u03B5", -1, -1),
        new Among("\u03BC\u03B5\u03C3\u03B1\u03B6", -1, -1),
        new Among("\u03B4\u03B5\u03C3\u03C0\u03BF\u03B6", -1, -1),
        new Among("\u03B1\u03B9\u03B8", -1, -1),
        new Among("\u03C6\u03B1\u03C1\u03BC\u03B1\u03BA", -1, -1),
        new Among("\u03B1\u03B3\u03BA", -1, -1),
        new Among("\u03B1\u03BD\u03B7\u03BA", -1, -1),
        new Among("\u03BB", -1, -1),
        new Among("\u03BC", -1, -1),
        new Among("\u03B1\u03BC", 13, -1),
        new Among("\u03B2\u03C1\u03BF\u03BC", 13, -1),
        new Among("\u03C5\u03C0\u03BF\u03C4\u03B5\u03B9\u03BD", -1, -1),
        new Among("\u03B5\u03BA\u03BB\u03B9\u03C0", -1, -1),
        new Among("\u03C1", -1, -1),
        new Among("\u03B5\u03BD\u03B4\u03B9\u03B1\u03C6\u03B5\u03C1", 18, -1),
        new Among("\u03B1\u03BD\u03B1\u03C1\u03C1", 18, -1),
        new Among("\u03C0\u03B1\u03C4", -1, -1),
        new Among("\u03BA\u03B1\u03B8\u03B1\u03C1\u03B5\u03C5", -1, -1),
        new Among("\u03B4\u03B5\u03C5\u03C4\u03B5\u03C1\u03B5\u03C5", -1, -1),
        new Among("\u03BB\u03B5\u03C7", -1, -1)
    };

    private static readonly Among[] a_52 =
    {
        new Among("\u03BF\u03C5\u03C3\u03B1", -1, -1),
        new Among("\u03BF\u03C5\u03C3\u03B5", -1, -1),
        new Among("\u03BF\u03C5\u03C3\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_53 =
    {
        new Among("\u03C0\u03B5\u03BB", -1, 1),
        new Among("\u03BB\u03BB", -1, 1),
        new Among("\u03C3\u03BC\u03B7\u03BD", -1, 1),
        new Among("\u03C1\u03C0", -1, 1),
        new Among("\u03C0\u03C1", -1, 1),
        new Among("\u03C6\u03C1", -1, 1),
        new Among("\u03C7\u03BF\u03C1\u03C4", -1, 1),
        new Among("\u03BF\u03C6", -1, 1),
        new Among("\u03C8\u03BF\u03C6", 7, -1),
        new Among("\u03C3\u03C6", -1, 1),
        new Among("\u03BB\u03BF\u03C7", -1, 1),
        new Among("\u03BD\u03B1\u03C5\u03BB\u03BF\u03C7", 10, -1)
    };

    private static readonly Among[] a_54 =
    {
        new Among("\u03B1\u03BC\u03B1\u03BB\u03BB\u03B9", -1, -1),
        new Among("\u03BB", -1, -1),
        new Among("\u03B1\u03BC\u03B1\u03BB", 1, -1),
        new Among("\u03BC", -1, -1),
        new Among("\u03BF\u03C5\u03BB\u03B1\u03BC", 3, -1),
        new Among("\u03B5\u03BD", -1, -1),
        new Among("\u03B4\u03B5\u03C1\u03B2\u03B5\u03BD", 5, -1),
        new Among("\u03C0", -1, -1),
        new Among("\u03B1\u03B5\u03B9\u03C0", 7, -1),
        new Among("\u03B1\u03C1\u03C4\u03B9\u03C0", 7, -1),
        new Among("\u03C3\u03C5\u03BC\u03C0", 7, -1),
        new Among("\u03BD\u03B5\u03BF\u03C0", 7, -1),
        new Among("\u03BA\u03C1\u03BF\u03BA\u03B1\u03BB\u03BF\u03C0", 7, -1),
        new Among("\u03BF\u03BB\u03BF\u03C0", 7, -1),
        new Among("\u03C0\u03C1\u03BF\u03C3\u03C9\u03C0\u03BF\u03C0", 7, -1),
        new Among("\u03C3\u03B9\u03B4\u03B7\u03C1\u03BF\u03C0", 7, -1),
        new Among("\u03B4\u03C1\u03BF\u03C3\u03BF\u03C0", 7, -1),
        new Among("\u03B1\u03C3\u03C0", 7, -1),
        new Among("\u03B1\u03BD\u03C5\u03C0", 7, -1),
        new Among("\u03C1", -1, -1),
        new Among("\u03B1\u03C3\u03C0\u03B1\u03C1", 19, -1),
        new Among("\u03C7\u03B1\u03C1", 19, -1),
        new Among("\u03B1\u03C7\u03B1\u03C1", 21, -1),
        new Among("\u03B1\u03C0\u03B5\u03C1", 19, -1),
        new Among("\u03C4\u03C1", 19, -1),
        new Among("\u03BF\u03C5\u03C1", 19, -1),
        new Among("\u03C4", -1, -1),
        new Among("\u03B4\u03B9\u03B1\u03C4", 26, -1),
        new Among("\u03B5\u03C0\u03B9\u03C4", 26, -1),
        new Among("\u03C3\u03C5\u03BD\u03C4", 26, -1),
        new Among("\u03BF\u03BC\u03BF\u03C4", 26, -1),
        new Among("\u03BD\u03BF\u03BC\u03BF\u03C4", 30, -1),
        new Among("\u03B1\u03C0\u03BF\u03C4", 26, -1),
        new Among("\u03C5\u03C0\u03BF\u03C4", 26, -1),
        new Among("\u03B1\u03B2\u03B1\u03C3\u03C4", 26, -1),
        new Among("\u03B1\u03B9\u03BC\u03BF\u03C3\u03C4", 26, -1),
        new Among("\u03C0\u03C1\u03BF\u03C3\u03C4", 26, -1),
        new Among("\u03B1\u03BD\u03C5\u03C3\u03C4", 26, -1),
        new Among("\u03BD\u03B1\u03C5", -1, -1),
        new Among("\u03B1\u03C6", -1, -1),
        new Among("\u03BE\u03B5\u03C6", -1, -1),
        new Among("\u03B1\u03B4\u03B7\u03C6", -1, -1),
        new Among("\u03C0\u03B1\u03BC\u03C6", -1, -1),
        new Among("\u03C0\u03BF\u03BB\u03C5\u03C6", -1, -1)
    };

    private static readonly Among[] a_55 =
    {
        new Among("\u03B1\u03B3\u03B1", -1, -1),
        new Among("\u03B1\u03B3\u03B5", -1, -1),
        new Among("\u03B1\u03B3\u03B5\u03C3", -1, -1)
    };

    private static readonly Among[] a_56 =
    {
        new Among("\u03B7\u03C3\u03B1", -1, -1),
        new Among("\u03B7\u03C3\u03B5", -1, -1),
        new Among("\u03B7\u03C3\u03BF\u03C5", -1, -1)
    };

    private static readonly Among[] a_57 =
    {
        new Among("\u03BD", -1, -1),
        new Among("\u03B4\u03C9\u03B4\u03B5\u03BA\u03B1\u03BD", 0, -1),
        new Among("\u03B5\u03C0\u03C4\u03B1\u03BD", 0, -1),
        new Among("\u03BC\u03B5\u03B3\u03B1\u03BB\u03BF\u03BD", 0, -1),
        new Among("\u03B5\u03C1\u03B7\u03BC\u03BF\u03BD", 0, -1),
        new Among("\u03C7\u03B5\u03C1\u03C3\u03BF\u03BD", 0, -1)
    };

    private static readonly Among[] a_58 =
    {
        new Among("\u03C3\u03B2", -1, -1),
        new Among("\u03B1\u03C3\u03B2", 0, -1),
        new Among("\u03B1\u03C0\u03BB", -1, -1),
        new Among("\u03B1\u03B5\u03B9\u03BC\u03BD", -1, -1),
        new Among("\u03C7\u03C1", -1, -1),
        new Among("\u03B1\u03C7\u03C1", 4, -1),
        new Among("\u03BA\u03BF\u03B9\u03BD\u03BF\u03C7\u03C1", 4, -1),
        new Among("\u03B4\u03C5\u03C3\u03C7\u03C1", 4, -1),
        new Among("\u03B5\u03C5\u03C7\u03C1", 4, -1),
        new Among("\u03C0\u03B1\u03BB\u03B9\u03BC\u03C8", -1, -1)
    };

    private static readonly Among[] a_59 =
    {
        new Among("\u03BF\u03C5\u03BD\u03B5", -1, -1),
        new Among("\u03B7\u03B8\u03BF\u03C5\u03BD\u03B5", 0, -1),
        new Among("\u03B7\u03C3\u03BF\u03C5\u03BD\u03B5", 0, -1)
    };

    private static readonly Among[] a_60 =
    {
        new Among("\u03C3\u03C0\u03B9", -1, -1),
        new Among("\u03BD", -1, -1),
        new Among("\u03B5\u03BE\u03C9\u03BD", 1, -1),
        new Among("\u03C1", -1, -1),
        new Among("\u03C3\u03C4\u03C1\u03B1\u03B2\u03BF\u03BC\u03BF\u03C5\u03C4\u03C3", -1, -1),
        new Among("\u03BA\u03B1\u03BA\u03BF\u03BC\u03BF\u03C5\u03C4\u03C3", -1, -1)
    };

    private static readonly Among[] a_61 =
    {
        new Among("\u03BF\u03C5\u03BC\u03B5", -1, -1),
        new Among("\u03B7\u03B8\u03BF\u03C5\u03BC\u03B5", 0, -1),
        new Among("\u03B7\u03C3\u03BF\u03C5\u03BC\u03B5", 0, -1)
    };

    private static readonly Among[] a_62 =
    {
        new Among("\u03B1\u03B6", -1, -1),
        new Among("\u03C9\u03C1\u03B9\u03BF\u03C0\u03BB", -1, -1),
        new Among("\u03B1\u03C3\u03BF\u03C5\u03C3", -1, -1),
        new Among("\u03C0\u03B1\u03C1\u03B1\u03C3\u03BF\u03C5\u03C3", 2, -1),
        new Among("\u03B1\u03BB\u03BB\u03BF\u03C3\u03BF\u03C5\u03C3", -1, -1),
        new Among("\u03C6", -1, -1),
        new Among("\u03C7", -1, -1)
    };

    private static readonly Among[] a_63 =
    {
        new Among("\u03BC\u03B1\u03C4\u03B1", -1, -1),
        new Among("\u03BC\u03B1\u03C4\u03C9\u03BD", -1, -1),
        new Among("\u03BC\u03B1\u03C4\u03BF\u03C3", -1, -1)
    };

    private static readonly Among[] a_64 =
    {
        new Among("\u03B1", -1, -1),
        new Among("\u03B9\u03BF\u03C5\u03BC\u03B1", 0, -1),
        new Among("\u03BF\u03BC\u03BF\u03C5\u03BD\u03B1", 0, -1),
        new Among("\u03B9\u03BF\u03BC\u03BF\u03C5\u03BD\u03B1", 2, -1),
        new Among("\u03BF\u03C3\u03BF\u03C5\u03BD\u03B1", 0, -1),
        new Among("\u03B9\u03BF\u03C3\u03BF\u03C5\u03BD\u03B1", 4, -1),
        new Among("\u03B5", -1, -1),
        new Among("\u03B1\u03B3\u03B1\u03C4\u03B5", 6, -1),
        new Among("\u03B7\u03BA\u03B1\u03C4\u03B5", 6, -1),
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B1\u03C4\u03B5", 8, -1),
        new Among("\u03B7\u03C3\u03B1\u03C4\u03B5", 6, -1),
        new Among("\u03BF\u03C5\u03C3\u03B1\u03C4\u03B5", 6, -1),
        new Among("\u03B5\u03B9\u03C4\u03B5", 6, -1),
        new Among("\u03B7\u03B8\u03B5\u03B9\u03C4\u03B5", 12, -1),
        new Among("\u03B9\u03B5\u03BC\u03B1\u03C3\u03C4\u03B5", 6, -1),
        new Among("\u03BF\u03C5\u03BC\u03B1\u03C3\u03C4\u03B5", 6, -1),
        new Among("\u03B9\u03BF\u03C5\u03BC\u03B1\u03C3\u03C4\u03B5", 15, -1),
        new Among("\u03B9\u03B5\u03C3\u03B1\u03C3\u03C4\u03B5", 6, -1),
        new Among("\u03BF\u03C3\u03B1\u03C3\u03C4\u03B5", 6, -1),
        new Among("\u03B9\u03BF\u03C3\u03B1\u03C3\u03C4\u03B5", 18, -1),
        new Among("\u03B7", -1, -1),
        new Among("\u03B9", -1, -1),
        new Among("\u03B1\u03BC\u03B1\u03B9", 21, -1),
        new Among("\u03B9\u03B5\u03BC\u03B1\u03B9", 21, -1),
        new Among("\u03BF\u03BC\u03B1\u03B9", 21, -1),
        new Among("\u03BF\u03C5\u03BC\u03B1\u03B9", 21, -1),
        new Among("\u03B1\u03C3\u03B1\u03B9", 21, -1),
        new Among("\u03B5\u03C3\u03B1\u03B9", 21, -1),
        new Among("\u03B9\u03B5\u03C3\u03B1\u03B9", 27, -1),
        new Among("\u03B1\u03C4\u03B1\u03B9", 21, -1),
        new Among("\u03B5\u03C4\u03B1\u03B9", 21, -1),
        new Among("\u03B9\u03B5\u03C4\u03B1\u03B9", 30, -1),
        new Among("\u03BF\u03BD\u03C4\u03B1\u03B9", 21, -1),
        new Among("\u03BF\u03C5\u03BD\u03C4\u03B1\u03B9", 21, -1),
        new Among("\u03B9\u03BF\u03C5\u03BD\u03C4\u03B1\u03B9", 33, -1),
        new Among("\u03B5\u03B9", 21, -1),
        new Among("\u03B1\u03B5\u03B9", 35, -1),
        new Among("\u03B7\u03B8\u03B5\u03B9", 35, -1),
        new Among("\u03B7\u03C3\u03B5\u03B9", 35, -1),
        new Among("\u03BF\u03B9", 21, -1),
        new Among("\u03B1\u03BD", -1, -1),
        new Among("\u03B1\u03B3\u03B1\u03BD", 40, -1),
        new Among("\u03B7\u03BA\u03B1\u03BD", 40, -1),
        new Among("\u03B7\u03B8\u03B7\u03BA\u03B1\u03BD", 42, -1),
        new Among("\u03B7\u03C3\u03B1\u03BD", 40, -1),
        new Among("\u03BF\u03C5\u03C3\u03B1\u03BD", 40, -1),
        new Among("\u03BF\u03BD\u03C4\u03BF\u03C5\u03C3\u03B1\u03BD", 45, -1),
        new Among("\u03B9\u03BF\u03BD\u03C4\u03BF\u03C5\u03C3\u03B1\u03BD", 46, -1),
        new Among("\u03BF\u03BD\u03C4\u03B1\u03BD", 40, -1),
        new Among("\u03B9\u03BF\u03BD\u03C4\u03B1\u03BD", 48, -1),
        new Among("\u03BF\u03C5\u03BD\u03C4\u03B1\u03BD", 40, -1),
        new Among("\u03B9\u03BF\u03C5\u03BD\u03C4\u03B1\u03BD", 50, -1),
        new Among("\u03BF\u03C4\u03B1\u03BD", 40, -1),
        new Among("\u03B9\u03BF\u03C4\u03B1\u03BD", 52, -1),
        new Among("\u03BF\u03BC\u03B1\u03C3\u03C4\u03B1\u03BD", 40, -1),
        new Among("\u03B9\u03BF\u03BC\u03B1\u03C3\u03C4\u03B1\u03BD", 54, -1),
        new Among("\u03BF\u03C3\u03B1\u03C3\u03C4\u03B1\u03BD", 40, -1),
        new Among("\u03B9\u03BF\u03C3\u03B1\u03C3\u03C4\u03B1\u03BD", 56, -1),
        new Among("\u03BF\u03C5\u03BD", -1, -1),
        new Among("\u03B7\u03B8\u03BF\u03C5\u03BD", 58, -1),
        new Among("\u03BF\u03BC\u03BF\u03C5\u03BD", 58, -1),
        new Among("\u03B9\u03BF\u03BC\u03BF\u03C5\u03BD", 60, -1),
        new Among("\u03B7\u03C3\u03BF\u03C5\u03BD", 58, -1),
        new Among("\u03BF\u03C3\u03BF\u03C5\u03BD", 58, -1),
        new Among("\u03B9\u03BF\u03C3\u03BF\u03C5\u03BD", 63, -1),
        new Among("\u03C9\u03BD", -1, -1),
        new Among("\u03B7\u03B4\u03C9\u03BD", 65, -1),
        new Among("\u03BF", -1, -1),
        new Among("\u03B1\u03C3", -1, -1),
        new Among("\u03B5\u03C3", -1, -1),
        new Among("\u03B7\u03B4\u03B5\u03C3", 69, -1),
        new Among("\u03B7\u03C3\u03B5\u03C3", 69, -1),
        new Among("\u03B7\u03C3", -1, -1),
        new Among("\u03B5\u03B9\u03C3", -1, -1),
        new Among("\u03B7\u03B8\u03B5\u03B9\u03C3", 73, -1),
        new Among("\u03BF\u03C3", -1, -1),
        new Among("\u03C5\u03C3", -1, -1),
        new Among("\u03BF\u03C5\u03C3", 76, -1),
        new Among("\u03C5", -1, -1),
        new Among("\u03BF\u03C5", 78, -1),
        new Among("\u03C9", -1, -1),
        new Among("\u03B1\u03C9", 80, -1),
        new Among("\u03B7\u03B8\u03C9", 80, -1),
        new Among("\u03B7\u03C3\u03C9", 80, -1)
    };

    private static readonly Among[] a_65 =
    {
        new Among("\u03BF\u03C4\u03B5\u03C1", -1, -1),
        new Among("\u03B5\u03C3\u03C4\u03B5\u03C1", -1, -1),
        new Among("\u03C5\u03C4\u03B5\u03C1", -1, -1),
        new Among("\u03C9\u03C4\u03B5\u03C1", -1, -1),
        new Among("\u03BF\u03C4\u03B1\u03C4", -1, -1),
        new Among("\u03B5\u03C3\u03C4\u03B1\u03C4", -1, -1),
        new Among("\u03C5\u03C4\u03B1\u03C4", -1, -1),
        new Among("\u03C9\u03C4\u03B1\u03C4", -1, -1)
    };

    private static readonly char[] g_v = { (char)81, (char)65, (char)16, (char)1 };

    private static readonly char[] g_v2 = { (char)81, (char)65, (char)0, (char)1 };

    public override bool Stem()
    {
        int among_var;
        bool B_test1;
        limit_backward = cursor;
        cursor = limit;
        int v_1 = limit - cursor;
        {
            while (true)
            {
                int v_2 = limit - cursor;
                {
                    ket = cursor;
                    among_var = find_among_b(a_0);
                    bra = cursor;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("\u03B1");
                            break;
                        case 2:
                            slice_from("\u03B2");
                            break;
                        case 3:
                            slice_from("\u03B3");
                            break;
                        case 4:
                            slice_from("\u03B4");
                            break;
                        case 5:
                            slice_from("\u03B5");
                            break;
                        case 6:
                            slice_from("\u03B6");
                            break;
                        case 7:
                            slice_from("\u03B7");
                            break;
                        case 8:
                            slice_from("\u03B8");
                            break;
                        case 9:
                            slice_from("\u03B9");
                            break;
                        case 10:
                            slice_from("\u03BA");
                            break;
                        case 11:
                            slice_from("\u03BB");
                            break;
                        case 12:
                            slice_from("\u03BC");
                            break;
                        case 13:
                            slice_from("\u03BD");
                            break;
                        case 14:
                            slice_from("\u03BE");
                            break;
                        case 15:
                            slice_from("\u03BF");
                            break;
                        case 16:
                            slice_from("\u03C0");
                            break;
                        case 17:
                            slice_from("\u03C1");
                            break;
                        case 18:
                            slice_from("\u03C3");
                            break;
                        case 19:
                            slice_from("\u03C4");
                            break;
                        case 20:
                            slice_from("\u03C5");
                            break;
                        case 21:
                            slice_from("\u03C6");
                            break;
                        case 22:
                            slice_from("\u03C7");
                            break;
                        case 23:
                            slice_from("\u03C8");
                            break;
                        case 24:
                            slice_from("\u03C9");
                            break;
                        case 25:
                            if (cursor <= limit_backward)
                            {
                                goto lab1_1;
                            }
                            cursor--;
                            break;
                    }
                    continue;
                }
                lab1_1: ;
                cursor = limit - v_2;
                break;
            }
        }
        cursor = limit - v_1;
        if (length < 3)
        {
            return false;
        }
        B_test1 = true;
        int v_3 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_1);
            if (among_var == 0)
            {
                goto lab2_2;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("\u03C6\u03B1");
                    break;
                case 2:
                    slice_from("\u03C3\u03BA\u03B1");
                    break;
                case 3:
                    slice_from("\u03BF\u03BB\u03BF");
                    break;
                case 4:
                    slice_from("\u03C3\u03BF");
                    break;
                case 5:
                    slice_from("\u03C4\u03B1\u03C4\u03BF");
                    break;
                case 6:
                    slice_from("\u03BA\u03C1\u03B5");
                    break;
                case 7:
                    slice_from("\u03C0\u03B5\u03C1");
                    break;
                case 8:
                    slice_from("\u03C4\u03B5\u03C1");
                    break;
                case 9:
                    slice_from("\u03C6\u03C9");
                    break;
                case 10:
                    slice_from("\u03BA\u03B1\u03B8\u03B5\u03C3\u03C4");
                    break;
                case 11:
                    slice_from("\u03B3\u03B5\u03B3\u03BF\u03BD");
                    break;
            }
            B_test1 = false;
        }
        lab2_2: ;
        cursor = limit - v_3;
        int v_4 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_3) == 0)
            {
                goto lab3_3;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            among_var = find_among_b(a_2);
            if (among_var == 0)
            {
                goto lab3_3;
            }
            if (cursor > limit_backward)
            {
                goto lab3_3;
            }
            switch (among_var)
            {
                case 1:
                    slice_from("\u03B9");
                    break;
                case 2:
                    slice_from("\u03B9\u03B6");
                    break;
            }
        }
        lab3_3: ;
        cursor = limit - v_4;
        int v_5 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_5) == 0)
            {
                goto lab4_4;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_4) == 0)
            {
                goto lab4_4;
            }
            if (cursor > limit_backward)
            {
                goto lab4_4;
            }
            slice_from("\u03C9\u03BD");
        }
        lab4_4: ;
        cursor = limit - v_5;
        int v_6 = limit - cursor;
        {
            {
                int v_7 = limit - cursor;
                {
                    ket = cursor;
                    if (!(eq_s_b("\u03B9\u03C3\u03B1")))
                    {
                        goto lab7_7;
                    }
                    bra = cursor;
                    if (cursor > limit_backward)
                    {
                        goto lab7_7;
                    }
                    slice_from("\u03B9\u03C3");
                    goto lab6_6;
                }
                lab7_7: ;
                cursor = limit - v_7;
                ket = cursor;
            }
            lab6_6: ;
            if (find_among_b(a_7) == 0)
            {
                goto lab5_5;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            among_var = find_among_b(a_6);
            if (among_var == 0)
            {
                goto lab5_5;
            }
            if (cursor > limit_backward)
            {
                goto lab5_5;
            }
            switch (among_var)
            {
                case 1:
                    slice_from("\u03B9");
                    break;
                case 2:
                    slice_from("\u03B9\u03C3");
                    break;
            }
        }
        lab5_5: ;
        cursor = limit - v_6;
        int v_8 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_9) == 0)
            {
                goto lab8_8;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_8) == 0)
            {
                goto lab8_8;
            }
            if (cursor > limit_backward)
            {
                goto lab8_8;
            }
            slice_from("\u03B9");
        }
        lab8_8: ;
        cursor = limit - v_8;
        int v_9 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_11) == 0)
            {
                goto lab9_9;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            among_var = find_among_b(a_10);
            if (among_var == 0)
            {
                goto lab9_9;
            }
            if (cursor > limit_backward)
            {
                goto lab9_9;
            }
            switch (among_var)
            {
                case 1:
                    slice_from("\u03B9");
                    break;
                case 2:
                    slice_from("\u03B9\u03C3\u03C4");
                    break;
            }
        }
        lab9_9: ;
        cursor = limit - v_9;
        int v_10 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_14) == 0)
            {
                goto lab10_10;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_11 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    among_var = find_among_b(a_12);
                    if (among_var == 0)
                    {
                        goto lab12_12;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab12_12;
                    }
                    switch (among_var)
                    {
                        case 1:
                            slice_from("\u03B9\u03C3\u03BC");
                            break;
                        case 2:
                            slice_from("\u03B9");
                            break;
                    }
                    goto lab11_11;
                }
                lab12_12: ;
                cursor = limit - v_11;
                ket = cursor;
                among_var = find_among_b(a_13);
                if (among_var == 0)
                {
                    goto lab10_10;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("\u03B1\u03B3\u03BD\u03C9\u03C3\u03C4");
                        break;
                    case 2:
                        slice_from("\u03B1\u03C4\u03BF\u03BC");
                        break;
                    case 3:
                        slice_from("\u03B3\u03BD\u03C9\u03C3\u03C4");
                        break;
                    case 4:
                        slice_from("\u03B5\u03B8\u03BD");
                        break;
                    case 5:
                        slice_from("\u03B5\u03BA\u03BB\u03B5\u03BA\u03C4");
                        break;
                    case 6:
                        slice_from("\u03C3\u03BA\u03B5\u03C0\u03C4");
                        break;
                    case 7:
                        slice_from("\u03C4\u03BF\u03C0");
                        break;
                    case 8:
                        slice_from("\u03B1\u03BB\u03B5\u03BE\u03B1\u03BD\u03B4\u03C1");
                        break;
                    case 9:
                        slice_from("\u03B2\u03C5\u03B6\u03B1\u03BD\u03C4");
                        break;
                    case 10:
                        slice_from("\u03B8\u03B5\u03B1\u03C4\u03C1");
                        break;
                }
            }
            lab11_11: ;
        }
        lab10_10: ;
        cursor = limit - v_10;
        int v_12 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_16) == 0)
            {
                goto lab13_13;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_15) == 0)
            {
                goto lab13_13;
            }
            if (cursor > limit_backward)
            {
                goto lab13_13;
            }
            slice_from("\u03B1\u03C1\u03B1\u03BA");
        }
        lab13_13: ;
        cursor = limit - v_12;
        int v_13 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_18) == 0)
            {
                goto lab14_14;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_14 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    among_var = find_among_b(a_17);
                    if (among_var == 0)
                    {
                        goto lab16_16;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab16_16;
                    }
                    switch (among_var)
                    {
                        case 1:
                            slice_from("\u03B1\u03BA");
                            break;
                        case 2:
                            slice_from("\u03B9\u03C4\u03C3");
                            break;
                    }
                    goto lab15_15;
                }
                lab16_16: ;
                cursor = limit - v_14;
                ket = cursor;
                bra = cursor;
                if (!(eq_s_b("\u03BA\u03BF\u03C1")))
                {
                    goto lab14_14;
                }
                slice_from("\u03B9\u03C4\u03C3");
            }
            lab15_15: ;
        }
        lab14_14: ;
        cursor = limit - v_13;
        int v_15 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_21) == 0)
            {
                goto lab17_17;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_16 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (find_among_b(a_19) == 0)
                    {
                        goto lab19_19;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab19_19;
                    }
                    slice_from("\u03B9\u03B4");
                    goto lab18_18;
                }
                lab19_19: ;
                cursor = limit - v_16;
                ket = cursor;
                bra = cursor;
                if (find_among_b(a_20) == 0)
                {
                    goto lab17_17;
                }
                slice_from("\u03B9\u03B4");
            }
            lab18_18: ;
        }
        lab17_17: ;
        cursor = limit - v_15;
        int v_17 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_23) == 0)
            {
                goto lab20_20;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_22) == 0)
            {
                goto lab20_20;
            }
            if (cursor > limit_backward)
            {
                goto lab20_20;
            }
            slice_from("\u03B9\u03C3\u03BA");
        }
        lab20_20: ;
        cursor = limit - v_17;
        int v_18 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_24) == 0)
            {
                goto lab21_21;
            }
            bra = cursor;
            slice_del();
            {
                int v_19 = limit - cursor;
                {
                    if (find_among_b(a_25) == 0)
                    {
                        goto lab22_22;
                    }
                    goto lab21_21;
                }
                lab22_22: ;
                cursor = limit - v_19;
            }
            {
                int c = cursor;
                insert(cursor, cursor, "\u03B1\u03B4");
                cursor = c;
            }
        }
        lab21_21: ;
        cursor = limit - v_18;
        int v_20 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_26) == 0)
            {
                goto lab23_23;
            }
            bra = cursor;
            slice_del();
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_27) == 0)
            {
                goto lab23_23;
            }
            slice_from("\u03B5\u03B4");
        }
        lab23_23: ;
        cursor = limit - v_20;
        int v_21 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_28) == 0)
            {
                goto lab24_24;
            }
            bra = cursor;
            slice_del();
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_29) == 0)
            {
                goto lab24_24;
            }
            slice_from("\u03BF\u03C5\u03B4");
        }
        lab24_24: ;
        cursor = limit - v_21;
        int v_22 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_30) == 0)
            {
                goto lab25_25;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_31) == 0)
            {
                goto lab25_25;
            }
            if (cursor > limit_backward)
            {
                goto lab25_25;
            }
            slice_from("\u03B5");
        }
        lab25_25: ;
        cursor = limit - v_22;
        int v_23 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_32) == 0)
            {
                goto lab26_26;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (!(in_grouping_b(g_v, 945, 969)))
            {
                goto lab26_26;
            }
            slice_from("\u03B9");
        }
        lab26_26: ;
        cursor = limit - v_23;
        int v_24 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_33) == 0)
            {
                goto lab27_27;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_25 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (!(in_grouping_b(g_v, 945, 969)))
                    {
                        goto lab29_29;
                    }
                    slice_from("\u03B9\u03BA");
                    goto lab28_28;
                }
                lab29_29: ;
                cursor = limit - v_25;
                ket = cursor;
            }
            lab28_28: ;
            bra = cursor;
            if (find_among_b(a_34) == 0)
            {
                goto lab27_27;
            }
            if (cursor > limit_backward)
            {
                goto lab27_27;
            }
            slice_from("\u03B9\u03BA");
        }
        lab27_27: ;
        cursor = limit - v_24;
        int v_26 = limit - cursor;
        {
            int v_27 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("\u03B1\u03B3\u03B1\u03BC\u03B5")))
                {
                    goto lab31_31;
                }
                bra = cursor;
                if (cursor > limit_backward)
                {
                    goto lab31_31;
                }
                slice_from("\u03B1\u03B3\u03B1\u03BC");
            }
            lab31_31: ;
            cursor = limit - v_27;
            int v_28 = limit - cursor;
            {
                ket = cursor;
                if (find_among_b(a_35) == 0)
                {
                    goto lab32_32;
                }
                bra = cursor;
                slice_del();
                B_test1 = false;
            }
            lab32_32: ;
            cursor = limit - v_28;
            ket = cursor;
            if (!(eq_s_b("\u03B1\u03BC\u03B5")))
            {
                goto lab30_30;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_36) == 0)
            {
                goto lab30_30;
            }
            if (cursor > limit_backward)
            {
                goto lab30_30;
            }
            slice_from("\u03B1\u03BC");
        }
        lab30_30: ;
        cursor = limit - v_26;
        int v_29 = limit - cursor;
        {
            int v_30 = limit - cursor;
            {
                ket = cursor;
                if (find_among_b(a_38) == 0)
                {
                    goto lab34_34;
                }
                bra = cursor;
                slice_del();
                B_test1 = false;
                ket = cursor;
                bra = cursor;
                if (find_among_b(a_37) == 0)
                {
                    goto lab34_34;
                }
                if (cursor > limit_backward)
                {
                    goto lab34_34;
                }
                slice_from("\u03B1\u03B3\u03B1\u03BD");
            }
            lab34_34: ;
            cursor = limit - v_30;
            ket = cursor;
            if (!(eq_s_b("\u03B1\u03BD\u03B5")))
            {
                goto lab33_33;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_31 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (!(in_grouping_b(g_v2, 945, 969)))
                    {
                        goto lab36_36;
                    }
                    slice_from("\u03B1\u03BD");
                    goto lab35_35;
                }
                lab36_36: ;
                cursor = limit - v_31;
                ket = cursor;
            }
            lab35_35: ;
            bra = cursor;
            if (find_among_b(a_39) == 0)
            {
                goto lab33_33;
            }
            if (cursor > limit_backward)
            {
                goto lab33_33;
            }
            slice_from("\u03B1\u03BD");
        }
        lab33_33: ;
        cursor = limit - v_29;
        int v_32 = limit - cursor;
        {
            int v_33 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("\u03B7\u03C3\u03B5\u03C4\u03B5")))
                {
                    goto lab38_38;
                }
                bra = cursor;
                slice_del();
                B_test1 = false;
            }
            lab38_38: ;
            cursor = limit - v_33;
            ket = cursor;
            if (!(eq_s_b("\u03B5\u03C4\u03B5")))
            {
                goto lab37_37;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_34 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (!(in_grouping_b(g_v2, 945, 969)))
                    {
                        goto lab40_40;
                    }
                    slice_from("\u03B5\u03C4");
                    goto lab39_39;
                }
                lab40_40: ;
                cursor = limit - v_34;
                {
                    ket = cursor;
                    bra = cursor;
                    if (find_among_b(a_40) == 0)
                    {
                        goto lab41_41;
                    }
                    slice_from("\u03B5\u03C4");
                    goto lab39_39;
                }
                lab41_41: ;
                cursor = limit - v_34;
                ket = cursor;
            }
            lab39_39: ;
            bra = cursor;
            if (find_among_b(a_41) == 0)
            {
                goto lab37_37;
            }
            if (cursor > limit_backward)
            {
                goto lab37_37;
            }
            slice_from("\u03B5\u03C4");
        }
        lab37_37: ;
        cursor = limit - v_32;
        int v_35 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_42) == 0)
            {
                goto lab42_42;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_36 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (!(eq_s_b("\u03B1\u03C1\u03C7")))
                    {
                        goto lab44_44;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab44_44;
                    }
                    slice_from("\u03BF\u03BD\u03C4");
                    goto lab43_43;
                }
                lab44_44: ;
                cursor = limit - v_36;
                ket = cursor;
                bra = cursor;
                if (!(eq_s_b("\u03BA\u03C1\u03B5")))
                {
                    goto lab42_42;
                }
                slice_from("\u03C9\u03BD\u03C4");
            }
            lab43_43: ;
        }
        lab42_42: ;
        cursor = limit - v_35;
        int v_37 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_43) == 0)
            {
                goto lab45_45;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (!(eq_s_b("\u03BF\u03BD")))
            {
                goto lab45_45;
            }
            if (cursor > limit_backward)
            {
                goto lab45_45;
            }
            slice_from("\u03BF\u03BC\u03B1\u03C3\u03C4");
        }
        lab45_45: ;
        cursor = limit - v_37;
        int v_38 = limit - cursor;
        {
            int v_39 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("\u03B9\u03B5\u03C3\u03C4\u03B5")))
                {
                    goto lab47_47;
                }
                bra = cursor;
                slice_del();
                B_test1 = false;
                ket = cursor;
                bra = cursor;
                if (find_among_b(a_44) == 0)
                {
                    goto lab47_47;
                }
                if (cursor > limit_backward)
                {
                    goto lab47_47;
                }
                slice_from("\u03B9\u03B5\u03C3\u03C4");
            }
            lab47_47: ;
            cursor = limit - v_39;
            ket = cursor;
            if (!(eq_s_b("\u03B5\u03C3\u03C4\u03B5")))
            {
                goto lab46_46;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_45) == 0)
            {
                goto lab46_46;
            }
            if (cursor > limit_backward)
            {
                goto lab46_46;
            }
            slice_from("\u03B9\u03B5\u03C3\u03C4");
        }
        lab46_46: ;
        cursor = limit - v_38;
        int v_40 = limit - cursor;
        {
            int v_41 = limit - cursor;
            {
                ket = cursor;
                if (find_among_b(a_46) == 0)
                {
                    goto lab49_49;
                }
                bra = cursor;
                slice_del();
                B_test1 = false;
            }
            lab49_49: ;
            cursor = limit - v_41;
            ket = cursor;
            if (find_among_b(a_49) == 0)
            {
                goto lab48_48;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_42 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (find_among_b(a_47) == 0)
                    {
                        goto lab51_51;
                    }
                    slice_from("\u03B7\u03BA");
                    goto lab50_50;
                }
                lab51_51: ;
                cursor = limit - v_42;
                ket = cursor;
                bra = cursor;
                if (find_among_b(a_48) == 0)
                {
                    goto lab48_48;
                }
                if (cursor > limit_backward)
                {
                    goto lab48_48;
                }
                slice_from("\u03B7\u03BA");
            }
            lab50_50: ;
        }
        lab48_48: ;
        cursor = limit - v_40;
        int v_43 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_52) == 0)
            {
                goto lab52_52;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_44 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (find_among_b(a_50) == 0)
                    {
                        goto lab54_54;
                    }
                    slice_from("\u03BF\u03C5\u03C3");
                    goto lab53_53;
                }
                lab54_54: ;
                cursor = limit - v_44;
                ket = cursor;
                bra = cursor;
                if (find_among_b(a_51) == 0)
                {
                    goto lab52_52;
                }
                if (cursor > limit_backward)
                {
                    goto lab52_52;
                }
                slice_from("\u03BF\u03C5\u03C3");
            }
            lab53_53: ;
        }
        lab52_52: ;
        cursor = limit - v_43;
        int v_45 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_56) == 0)
            {
                goto lab55_55;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_57) == 0)
            {
                goto lab55_55;
            }
            if (cursor > limit_backward)
            {
                goto lab55_55;
            }
            slice_from("\u03B7\u03C3");
        }
        lab55_55: ;
        cursor = limit - v_45;
        int v_46 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_55) == 0)
            {
                goto lab56_56;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            {
                int v_47 = limit - cursor;
                {
                    ket = cursor;
                    bra = cursor;
                    if (!(eq_s_b("\u03BA\u03BF\u03BB\u03BB")))
                    {
                        goto lab58_58;
                    }
                    slice_from("\u03B1\u03B3");
                    goto lab57_57;
                }
                lab58_58: ;
                cursor = limit - v_47;
                {
                    int v_48 = limit - cursor;
                    {
                        ket = cursor;
                        bra = cursor;
                        among_var = find_among_b(a_53);
                        if (among_var == 0)
                        {
                            goto lab60_60;
                        }
                        switch (among_var)
                        {
                            case 1:
                                slice_from("\u03B1\u03B3");
                                break;
                        }
                        goto lab59_59;
                    }
                    lab60_60: ;
                    cursor = limit - v_48;
                    ket = cursor;
                    bra = cursor;
                    if (find_among_b(a_54) == 0)
                    {
                        goto lab56_56;
                    }
                    if (cursor > limit_backward)
                    {
                        goto lab56_56;
                    }
                    slice_from("\u03B1\u03B3");
                }
                lab59_59: ;
            }
            lab57_57: ;
        }
        lab56_56: ;
        cursor = limit - v_46;
        int v_49 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("\u03B7\u03C3\u03C4\u03B5")))
            {
                goto lab61_61;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_58) == 0)
            {
                goto lab61_61;
            }
            if (cursor > limit_backward)
            {
                goto lab61_61;
            }
            slice_from("\u03B7\u03C3\u03C4");
        }
        lab61_61: ;
        cursor = limit - v_49;
        int v_50 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_59) == 0)
            {
                goto lab62_62;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_60) == 0)
            {
                goto lab62_62;
            }
            if (cursor > limit_backward)
            {
                goto lab62_62;
            }
            slice_from("\u03BF\u03C5\u03BD");
        }
        lab62_62: ;
        cursor = limit - v_50;
        int v_51 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_61) == 0)
            {
                goto lab63_63;
            }
            bra = cursor;
            slice_del();
            B_test1 = false;
            ket = cursor;
            bra = cursor;
            if (find_among_b(a_62) == 0)
            {
                goto lab63_63;
            }
            if (cursor > limit_backward)
            {
                goto lab63_63;
            }
            slice_from("\u03BF\u03C5\u03BC");
        }
        lab63_63: ;
        cursor = limit - v_51;
        int v_52 = limit - cursor;
        {
            int v_53 = limit - cursor;
            {
                ket = cursor;
                if (find_among_b(a_63) == 0)
                {
                    goto lab65_65;
                }
                bra = cursor;
                slice_from("\u03BC\u03B1");
            }
            lab65_65: ;
            cursor = limit - v_53;
            if (!B_test1)
            {
                goto lab64_64;
            }
            ket = cursor;
            if (find_among_b(a_64) == 0)
            {
                goto lab64_64;
            }
            bra = cursor;
            slice_del();
        }
        lab64_64: ;
        cursor = limit - v_52;
        int v_54 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_65) == 0)
            {
                goto lab66_66;
            }
            bra = cursor;
            slice_del();
        }
        lab66_66: ;
        cursor = limit - v_54;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is GreekStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(GreekStemmer).FullName!.GetHashCode();
    }
}
