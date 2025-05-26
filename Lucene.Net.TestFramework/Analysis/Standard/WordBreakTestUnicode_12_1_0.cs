using static Org.Apache.Lucene.Tests.Analysis.BaseTokenStreamTestCase;
using Org.Apache.Lucene.Analysis;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Analysis.Standard;
public sealed class WordBreakTestUnicode_12_1_0
{
    public static void Test(Analyzer analyzer)
    {
        // ÷ 0001 ÷ 0001 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\u0001", new string[] { });
        // ÷ 0001 × 0308 ÷ 0001 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\u0001", new string[] { });
        // ÷ 0001 ÷ 000D ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\r", new string[] { });
        // ÷ 0001 × 0308 ÷ 000D ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\r", new string[] { });
        // ÷ 0001 ÷ 000A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\n", new string[] { });
        // ÷ 0001 × 0308 ÷ 000A ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\n", new string[] { });
        // ÷ 0001 ÷ 000B ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\v", new string[] { });
        // ÷ 0001 × 0308 ÷ 000B ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\v", new string[] { });
        // ÷ 0001 ÷ 3031 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001〱", new string[] { "〱" });
        // ÷ 0001 × 0308 ÷ 3031 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈〱", new string[] { "〱" });
        // ÷ 0001 ÷ 0041 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001A", new string[] { "A" });
        // ÷ 0001 × 0308 ÷ 0041 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈A", new string[] { "A" });
        // ÷ 0001 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001:", new string[] { });
        // ÷ 0001 × 0308 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈:", new string[] { });
        // ÷ 0001 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001,", new string[] { });
        // ÷ 0001 × 0308 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈,", new string[] { });
        // ÷ 0001 ÷ 002E ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001.", new string[] { });
        // ÷ 0001 × 0308 ÷ 002E ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈.", new string[] { });
        // ÷ 0001 ÷ 0030 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00010", new string[] { "0" });
        // ÷ 0001 × 0308 ÷ 0030 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈0", new string[] { "0" });
        // ÷ 0001 ÷ 005F ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001_", new string[] { });
        // ÷ 0001 × 0308 ÷ 005F ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈_", new string[] { });
        // ÷ 0001 ÷ 1F1E6 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001🇦", new string[] { });
        // ÷ 0001 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈🇦", new string[] { });
        // ÷ 0001 ÷ 05D0 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001א", new string[] { "א" });
        // ÷ 0001 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈א", new string[] { "א" });
        // ÷ 0001 ÷ 0022 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\"", new string[] { });
        // ÷ 0001 × 0308 ÷ 0022 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\"", new string[] { });
        // ÷ 0001 ÷ 0027 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001'", new string[] { });
        // ÷ 0001 × 0308 ÷ 0027 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈'", new string[] { });
        // ÷ 0001 ÷ 231A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001⌚", new string[] { "⌚" });
        // ÷ 0001 × 0308 ÷ 231A ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈⌚", new string[] { "⌚" });
        // ÷ 0001 ÷ 0020 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001 ", new string[] { });
        // ÷ 0001 × 0308 ÷ 0020 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈ ", new string[] { });
        // ÷ 0001 × 00AD ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001­", new string[] { });
        // ÷ 0001 × 0308 × 00AD ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈­", new string[] { });
        // ÷ 0001 × 0300 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̀", new string[] { });
        // ÷ 0001 × 0308 × 0300 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈̀", new string[] { });
        // ÷ 0001 × 200D ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001‍", new string[] { });
        // ÷ 0001 × 0308 × 200D ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈‍", new string[] { });
        // ÷ 0001 ÷ 0061 × 2060 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a⁠", new string[] { "a⁠" });
        // ÷ 0001 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a⁠", new string[] { "a⁠" });
        // ÷ 0001 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a:", new string[] { "a" });
        // ÷ 0001 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a:", new string[] { "a" });
        // ÷ 0001 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a'", new string[] { "a" });
        // ÷ 0001 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a'", new string[] { "a" });
        // ÷ 0001 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a'⁠", new string[] { "a" });
        // ÷ 0001 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a'⁠", new string[] { "a" });
        // ÷ 0001 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a,", new string[] { "a" });
        // ÷ 0001 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a,", new string[] { "a" });
        // ÷ 0001 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011:", new string[] { "1" });
        // ÷ 0001 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1:", new string[] { "1" });
        // ÷ 0001 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011'", new string[] { "1" });
        // ÷ 0001 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1'", new string[] { "1" });
        // ÷ 0001 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011,", new string[] { "1" });
        // ÷ 0001 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1,", new string[] { "1" });
        // ÷ 0001 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011.⁠", new string[] { "1" });
        // ÷ 0001 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <START OF HEADING> (Other) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1.⁠", new string[] { "1" });
        // ÷ 000D ÷ 0001 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r\u0001", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 0001 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\u0001", new string[] { });
        // ÷ 000D ÷ 000D ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r\r", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 000D ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\r", new string[] { });
        // ÷ 000D × 000A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) × [3.0] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r\n", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 000A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\n", new string[] { });
        // ÷ 000D ÷ 000B ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r\v", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 000B ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\v", new string[] { });
        // ÷ 000D ÷ 3031 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r〱", new string[] { "〱" });
        // ÷ 000D ÷ 0308 ÷ 3031 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈〱", new string[] { "〱" });
        // ÷ 000D ÷ 0041 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\rA", new string[] { "A" });
        // ÷ 000D ÷ 0308 ÷ 0041 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈A", new string[] { "A" });
        // ÷ 000D ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r:", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈:", new string[] { });
        // ÷ 000D ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r,", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈,", new string[] { });
        // ÷ 000D ÷ 002E ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r.", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 002E ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈.", new string[] { });
        // ÷ 000D ÷ 0030 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r0", new string[] { "0" });
        // ÷ 000D ÷ 0308 ÷ 0030 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈0", new string[] { "0" });
        // ÷ 000D ÷ 005F ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r_", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 005F ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈_", new string[] { });
        // ÷ 000D ÷ 1F1E6 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r🇦", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈🇦", new string[] { });
        // ÷ 000D ÷ 05D0 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\rא", new string[] { "א" });
        // ÷ 000D ÷ 0308 ÷ 05D0 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈א", new string[] { "א" });
        // ÷ 000D ÷ 0022 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] QUOTATION MARK (Double_Quote)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r\"", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 0022 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\"", new string[] { });
        // ÷ 000D ÷ 0027 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r'", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 0027 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈'", new string[] { });
        // ÷ 000D ÷ 231A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r⌚", new string[] { "⌚" });
        // ÷ 000D ÷ 0308 ÷ 231A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈⌚", new string[] { "⌚" });
        // ÷ 000D ÷ 0020 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r ", new string[] { });
        // ÷ 000D ÷ 0308 ÷ 0020 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈ ", new string[] { });
        // ÷ 000D ÷ 00AD ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r­", new string[] { });
        // ÷ 000D ÷ 0308 × 00AD ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈­", new string[] { });
        // ÷ 000D ÷ 0300 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̀", new string[] { });
        // ÷ 000D ÷ 0308 × 0300 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈̀", new string[] { });
        // ÷ 000D ÷ 200D ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r‍", new string[] { });
        // ÷ 000D ÷ 0308 × 200D ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈‍", new string[] { });
        // ÷ 000D ÷ 0061 × 2060 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra⁠", new string[] { "a⁠" });
        // ÷ 000D ÷ 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a⁠", new string[] { "a⁠" });
        // ÷ 000D ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra:", new string[] { "a" });
        // ÷ 000D ÷ 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a:", new string[] { "a" });
        // ÷ 000D ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra'", new string[] { "a" });
        // ÷ 000D ÷ 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a'", new string[] { "a" });
        // ÷ 000D ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\ra'⁠", new string[] { "a" });
        // ÷ 000D ÷ 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a'⁠", new string[] { "a" });
        // ÷ 000D ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra,", new string[] { "a" });
        // ÷ 000D ÷ 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a,", new string[] { "a" });
        // ÷ 000D ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1:", new string[] { "1" });
        // ÷ 000D ÷ 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1:", new string[] { "1" });
        // ÷ 000D ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1'", new string[] { "1" });
        // ÷ 000D ÷ 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1'", new string[] { "1" });
        // ÷ 000D ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1,", new string[] { "1" });
        // ÷ 000D ÷ 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1,", new string[] { "1" });
        // ÷ 000D ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1.⁠", new string[] { "1" });
        // ÷ 000D ÷ 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1.⁠", new string[] { "1" });
        // ÷ 000A ÷ 0001 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\u0001", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 0001 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\u0001", new string[] { });
        // ÷ 000A ÷ 000D ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\r", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 000D ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\r", new string[] { });
        // ÷ 000A ÷ 000A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\n", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 000A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\n", new string[] { });
        // ÷ 000A ÷ 000B ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\v", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 000B ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\v", new string[] { });
        // ÷ 000A ÷ 3031 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n〱", new string[] { "〱" });
        // ÷ 000A ÷ 0308 ÷ 3031 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈〱", new string[] { "〱" });
        // ÷ 000A ÷ 0041 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\nA", new string[] { "A" });
        // ÷ 000A ÷ 0308 ÷ 0041 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈A", new string[] { "A" });
        // ÷ 000A ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n:", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈:", new string[] { });
        // ÷ 000A ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n,", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈,", new string[] { });
        // ÷ 000A ÷ 002E ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n.", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 002E ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈.", new string[] { });
        // ÷ 000A ÷ 0030 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n0", new string[] { "0" });
        // ÷ 000A ÷ 0308 ÷ 0030 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈0", new string[] { "0" });
        // ÷ 000A ÷ 005F ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n_", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 005F ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈_", new string[] { });
        // ÷ 000A ÷ 1F1E6 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] REGIONAL INDICATOR SYMBOL LETTER A
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n🇦", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈🇦", new string[] { });
        // ÷ 000A ÷ 05D0 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] HEBREW LETTER ALEF (Hebrew_Letter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\nא", new string[] { "א" });
        // ÷ 000A ÷ 0308 ÷ 05D0 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈א", new string[] { "א" });
        // ÷ 000A ÷ 0022 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\n\"", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 0022 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\"", new string[] { });
        // ÷ 000A ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n'", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈'", new string[] { });
        // ÷ 000A ÷ 231A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n⌚", new string[] { "⌚" });
        // ÷ 000A ÷ 0308 ÷ 231A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈⌚", new string[] { "⌚" });
        // ÷ 000A ÷ 0020 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n ", new string[] { });
        // ÷ 000A ÷ 0308 ÷ 0020 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈ ", new string[] { });
        // ÷ 000A ÷ 00AD ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n­", new string[] { });
        // ÷ 000A ÷ 0308 × 00AD ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈­", new string[] { });
        // ÷ 000A ÷ 0300 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING GRAVE ACCENT (Extend_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ǹ", new string[] { });
        // ÷ 000A ÷ 0308 × 0300 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈̀", new string[] { });
        // ÷ 000A ÷ 200D ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n‍", new string[] { });
        // ÷ 000A ÷ 0308 × 200D ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈‍", new string[] { });
        // ÷ 000A ÷ 0061 × 2060 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na⁠", new string[] { "a⁠" });
        // ÷ 000A ÷ 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a⁠", new string[] { "a⁠" });
        // ÷ 000A ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na:", new string[] { "a" });
        // ÷ 000A ÷ 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a:", new string[] { "a" });
        // ÷ 000A ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na'", new string[] { "a" });
        // ÷ 000A ÷ 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a'", new string[] { "a" });
        // ÷ 000A ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na'⁠", new string[] { "a" });
        // ÷ 000A ÷ 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a'⁠", new string[] { "a" });
        // ÷ 000A ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na,", new string[] { "a" });
        // ÷ 000A ÷ 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a,", new string[] { "a" });
        // ÷ 000A ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1:", new string[] { "1" });
        // ÷ 000A ÷ 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1:", new string[] { "1" });
        // ÷ 000A ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1'", new string[] { "1" });
        // ÷ 000A ÷ 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1'", new string[] { "1" });
        // ÷ 000A ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1,", new string[] { "1" });
        // ÷ 000A ÷ 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1,", new string[] { "1" });
        // ÷ 000A ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1.⁠", new string[] { "1" });
        // ÷ 000A ÷ 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1.⁠", new string[] { "1" });
        // ÷ 000B ÷ 0001 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v\u0001", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 0001 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\u0001", new string[] { });
        // ÷ 000B ÷ 000D ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v\r", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 000D ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\r", new string[] { });
        // ÷ 000B ÷ 000A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v\n", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 000A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\n", new string[] { });
        // ÷ 000B ÷ 000B ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v\v", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 000B ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\v", new string[] { });
        // ÷ 000B ÷ 3031 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v〱", new string[] { "〱" });
        // ÷ 000B ÷ 0308 ÷ 3031 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈〱", new string[] { "〱" });
        // ÷ 000B ÷ 0041 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\vA", new string[] { "A" });
        // ÷ 000B ÷ 0308 ÷ 0041 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈A", new string[] { "A" });
        // ÷ 000B ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v:", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈:", new string[] { });
        // ÷ 000B ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v,", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈,", new string[] { });
        // ÷ 000B ÷ 002E ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v.", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 002E ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈.", new string[] { });
        // ÷ 000B ÷ 0030 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v0", new string[] { "0" });
        // ÷ 000B ÷ 0308 ÷ 0030 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈0", new string[] { "0" });
        // ÷ 000B ÷ 005F ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v_", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 005F ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈_", new string[] { });
        // ÷ 000B ÷ 1F1E6 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v🇦", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈🇦", new string[] { });
        // ÷ 000B ÷ 05D0 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\vא", new string[] { "א" });
        // ÷ 000B ÷ 0308 ÷ 05D0 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈א", new string[] { "א" });
        // ÷ 000B ÷ 0022 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] QUOTATION MARK (Double_Quote)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v\"", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 0022 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\"", new string[] { });
        // ÷ 000B ÷ 0027 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v'", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 0027 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈'", new string[] { });
        // ÷ 000B ÷ 231A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v⌚", new string[] { "⌚" });
        // ÷ 000B ÷ 0308 ÷ 231A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈⌚", new string[] { "⌚" });
        // ÷ 000B ÷ 0020 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v ", new string[] { });
        // ÷ 000B ÷ 0308 ÷ 0020 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈ ", new string[] { });
        // ÷ 000B ÷ 00AD ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v­", new string[] { });
        // ÷ 000B ÷ 0308 × 00AD ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈­", new string[] { });
        // ÷ 000B ÷ 0300 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̀", new string[] { });
        // ÷ 000B ÷ 0308 × 0300 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈̀", new string[] { });
        // ÷ 000B ÷ 200D ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v‍", new string[] { });
        // ÷ 000B ÷ 0308 × 200D ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈‍", new string[] { });
        // ÷ 000B ÷ 0061 × 2060 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va⁠", new string[] { "a⁠" });
        // ÷ 000B ÷ 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a⁠", new string[] { "a⁠" });
        // ÷ 000B ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va:", new string[] { "a" });
        // ÷ 000B ÷ 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a:", new string[] { "a" });
        // ÷ 000B ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va'", new string[] { "a" });
        // ÷ 000B ÷ 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a'", new string[] { "a" });
        // ÷ 000B ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\va'⁠", new string[] { "a" });
        // ÷ 000B ÷ 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a'⁠", new string[] { "a" });
        // ÷ 000B ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va,", new string[] { "a" });
        // ÷ 000B ÷ 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a,", new string[] { "a" });
        // ÷ 000B ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1:", new string[] { "1" });
        // ÷ 000B ÷ 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1:", new string[] { "1" });
        // ÷ 000B ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1'", new string[] { "1" });
        // ÷ 000B ÷ 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1'", new string[] { "1" });
        // ÷ 000B ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1,", new string[] { "1" });
        // ÷ 000B ÷ 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1,", new string[] { "1" });
        // ÷ 000B ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1.⁠", new string[] { "1" });
        // ÷ 000B ÷ 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1.⁠", new string[] { "1" });
        // ÷ 3031 ÷ 0001 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] <START OF HEADING>
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\u0001", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 0001 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\u0001", new string[] { "〱̈" });
        // ÷ 3031 ÷ 000D ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [3.2] <CARRIAGE RETURN
        // (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\r", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 000D ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\r", new string[] { "〱̈" });
        // ÷ 3031 ÷ 000A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [3.2] <LINE FEED (LF)>
        // (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\n", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 000A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\n", new string[] { "〱̈" });
        // ÷ 3031 ÷ 000B ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [3.2] <LINE TABULATION>
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\v", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 000B ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\v", new string[] { "〱̈" });
        // ÷ 3031 × 3031 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [13.0] VERTICAL KANA
        // REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱〱", new string[] { "〱〱" });
        // ÷ 3031 × 0308 × 3031 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [13.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈〱", new string[] { "〱̈〱" });
        // ÷ 3031 ÷ 0041 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] LATIN CAPITAL
        // LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱A", new string[] { "〱", "A" });
        // ÷ 3031 × 0308 ÷ 0041 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈A", new string[] { "〱̈", "A" });
        // ÷ 3031 ÷ 003A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] COLON (MidLetter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱:", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 003A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈:", new string[] { "〱̈" });
        // ÷ 3031 ÷ 002C ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱,", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 002C ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈,", new string[] { "〱̈" });
        // ÷ 3031 ÷ 002E ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱.", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 002E ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈.", new string[] { "〱̈" });
        // ÷ 3031 ÷ 0030 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] DIGIT ZERO
        // (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱0", new string[] { "〱", "0" });
        // ÷ 3031 × 0308 ÷ 0030 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈0", new string[] { "〱̈", "0" });
        // ÷ 3031 × 005F ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [13.1] LOW LINE
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱_", new string[] { "〱_" });
        // ÷ 3031 × 0308 × 005F ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈_", new string[] { "〱̈_" });
        // ÷ 3031 ÷ 1F1E6 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] REGIONAL
        // INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱🇦", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈🇦", new string[] { "〱̈" });
        // ÷ 3031 ÷ 05D0 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱א", new string[] { "〱", "א" });
        // ÷ 3031 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈א", new string[] { "〱̈", "א" });
        // ÷ 3031 ÷ 0022 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\"", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 0022 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\"", new string[] { "〱̈" });
        // ÷ 3031 ÷ 0027 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱'", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 0027 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈'", new string[] { "〱̈" });
        // ÷ 3031 ÷ 231A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] WATCH (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱⌚", new string[] { "〱", "⌚" });
        // ÷ 3031 × 0308 ÷ 231A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈⌚", new string[] { "〱̈", "⌚" });
        // ÷ 3031 ÷ 0020 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] SPACE (WSegSpace)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱 ", new string[] { "〱" });
        // ÷ 3031 × 0308 ÷ 0020 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈ ", new string[] { "〱̈" });
        // ÷ 3031 × 00AD ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] SOFT HYPHEN
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱­", new string[] { "〱­" });
        // ÷ 3031 × 0308 × 00AD ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈­", new string[] { "〱̈­" });
        // ÷ 3031 × 0300 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING GRAVE
        // ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̀", new string[] { "〱̀" });
        // ÷ 3031 × 0308 × 0300 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈̀", new string[] { "〱̈̀" });
        // ÷ 3031 × 200D ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱‍", new string[] { "〱‍" });
        // ÷ 3031 × 0308 × 200D ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈‍", new string[] { "〱̈‍" });
        // ÷ 3031 ÷ 0061 × 2060 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a⁠", new string[] { "〱", "a⁠" });
        // ÷ 3031 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a⁠", new string[] { "〱̈", "a⁠" });
        // ÷ 3031 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a:", new string[] { "〱", "a" });
        // ÷ 3031 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a:", new string[] { "〱̈", "a" });
        // ÷ 3031 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a'", new string[] { "〱", "a" });
        // ÷ 3031 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a'", new string[] { "〱̈", "a" });
        // ÷ 3031 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0]
        // LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a'⁠", new string[] { "〱", "a" });
        // ÷ 3031 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a'⁠", new string[] { "〱̈", "a" });
        // ÷ 3031 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a,", new string[] { "〱", "a" });
        // ÷ 3031 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a,", new string[] { "〱̈", "a" });
        // ÷ 3031 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1:", new string[] { "〱", "1" });
        // ÷ 3031 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1:", new string[] { "〱̈", "1" });
        // ÷ 3031 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1'", new string[] { "〱", "1" });
        // ÷ 3031 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1'", new string[] { "〱̈", "1" });
        // ÷ 3031 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1,", new string[] { "〱", "1" });
        // ÷ 3031 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1,", new string[] { "〱̈", "1" });
        // ÷ 3031 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [999.0]
        // DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1.⁠", new string[] { "〱", "1" });
        // ÷ 3031 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1.⁠", new string[] { "〱̈", "1" });
        // ÷ 0041 ÷ 0001 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] <START OF HEADING>
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\u0001", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 0001 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\u0001", new string[] { "Ä" });
        // ÷ 0041 ÷ 000D ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [3.2] <CARRIAGE RETURN (CR)>
        // (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\r", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 000D ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\r", new string[] { "Ä" });
        // ÷ 0041 ÷ 000A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [3.2] <LINE FEED (LF)> (LF) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "A\n", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 000A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\n", new string[] { "Ä" });
        // ÷ 0041 ÷ 000B ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [3.2] <LINE TABULATION>
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\v", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 000B ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\v", new string[] { "Ä" });
        // ÷ 0041 ÷ 3031 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] VERTICAL KANA REPEAT
        // MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A〱", new string[] { "A", "〱" });
        // ÷ 0041 × 0308 ÷ 3031 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä〱", new string[] { "Ä", "〱" });
        // ÷ 0041 × 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "AA", new string[] { "AA" });
        // ÷ 0041 × 0308 × 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ÄA", new string[] { "ÄA" });
        // ÷ 0041 ÷ 003A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "A:", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 003A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä:", new string[] { "Ä" });
        // ÷ 0041 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A,", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä,", new string[] { "Ä" });
        // ÷ 0041 ÷ 002E ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A.", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 002E ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä.", new string[] { "Ä" });
        // ÷ 0041 × 0030 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [9.0] DIGIT ZERO (Numeric) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "A0", new string[] { "A0" });
        // ÷ 0041 × 0308 × 0030 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä0", new string[] { "Ä0" });
        // ÷ 0041 × 005F ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [13.1] LOW LINE (ExtendNumLet)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A_", new string[] { "A_" });
        // ÷ 0041 × 0308 × 005F ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä_", new string[] { "Ä_" });
        // ÷ 0041 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] REGIONAL INDICATOR
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A🇦", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä🇦", new string[] { "Ä" });
        // ÷ 0041 × 05D0 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aא", new string[] { "Aא" });
        // ÷ 0041 × 0308 × 05D0 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äא", new string[] { "Äא" });
        // ÷ 0041 ÷ 0022 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\"", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 0022 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\"", new string[] { "Ä" });
        // ÷ 0041 ÷ 0027 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A'", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 0027 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä'", new string[] { "Ä" });
        // ÷ 0041 ÷ 231A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] WATCH (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "A⌚", new string[] { "A", "⌚" });
        // ÷ 0041 × 0308 ÷ 231A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä⌚", new string[] { "Ä", "⌚" });
        // ÷ 0041 ÷ 0020 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] SPACE (WSegSpace) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "A ", new string[] { "A" });
        // ÷ 0041 × 0308 ÷ 0020 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä ", new string[] { "Ä" });
        // ÷ 0041 × 00AD ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] SOFT HYPHEN (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A­", new string[] { "A­" });
        // ÷ 0041 × 0308 × 00AD ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä­", new string[] { "Ä­" });
        // ÷ 0041 × 0300 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "À", new string[] { "À" });
        // ÷ 0041 × 0308 × 0300 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä̀", new string[] { "Ä̀" });
        // ÷ 0041 × 200D ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A‍", new string[] { "A‍" });
        // ÷ 0041 × 0308 × 200D ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä‍", new string[] { "Ä‍" });
        // ÷ 0041 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa⁠", new string[] { "Aa⁠" });
        // ÷ 0041 × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa⁠", new string[] { "Äa⁠" });
        // ÷ 0041 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa:", new string[] { "Aa" });
        // ÷ 0041 × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "Äa:", new string[] { "Äa" });
        // ÷ 0041 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa'", new string[] { "Aa" });
        // ÷ 0041 × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa'", new string[] { "Äa" });
        // ÷ 0041 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN
        // SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa'⁠", new string[] { "Aa" });
        // ÷ 0041 × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa'⁠", new string[] { "Äa" });
        // ÷ 0041 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa,", new string[] { "Aa" });
        // ÷ 0041 × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa,", new string[] { "Äa" });
        // ÷ 0041 × 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1:", new string[] { "A1" });
        // ÷ 0041 × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1:", new string[] { "Ä1" });
        // ÷ 0041 × 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1'", new string[] { "A1" });
        // ÷ 0041 × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1'", new string[] { "Ä1" });
        // ÷ 0041 × 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1,", new string[] { "A1" });
        // ÷ 0041 × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1,", new string[] { "Ä1" });
        // ÷ 0041 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1.⁠", new string[] { "A1" });
        // ÷ 0041 × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1.⁠", new string[] { "Ä1" });
        // ÷ 003A ÷ 0001 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\u0001", new string[] { });
        // ÷ 003A × 0308 ÷ 0001 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\u0001", new string[] { });
        // ÷ 003A ÷ 000D ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\r", new string[] { });
        // ÷ 003A × 0308 ÷ 000D ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\r", new string[] { });
        // ÷ 003A ÷ 000A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\n", new string[] { });
        // ÷ 003A × 0308 ÷ 000A ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\n", new string[] { });
        // ÷ 003A ÷ 000B ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\v", new string[] { });
        // ÷ 003A × 0308 ÷ 000B ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\v", new string[] { });
        // ÷ 003A ÷ 3031 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":〱", new string[] { "〱" });
        // ÷ 003A × 0308 ÷ 3031 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈〱", new string[] { "〱" });
        // ÷ 003A ÷ 0041 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ":A", new string[] { "A" });
        // ÷ 003A × 0308 ÷ 0041 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈A", new string[] { "A" });
        // ÷ 003A ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "::", new string[] { });
        // ÷ 003A × 0308 ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈:", new string[] { });
        // ÷ 003A ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":,", new string[] { });
        // ÷ 003A × 0308 ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈,", new string[] { });
        // ÷ 003A ÷ 002E ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":.", new string[] { });
        // ÷ 003A × 0308 ÷ 002E ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈.", new string[] { });
        // ÷ 003A ÷ 0030 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":0", new string[] { "0" });
        // ÷ 003A × 0308 ÷ 0030 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈0", new string[] { "0" });
        // ÷ 003A ÷ 005F ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":_", new string[] { });
        // ÷ 003A × 0308 ÷ 005F ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈_", new string[] { });
        // ÷ 003A ÷ 1F1E6 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":🇦", new string[] { });
        // ÷ 003A × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈🇦", new string[] { });
        // ÷ 003A ÷ 05D0 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ":א", new string[] { "א" });
        // ÷ 003A × 0308 ÷ 05D0 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈א", new string[] { "א" });
        // ÷ 003A ÷ 0022 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\"", new string[] { });
        // ÷ 003A × 0308 ÷ 0022 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\"", new string[] { });
        // ÷ 003A ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":'", new string[] { });
        // ÷ 003A × 0308 ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈'", new string[] { });
        // ÷ 003A ÷ 231A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":⌚", new string[] { "⌚" });
        // ÷ 003A × 0308 ÷ 231A ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈⌚", new string[] { "⌚" });
        // ÷ 003A ÷ 0020 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ": ", new string[] { });
        // ÷ 003A × 0308 ÷ 0020 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈ ", new string[] { });
        // ÷ 003A × 00AD ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":­", new string[] { });
        // ÷ 003A × 0308 × 00AD ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈­", new string[] { });
        // ÷ 003A × 0300 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ":̀", new string[] { });
        // ÷ 003A × 0308 × 0300 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈̀", new string[] { });
        // ÷ 003A × 200D ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":‍", new string[] { });
        // ÷ 003A × 0308 × 200D ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈‍", new string[] { });
        // ÷ 003A ÷ 0061 × 2060 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a⁠", new string[] { "a⁠" });
        // ÷ 003A × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a⁠", new string[] { "a⁠" });
        // ÷ 003A ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a:", new string[] { "a" });
        // ÷ 003A × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a:", new string[] { "a" });
        // ÷ 003A ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a'", new string[] { "a" });
        // ÷ 003A × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ":̈a'", new string[] { "a" });
        // ÷ 003A ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a'⁠", new string[] { "a" });
        // ÷ 003A × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a'⁠", new string[] { "a" });
        // ÷ 003A ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a,", new string[] { "a" });
        // ÷ 003A × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a,", new string[] { "a" });
        // ÷ 003A ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1:", new string[] { "1" });
        // ÷ 003A × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1:", new string[] { "1" });
        // ÷ 003A ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1'", new string[] { "1" });
        // ÷ 003A × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1'", new string[] { "1" });
        // ÷ 003A ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1,", new string[] { "1" });
        // ÷ 003A × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1,", new string[] { "1" });
        // ÷ 003A ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1.⁠", new string[] { "1" });
        // ÷ 003A × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1.⁠", new string[] { "1" });
        // ÷ 002C ÷ 0001 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\u0001", new string[] { });
        // ÷ 002C × 0308 ÷ 0001 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\u0001", new string[] { });
        // ÷ 002C ÷ 000D ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\r", new string[] { });
        // ÷ 002C × 0308 ÷ 000D ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\r", new string[] { });
        // ÷ 002C ÷ 000A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\n", new string[] { });
        // ÷ 002C × 0308 ÷ 000A ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\n", new string[] { });
        // ÷ 002C ÷ 000B ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\v", new string[] { });
        // ÷ 002C × 0308 ÷ 000B ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\v", new string[] { });
        // ÷ 002C ÷ 3031 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ",〱", new string[] { "〱" });
        // ÷ 002C × 0308 ÷ 3031 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈〱", new string[] { "〱" });
        // ÷ 002C ÷ 0041 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",A", new string[] { "A" });
        // ÷ 002C × 0308 ÷ 0041 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈A", new string[] { "A" });
        // ÷ 002C ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",:", new string[] { });
        // ÷ 002C × 0308 ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈:", new string[] { });
        // ÷ 002C ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",,", new string[] { });
        // ÷ 002C × 0308 ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈,", new string[] { });
        // ÷ 002C ÷ 002E ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",.", new string[] { });
        // ÷ 002C × 0308 ÷ 002E ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈.", new string[] { });
        // ÷ 002C ÷ 0030 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",0", new string[] { "0" });
        // ÷ 002C × 0308 ÷ 0030 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈0", new string[] { "0" });
        // ÷ 002C ÷ 005F ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",_", new string[] { });
        // ÷ 002C × 0308 ÷ 005F ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈_", new string[] { });
        // ÷ 002C ÷ 1F1E6 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",🇦", new string[] { });
        // ÷ 002C × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈🇦", new string[] { });
        // ÷ 002C ÷ 05D0 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ",א", new string[] { "א" });
        // ÷ 002C × 0308 ÷ 05D0 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈א", new string[] { "א" });
        // ÷ 002C ÷ 0022 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\"", new string[] { });
        // ÷ 002C × 0308 ÷ 0022 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\"", new string[] { });
        // ÷ 002C ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",'", new string[] { });
        // ÷ 002C × 0308 ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈'", new string[] { });
        // ÷ 002C ÷ 231A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",⌚", new string[] { "⌚" });
        // ÷ 002C × 0308 ÷ 231A ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈⌚", new string[] { "⌚" });
        // ÷ 002C ÷ 0020 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ", ", new string[] { });
        // ÷ 002C × 0308 ÷ 0020 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈ ", new string[] { });
        // ÷ 002C × 00AD ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",­", new string[] { });
        // ÷ 002C × 0308 × 00AD ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈­", new string[] { });
        // ÷ 002C × 0300 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̀", new string[] { });
        // ÷ 002C × 0308 × 0300 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈̀", new string[] { });
        // ÷ 002C × 200D ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",‍", new string[] { });
        // ÷ 002C × 0308 × 200D ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈‍", new string[] { });
        // ÷ 002C ÷ 0061 × 2060 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a⁠", new string[] { "a⁠" });
        // ÷ 002C × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a⁠", new string[] { "a⁠" });
        // ÷ 002C ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a:", new string[] { "a" });
        // ÷ 002C × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a:", new string[] { "a" });
        // ÷ 002C ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a'", new string[] { "a" });
        // ÷ 002C × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ",̈a'", new string[] { "a" });
        // ÷ 002C ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a'⁠", new string[] { "a" });
        // ÷ 002C × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a'⁠", new string[] { "a" });
        // ÷ 002C ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a,", new string[] { "a" });
        // ÷ 002C × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a,", new string[] { "a" });
        // ÷ 002C ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1:", new string[] { "1" });
        // ÷ 002C × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1:", new string[] { "1" });
        // ÷ 002C ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1'", new string[] { "1" });
        // ÷ 002C × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1'", new string[] { "1" });
        // ÷ 002C ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1,", new string[] { "1" });
        // ÷ 002C × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1,", new string[] { "1" });
        // ÷ 002C ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1.⁠", new string[] { "1" });
        // ÷ 002C × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1.⁠", new string[] { "1" });
        // ÷ 002E ÷ 0001 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ".\u0001", new string[] { });
        // ÷ 002E × 0308 ÷ 0001 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\u0001", new string[] { });
        // ÷ 002E ÷ 000D ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".\r", new string[] { });
        // ÷ 002E × 0308 ÷ 000D ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\r", new string[] { });
        // ÷ 002E ÷ 000A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".\n", new string[] { });
        // ÷ 002E × 0308 ÷ 000A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\n", new string[] { });
        // ÷ 002E ÷ 000B ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".\v", new string[] { });
        // ÷ 002E × 0308 ÷ 000B ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\v", new string[] { });
        // ÷ 002E ÷ 3031 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".〱", new string[] { "〱" });
        // ÷ 002E × 0308 ÷ 3031 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈〱", new string[] { "〱" });
        // ÷ 002E ÷ 0041 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".A", new string[] { "A" });
        // ÷ 002E × 0308 ÷ 0041 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈A", new string[] { "A" });
        // ÷ 002E ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".:", new string[] { });
        // ÷ 002E × 0308 ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈:", new string[] { });
        // ÷ 002E ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".,", new string[] { });
        // ÷ 002E × 0308 ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈,", new string[] { });
        // ÷ 002E ÷ 002E ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "..", new string[] { });
        // ÷ 002E × 0308 ÷ 002E ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈.", new string[] { });
        // ÷ 002E ÷ 0030 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".0", new string[] { "0" });
        // ÷ 002E × 0308 ÷ 0030 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈0", new string[] { "0" });
        // ÷ 002E ÷ 005F ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "._", new string[] { });
        // ÷ 002E × 0308 ÷ 005F ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈_", new string[] { });
        // ÷ 002E ÷ 1F1E6 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER
        // A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".🇦", new string[] { });
        // ÷ 002E × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈🇦", new string[] { });
        // ÷ 002E ÷ 05D0 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".א", new string[] { "א" });
        // ÷ 002E × 0308 ÷ 05D0 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈א", new string[] { "א" });
        // ÷ 002E ÷ 0022 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ".\"", new string[] { });
        // ÷ 002E × 0308 ÷ 0022 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\"", new string[] { });
        // ÷ 002E ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".'", new string[] { });
        // ÷ 002E × 0308 ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈'", new string[] { });
        // ÷ 002E ÷ 231A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".⌚", new string[] { "⌚" });
        // ÷ 002E × 0308 ÷ 231A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈⌚", new string[] { "⌚" });
        // ÷ 002E ÷ 0020 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ". ", new string[] { });
        // ÷ 002E × 0308 ÷ 0020 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈ ", new string[] { });
        // ÷ 002E × 00AD ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".­", new string[] { });
        // ÷ 002E × 0308 × 00AD ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈­", new string[] { });
        // ÷ 002E × 0300 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING GRAVE ACCENT (Extend_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̀", new string[] { });
        // ÷ 002E × 0308 × 0300 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈̀", new string[] { });
        // ÷ 002E × 200D ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".‍", new string[] { });
        // ÷ 002E × 0308 × 200D ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈‍", new string[] { });
        // ÷ 002E ÷ 0061 × 2060 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a⁠", new string[] { "a⁠" });
        // ÷ 002E × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a⁠", new string[] { "a⁠" });
        // ÷ 002E ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a:", new string[] { "a" });
        // ÷ 002E × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a:", new string[] { "a" });
        // ÷ 002E ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a'", new string[] { "a" });
        // ÷ 002E × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, ".̈a'", new string[] { "a" });
        // ÷ 002E ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a'⁠", new string[] { "a" });
        // ÷ 002E × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a'⁠", new string[] { "a" });
        // ÷ 002E ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a,", new string[] { "a" });
        // ÷ 002E × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a,", new string[] { "a" });
        // ÷ 002E ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1:", new string[] { "1" });
        // ÷ 002E × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1:", new string[] { "1" });
        // ÷ 002E ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1'", new string[] { "1" });
        // ÷ 002E × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1'", new string[] { "1" });
        // ÷ 002E ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1,", new string[] { "1" });
        // ÷ 002E × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1,", new string[] { "1" });
        // ÷ 002E ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric)
        // ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1.⁠", new string[] { "1" });
        // ÷ 002E × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1.⁠", new string[] { "1" });
        // ÷ 0030 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\u0001", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\u0001", new string[] { "0̈" });
        // ÷ 0030 ÷ 000D ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\r", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 000D ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\r", new string[] { "0̈" });
        // ÷ 0030 ÷ 000A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\n", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 000A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\n", new string[] { "0̈" });
        // ÷ 0030 ÷ 000B ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\v", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 000B ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\v", new string[] { "0̈" });
        // ÷ 0030 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0〱", new string[] { "0", "〱" });
        // ÷ 0030 × 0308 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈〱", new string[] { "0̈", "〱" });
        // ÷ 0030 × 0041 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "0A", new string[] { "0A" });
        // ÷ 0030 × 0308 × 0041 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [10.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈A", new string[] { "0̈A" });
        // ÷ 0030 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0:", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈:", new string[] { "0̈" });
        // ÷ 0030 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0,", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈,", new string[] { "0̈" });
        // ÷ 0030 ÷ 002E ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0.", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 002E ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈.", new string[] { "0̈" });
        // ÷ 0030 × 0030 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [8.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "00", new string[] { "00" });
        // ÷ 0030 × 0308 × 0030 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [8.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈0", new string[] { "0̈0" });
        // ÷ 0030 × 005F ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0_", new string[] { "0_" });
        // ÷ 0030 × 0308 × 005F ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈_", new string[] { "0̈_" });
        // ÷ 0030 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER
        // A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0🇦", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈🇦", new string[] { "0̈" });
        // ÷ 0030 × 05D0 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] HEBREW LETTER ALEF (Hebrew_Letter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0א", new string[] { "0א" });
        // ÷ 0030 × 0308 × 05D0 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [10.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈א", new string[] { "0̈א" });
        // ÷ 0030 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "0\"", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\"", new string[] { "0̈" });
        // ÷ 0030 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0'", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈'", new string[] { "0̈" });
        // ÷ 0030 ÷ 231A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0⌚", new string[] { "0", "⌚" });
        // ÷ 0030 × 0308 ÷ 231A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈⌚", new string[] { "0̈", "⌚" });
        // ÷ 0030 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0 ", new string[] { "0" });
        // ÷ 0030 × 0308 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈ ", new string[] { "0̈" });
        // ÷ 0030 × 00AD ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0­", new string[] { "0­" });
        // ÷ 0030 × 0308 × 00AD ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈­", new string[] { "0̈­" });
        // ÷ 0030 × 0300 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "0̀", new string[] { "0̀" });
        // ÷ 0030 × 0308 × 0300 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈̀", new string[] { "0̈̀" });
        // ÷ 0030 × 200D ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0‍", new string[] { "0‍" });
        // ÷ 0030 × 0308 × 200D ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈‍", new string[] { "0̈‍" });
        // ÷ 0030 × 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a⁠", new string[] { "0a⁠" });
        // ÷ 0030 × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a⁠", new string[] { "0̈a⁠" });
        // ÷ 0030 × 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a:", new string[] { "0a" });
        // ÷ 0030 × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a:", new string[] { "0̈a" });
        // ÷ 0030 × 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a'", new string[] { "0a" });
        // ÷ 0030 × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "0̈a'", new string[] { "0̈a" });
        // ÷ 0030 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a'⁠", new string[] { "0a" });
        // ÷ 0030 × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a'⁠", new string[] { "0̈a" });
        // ÷ 0030 × 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [10.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a,", new string[] { "0a" });
        // ÷ 0030 × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a,", new string[] { "0̈a" });
        // ÷ 0030 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [8.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01:", new string[] { "01" });
        // ÷ 0030 × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1:", new string[] { "0̈1" });
        // ÷ 0030 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [8.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01'", new string[] { "01" });
        // ÷ 0030 × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1'", new string[] { "0̈1" });
        // ÷ 0030 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [8.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01,", new string[] { "01" });
        // ÷ 0030 × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1,", new string[] { "0̈1" });
        // ÷ 0030 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [8.0] DIGIT ONE (Numeric) ÷
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01.⁠", new string[] { "01" });
        // ÷ 0030 × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1.⁠", new string[] { "0̈1" });
        // ÷ 005F ÷ 0001 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\u0001", new string[] { });
        // ÷ 005F × 0308 ÷ 0001 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\u0001", new string[] { });
        // ÷ 005F ÷ 000D ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\r", new string[] { });
        // ÷ 005F × 0308 ÷ 000D ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\r", new string[] { });
        // ÷ 005F ÷ 000A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_\n", new string[] { });
        // ÷ 005F × 0308 ÷ 000A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\n", new string[] { });
        // ÷ 005F ÷ 000B ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\v", new string[] { });
        // ÷ 005F × 0308 ÷ 000B ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\v", new string[] { });
        // ÷ 005F × 3031 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_〱", new string[] { "_〱" });
        // ÷ 005F × 0308 × 3031 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈〱", new string[] { "_̈〱" });
        // ÷ 005F × 0041 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] LATIN CAPITAL LETTER A (ALetter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_A", new string[] { "_A" });
        // ÷ 005F × 0308 × 0041 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈A", new string[] { "_̈A" });
        // ÷ 005F ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_:", new string[] { });
        // ÷ 005F × 0308 ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈:", new string[] { });
        // ÷ 005F ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_,", new string[] { });
        // ÷ 005F × 0308 ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈,", new string[] { });
        // ÷ 005F ÷ 002E ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_.", new string[] { });
        // ÷ 005F × 0308 ÷ 002E ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈.", new string[] { });
        // ÷ 005F × 0030 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_0", new string[] { "_0" });
        // ÷ 005F × 0308 × 0030 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈0", new string[] { "_̈0" });
        // ÷ 005F × 005F ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "__", new string[] { });
        // ÷ 005F × 0308 × 005F ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈_", new string[] { });
        // ÷ 005F ÷ 1F1E6 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_🇦", new string[] { });
        // ÷ 005F × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈🇦", new string[] { });
        // ÷ 005F × 05D0 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_א", new string[] { "_א" });
        // ÷ 005F × 0308 × 05D0 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈א", new string[] { "_̈א" });
        // ÷ 005F ÷ 0022 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\"", new string[] { });
        // ÷ 005F × 0308 ÷ 0022 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\"", new string[] { });
        // ÷ 005F ÷ 0027 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_'", new string[] { });
        // ÷ 005F × 0308 ÷ 0027 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈'", new string[] { });
        // ÷ 005F ÷ 231A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_⌚", new string[] { "⌚" });
        // ÷ 005F × 0308 ÷ 231A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈⌚", new string[] { "⌚" });
        // ÷ 005F ÷ 0020 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_ ", new string[] { });
        // ÷ 005F × 0308 ÷ 0020 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈ ", new string[] { });
        // ÷ 005F × 00AD ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_­", new string[] { });
        // ÷ 005F × 0308 × 00AD ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈­", new string[] { });
        // ÷ 005F × 0300 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̀", new string[] { });
        // ÷ 005F × 0308 × 0300 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈̀", new string[] { });
        // ÷ 005F × 200D ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_‍", new string[] { });
        // ÷ 005F × 0308 × 200D ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈‍", new string[] { });
        // ÷ 005F × 0061 × 2060 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a⁠", new string[] { "_a⁠" });
        // ÷ 005F × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a⁠", new string[] { "_̈a⁠" });
        // ÷ 005F × 0061 ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a:", new string[] { "_a" });
        // ÷ 005F × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a:", new string[] { "_̈a" });
        // ÷ 005F × 0061 ÷ 0027 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a'", new string[] { "_a" });
        // ÷ 005F × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "_̈a'", new string[] { "_̈a" });
        // ÷ 005F × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a'⁠", new string[] { "_a" });
        // ÷ 005F × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a'⁠", new string[] { "_̈a" });
        // ÷ 005F × 0061 ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a,", new string[] { "_a" });
        // ÷ 005F × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a,", new string[] { "_̈a" });
        // ÷ 005F × 0031 ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1:", new string[] { "_1" });
        // ÷ 005F × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1:", new string[] { "_̈1" });
        // ÷ 005F × 0031 ÷ 0027 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1'", new string[] { "_1" });
        // ÷ 005F × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1'", new string[] { "_̈1" });
        // ÷ 005F × 0031 ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1,", new string[] { "_1" });
        // ÷ 005F × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1,", new string[] { "_̈1" });
        // ÷ 005F × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1.⁠", new string[] { "_1" });
        // ÷ 005F × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1.⁠", new string[] { "_̈1" });
        // ÷ 1F1E6 ÷ 0001 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] <START OF
        // HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\u0001", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 0001 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\u0001", new string[] { });
        // ÷ 1F1E6 ÷ 000D ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [3.2] <CARRIAGE RETURN
        // (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\r", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 000D ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\r", new string[] { });
        // ÷ 1F1E6 ÷ 000A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [3.2] <LINE FEED (LF)>
        // (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\n", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 000A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\n", new string[] { });
        // ÷ 1F1E6 ÷ 000B ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [3.2] <LINE
        // TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\v", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 000B ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\v", new string[] { });
        // ÷ 1F1E6 ÷ 3031 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] VERTICAL KANA
        // REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦〱", new string[] { "〱" });
        // ÷ 1F1E6 × 0308 ÷ 3031 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈〱", new string[] { "〱" });
        // ÷ 1F1E6 ÷ 0041 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] LATIN CAPITAL
        // LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦A", new string[] { "A" });
        // ÷ 1F1E6 × 0308 ÷ 0041 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈A", new string[] { "A" });
        // ÷ 1F1E6 ÷ 003A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦:", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 003A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈:", new string[] { });
        // ÷ 1F1E6 ÷ 002C ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] COMMA (MidNum)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦,", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 002C ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈,", new string[] { });
        // ÷ 1F1E6 ÷ 002E ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦.", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 002E ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈.", new string[] { });
        // ÷ 1F1E6 ÷ 0030 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] DIGIT ZERO
        // (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦0", new string[] { "0" });
        // ÷ 1F1E6 × 0308 ÷ 0030 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈0", new string[] { "0" });
        // ÷ 1F1E6 ÷ 005F ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] LOW LINE
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦_", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 005F ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈_", new string[] { });
        // ÷ 1F1E6 × 1F1E6 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [15.0] REGIONAL
        // INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦🇦", new string[] { "🇦🇦" });
        // ÷ 1F1E6 × 0308 × 1F1E6 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [15.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈🇦", new string[] { "🇦̈🇦" });
        // ÷ 1F1E6 ÷ 05D0 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] HEBREW LETTER
        // ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦א", new string[] { "א" });
        // ÷ 1F1E6 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈א", new string[] { "א" });
        // ÷ 1F1E6 ÷ 0022 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\"", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 0022 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\"", new string[] { });
        // ÷ 1F1E6 ÷ 0027 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦'", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 0027 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈'", new string[] { });
        // ÷ 1F1E6 ÷ 231A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] WATCH
        // (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦⌚", new string[] { "⌚" });
        // ÷ 1F1E6 × 0308 ÷ 231A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈⌚", new string[] { "⌚" });
        // ÷ 1F1E6 ÷ 0020 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] SPACE
        // (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦 ", new string[] { });
        // ÷ 1F1E6 × 0308 ÷ 0020 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈ ", new string[] { });
        // ÷ 1F1E6 × 00AD ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] SOFT HYPHEN
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦­", new string[] { });
        // ÷ 1F1E6 × 0308 × 00AD ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈­", new string[] { });
        // ÷ 1F1E6 × 0300 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING GRAVE
        // ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̀", new string[] { });
        // ÷ 1F1E6 × 0308 × 0300 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈̀", new string[] { });
        // ÷ 1F1E6 × 200D ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] ZERO WIDTH
        // JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦‍", new string[] { });
        // ÷ 1F1E6 × 0308 × 200D ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈‍", new string[] { });
        // ÷ 1F1E6 ÷ 0061 × 2060 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] LATIN
        // SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a⁠", new string[] { "a⁠" });
        // ÷ 1F1E6 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a⁠", new string[] { "a⁠" });
        // ÷ 1F1E6 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] LATIN
        // SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a:", new string[] { "a" });
        // ÷ 1F1E6 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a:", new string[] { "a" });
        // ÷ 1F1E6 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] LATIN
        // SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a'", new string[] { "a" });
        // ÷ 1F1E6 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a'", new string[] { "a" });
        // ÷ 1F1E6 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0]
        // LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a'⁠", new string[] { "a" });
        // ÷ 1F1E6 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a'⁠", new string[] { "a" });
        // ÷ 1F1E6 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] LATIN
        // SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a,", new string[] { "a" });
        // ÷ 1F1E6 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a,", new string[] { "a" });
        // ÷ 1F1E6 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] DIGIT
        // ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1:", new string[] { "1" });
        // ÷ 1F1E6 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1:", new string[] { "1" });
        // ÷ 1F1E6 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] DIGIT
        // ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1'", new string[] { "1" });
        // ÷ 1F1E6 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1'", new string[] { "1" });
        // ÷ 1F1E6 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0] DIGIT
        // ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1,", new string[] { "1" });
        // ÷ 1F1E6 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1,", new string[] { "1" });
        // ÷ 1F1E6 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [999.0]
        // DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1.⁠", new string[] { "1" });
        // ÷ 1F1E6 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1.⁠", new string[] { "1" });
        // ÷ 05D0 ÷ 0001 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] <START OF HEADING>
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\u0001", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 0001 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\u0001", new string[] { "א̈" });
        // ÷ 05D0 ÷ 000D ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [3.2] <CARRIAGE RETURN (CR)>
        // (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\r", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 000D ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\r", new string[] { "א̈" });
        // ÷ 05D0 ÷ 000A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [3.2] <LINE FEED (LF)> (LF)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\n", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 000A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\n", new string[] { "א̈" });
        // ÷ 05D0 ÷ 000B ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [3.2] <LINE TABULATION>
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\v", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 000B ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\v", new string[] { "א̈" });
        // ÷ 05D0 ÷ 3031 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] VERTICAL KANA REPEAT
        // MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א〱", new string[] { "א", "〱" });
        // ÷ 05D0 × 0308 ÷ 3031 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈〱", new string[] { "א̈", "〱" });
        // ÷ 05D0 × 0041 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אA", new string[] { "אA" });
        // ÷ 05D0 × 0308 × 0041 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈A", new string[] { "א̈A" });
        // ÷ 05D0 ÷ 003A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "א:", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 003A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈:", new string[] { "א̈" });
        // ÷ 05D0 ÷ 002C ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "א,", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 002C ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈,", new string[] { "א̈" });
        // ÷ 05D0 ÷ 002E ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א.", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 002E ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈.", new string[] { "א̈" });
        // ÷ 05D0 × 0030 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [9.0] DIGIT ZERO (Numeric) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "א0", new string[] { "א0" });
        // ÷ 05D0 × 0308 × 0030 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈0", new string[] { "א̈0" });
        // ÷ 05D0 × 005F ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [13.1] LOW LINE
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א_", new string[] { "א_" });
        // ÷ 05D0 × 0308 × 005F ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈_", new string[] { "א̈_" });
        // ÷ 05D0 ÷ 1F1E6 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] REGIONAL INDICATOR
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א🇦", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈🇦", new string[] { "א̈" });
        // ÷ 05D0 × 05D0 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אא", new string[] { "אא" });
        // ÷ 05D0 × 0308 × 05D0 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈א", new string[] { "א̈א" });
        // ÷ 05D0 ÷ 0022 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\"", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 0022 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\"", new string[] { "א̈" });
        // ÷ 05D0 × 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [7.1] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א'", new string[] { "א'" });
        // ÷ 05D0 × 0308 × 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [7.1] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈'", new string[] { "א̈'" });
        // ÷ 05D0 ÷ 231A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] WATCH (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "א⌚", new string[] { "א", "⌚" });
        // ÷ 05D0 × 0308 ÷ 231A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈⌚", new string[] { "א̈", "⌚" });
        // ÷ 05D0 ÷ 0020 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [999.0] SPACE (WSegSpace) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "א ", new string[] { "א" });
        // ÷ 05D0 × 0308 ÷ 0020 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈ ", new string[] { "א̈" });
        // ÷ 05D0 × 00AD ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] SOFT HYPHEN
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א­", new string[] { "א­" });
        // ÷ 05D0 × 0308 × 00AD ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈­", new string[] { "א̈­" });
        // ÷ 05D0 × 0300 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̀", new string[] { "א̀" });
        // ÷ 05D0 × 0308 × 0300 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈̀", new string[] { "א̈̀" });
        // ÷ 05D0 × 200D ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א‍", new string[] { "א‍" });
        // ÷ 05D0 × 0308 × 200D ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈‍", new string[] { "א̈‍" });
        // ÷ 05D0 × 0061 × 2060 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa⁠", new string[] { "אa⁠" });
        // ÷ 05D0 × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a⁠", new string[] { "א̈a⁠" });
        // ÷ 05D0 × 0061 ÷ 003A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa:", new string[] { "אa" });
        // ÷ 05D0 × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a:", new string[] { "א̈a" });
        // ÷ 05D0 × 0061 ÷ 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa'", new string[] { "אa" });
        // ÷ 05D0 × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a'", new string[] { "א̈a" });
        // ÷ 05D0 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] LATIN
        // SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa'⁠", new string[] { "אa" });
        // ÷ 05D0 × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a'⁠", new string[] { "א̈a" });
        // ÷ 05D0 × 0061 ÷ 002C ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa,", new string[] { "אa" });
        // ÷ 05D0 × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a,", new string[] { "א̈a" });
        // ÷ 05D0 × 0031 ÷ 003A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1:", new string[] { "א1" });
        // ÷ 05D0 × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "א̈1:", new string[] { "א̈1" });
        // ÷ 05D0 × 0031 ÷ 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1'", new string[] { "א1" });
        // ÷ 05D0 × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈1'", new string[] { "א̈1" });
        // ÷ 05D0 × 0031 ÷ 002C ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1,", new string[] { "א1" });
        // ÷ 05D0 × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈1,", new string[] { "א̈1" });
        // ÷ 05D0 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [9.0] DIGIT
        // ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1.⁠", new string[] { "א1" });
        // ÷ 05D0 × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈1.⁠", new string[] { "א̈1" });
        // ÷ 0022 ÷ 0001 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] <START OF HEADING>
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\u0001", new string[] { });
        // ÷ 0022 × 0308 ÷ 0001 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\u0001", new string[] { });
        // ÷ 0022 ÷ 000D ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\r", new string[] { });
        // ÷ 0022 × 0308 ÷ 000D ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\r", new string[] { });
        // ÷ 0022 ÷ 000A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [3.2] <LINE FEED (LF)> (LF) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"\n", new string[] { });
        // ÷ 0022 × 0308 ÷ 000A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\n", new string[] { });
        // ÷ 0022 ÷ 000B ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [3.2] <LINE TABULATION> (Newline)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\v", new string[] { });
        // ÷ 0022 × 0308 ÷ 000B ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\v", new string[] { });
        // ÷ 0022 ÷ 3031 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"〱", new string[] { "〱" });
        // ÷ 0022 × 0308 ÷ 3031 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈〱", new string[] { "〱" });
        // ÷ 0022 ÷ 0041 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"A", new string[] { "A" });
        // ÷ 0022 × 0308 ÷ 0041 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈A", new string[] { "A" });
        // ÷ 0022 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\":", new string[] { });
        // ÷ 0022 × 0308 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈:", new string[] { });
        // ÷ 0022 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\",", new string[] { });
        // ÷ 0022 × 0308 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈,", new string[] { });
        // ÷ 0022 ÷ 002E ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\".", new string[] { });
        // ÷ 0022 × 0308 ÷ 002E ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈.", new string[] { });
        // ÷ 0022 ÷ 0030 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] DIGIT ZERO (Numeric) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"0", new string[] { "0" });
        // ÷ 0022 × 0308 ÷ 0030 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈0", new string[] { "0" });
        // ÷ 0022 ÷ 005F ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"_", new string[] { });
        // ÷ 0022 × 0308 ÷ 005F ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈_", new string[] { });
        // ÷ 0022 ÷ 1F1E6 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] REGIONAL INDICATOR
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"🇦", new string[] { });
        // ÷ 0022 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈🇦", new string[] { });
        // ÷ 0022 ÷ 05D0 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"א", new string[] { "א" });
        // ÷ 0022 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈א", new string[] { "א" });
        // ÷ 0022 ÷ 0022 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\"", new string[] { });
        // ÷ 0022 × 0308 ÷ 0022 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\"", new string[] { });
        // ÷ 0022 ÷ 0027 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] APOSTROPHE (Single_Quote)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"'", new string[] { });
        // ÷ 0022 × 0308 ÷ 0027 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈'", new string[] { });
        // ÷ 0022 ÷ 231A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"⌚", new string[] { "⌚" });
        // ÷ 0022 × 0308 ÷ 231A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈⌚", new string[] { "⌚" });
        // ÷ 0022 ÷ 0020 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\" ", new string[] { });
        // ÷ 0022 × 0308 ÷ 0020 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈ ", new string[] { });
        // ÷ 0022 × 00AD ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"­", new string[] { });
        // ÷ 0022 × 0308 × 00AD ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈­", new string[] { });
        // ÷ 0022 × 0300 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̀", new string[] { });
        // ÷ 0022 × 0308 × 0300 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈̀", new string[] { });
        // ÷ 0022 × 200D ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] ZERO WIDTH JOINER (ZWJ_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"‍", new string[] { });
        // ÷ 0022 × 0308 × 200D ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈‍", new string[] { });
        // ÷ 0022 ÷ 0061 × 2060 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LATIN SMALL LETTER
        // A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a⁠", new string[] { "a⁠" });
        // ÷ 0022 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a⁠", new string[] { "a⁠" });
        // ÷ 0022 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a:", new string[] { "a" });
        // ÷ 0022 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a:", new string[] { "a" });
        // ÷ 0022 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a'", new string[] { "a" });
        // ÷ 0022 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a'", new string[] { "a" });
        // ÷ 0022 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"a'⁠", new string[] { "a" });
        // ÷ 0022 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a'⁠", new string[] { "a" });
        // ÷ 0022 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a,", new string[] { "a" });
        // ÷ 0022 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a,", new string[] { "a" });
        // ÷ 0022 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1:", new string[] { "1" });
        // ÷ 0022 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1:", new string[] { "1" });
        // ÷ 0022 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1'", new string[] { "1" });
        // ÷ 0022 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1'", new string[] { "1" });
        // ÷ 0022 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1,", new string[] { "1" });
        // ÷ 0022 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1,", new string[] { "1" });
        // ÷ 0022 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1.⁠", new string[] { "1" });
        // ÷ 0022 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1.⁠", new string[] { "1" });
        // ÷ 0027 ÷ 0001 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'\u0001", new string[] { });
        // ÷ 0027 × 0308 ÷ 0001 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\u0001", new string[] { });
        // ÷ 0027 ÷ 000D ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'\r", new string[] { });
        // ÷ 0027 × 0308 ÷ 000D ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\r", new string[] { });
        // ÷ 0027 ÷ 000A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'\n", new string[] { });
        // ÷ 0027 × 0308 ÷ 000A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\n", new string[] { });
        // ÷ 0027 ÷ 000B ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'\v", new string[] { });
        // ÷ 0027 × 0308 ÷ 000B ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\v", new string[] { });
        // ÷ 0027 ÷ 3031 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'〱", new string[] { "〱" });
        // ÷ 0027 × 0308 ÷ 3031 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈〱", new string[] { "〱" });
        // ÷ 0027 ÷ 0041 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'A", new string[] { "A" });
        // ÷ 0027 × 0308 ÷ 0041 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈A", new string[] { "A" });
        // ÷ 0027 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "':", new string[] { });
        // ÷ 0027 × 0308 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈:", new string[] { });
        // ÷ 0027 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "',", new string[] { });
        // ÷ 0027 × 0308 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈,", new string[] { });
        // ÷ 0027 ÷ 002E ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'.", new string[] { });
        // ÷ 0027 × 0308 ÷ 002E ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈.", new string[] { });
        // ÷ 0027 ÷ 0030 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'0", new string[] { "0" });
        // ÷ 0027 × 0308 ÷ 0030 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈0", new string[] { "0" });
        // ÷ 0027 ÷ 005F ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'_", new string[] { });
        // ÷ 0027 × 0308 ÷ 005F ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈_", new string[] { });
        // ÷ 0027 ÷ 1F1E6 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'🇦", new string[] { });
        // ÷ 0027 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈🇦", new string[] { });
        // ÷ 0027 ÷ 05D0 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'א", new string[] { "א" });
        // ÷ 0027 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈א", new string[] { "א" });
        // ÷ 0027 ÷ 0022 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] QUOTATION MARK (Double_Quote)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'\"", new string[] { });
        // ÷ 0027 × 0308 ÷ 0022 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\"", new string[] { });
        // ÷ 0027 ÷ 0027 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "''", new string[] { });
        // ÷ 0027 × 0308 ÷ 0027 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈'", new string[] { });
        // ÷ 0027 ÷ 231A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'⌚", new string[] { "⌚" });
        // ÷ 0027 × 0308 ÷ 231A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈⌚", new string[] { "⌚" });
        // ÷ 0027 ÷ 0020 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "' ", new string[] { });
        // ÷ 0027 × 0308 ÷ 0020 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈ ", new string[] { });
        // ÷ 0027 × 00AD ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'­", new string[] { });
        // ÷ 0027 × 0308 × 00AD ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈­", new string[] { });
        // ÷ 0027 × 0300 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̀", new string[] { });
        // ÷ 0027 × 0308 × 0300 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈̀", new string[] { });
        // ÷ 0027 × 200D ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'‍", new string[] { });
        // ÷ 0027 × 0308 × 200D ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈‍", new string[] { });
        // ÷ 0027 ÷ 0061 × 2060 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a⁠", new string[] { "a⁠" });
        // ÷ 0027 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈a⁠", new string[] { "a⁠" });
        // ÷ 0027 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a:", new string[] { "a" });
        // ÷ 0027 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'̈a:", new string[] { "a" });
        // ÷ 0027 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a'", new string[] { "a" });
        // ÷ 0027 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈a'", new string[] { "a" });
        // ÷ 0027 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'a'⁠", new string[] { "a" });
        // ÷ 0027 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈a'⁠", new string[] { "a" });
        // ÷ 0027 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a,", new string[] { "a" });
        // ÷ 0027 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'̈a,", new string[] { "a" });
        // ÷ 0027 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1:", new string[] { "1" });
        // ÷ 0027 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈1:", new string[] { "1" });
        // ÷ 0027 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1'", new string[] { "1" });
        // ÷ 0027 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "'̈1'", new string[] { "1" });
        // ÷ 0027 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1,", new string[] { "1" });
        // ÷ 0027 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈1,", new string[] { "1" });
        // ÷ 0027 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1.⁠", new string[] { "1" });
        // ÷ 0027 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈1.⁠", new string[] { "1" });
        // ÷ 231A ÷ 0001 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\u0001", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 0001 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\u0001", new string[] { "⌚̈" });
        // ÷ 231A ÷ 000D ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\r", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 000D ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\r", new string[] { "⌚̈" });
        // ÷ 231A ÷ 000A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\n", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 000A ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\n", new string[] { "⌚̈" });
        // ÷ 231A ÷ 000B ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\v", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 000B ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\v", new string[] { "⌚̈" });
        // ÷ 231A ÷ 3031 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚〱", new string[] { "⌚", "〱" });
        // ÷ 231A × 0308 ÷ 3031 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈〱", new string[] { "⌚̈", "〱" });
        // ÷ 231A ÷ 0041 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚A", new string[] { "⌚", "A" });
        // ÷ 231A × 0308 ÷ 0041 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈A", new string[] { "⌚̈", "A" });
        // ÷ 231A ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚:", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈:", new string[] { "⌚̈" });
        // ÷ 231A ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚,", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈,", new string[] { "⌚̈" });
        // ÷ 231A ÷ 002E ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚.", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 002E ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈.", new string[] { "⌚̈" });
        // ÷ 231A ÷ 0030 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚0", new string[] { "⌚", "0" });
        // ÷ 231A × 0308 ÷ 0030 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈0", new string[] { "⌚̈", "0" });
        // ÷ 231A ÷ 005F ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚_", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 005F ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈_", new string[] { "⌚̈" });
        // ÷ 231A ÷ 1F1E6 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚🇦", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈🇦", new string[] { "⌚̈" });
        // ÷ 231A ÷ 05D0 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚א", new string[] { "⌚", "א" });
        // ÷ 231A × 0308 ÷ 05D0 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈א", new string[] { "⌚̈", "א" });
        // ÷ 231A ÷ 0022 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\"", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 0022 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\"", new string[] { "⌚̈" });
        // ÷ 231A ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚'", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈'", new string[] { "⌚̈" });
        // ÷ 231A ÷ 231A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚⌚", new string[] { "⌚", "⌚" });
        // ÷ 231A × 0308 ÷ 231A ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈⌚", new string[] { "⌚̈", "⌚" });
        // ÷ 231A ÷ 0020 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚ ", new string[] { "⌚" });
        // ÷ 231A × 0308 ÷ 0020 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈ ", new string[] { "⌚̈" });
        // ÷ 231A × 00AD ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚­", new string[] { "⌚­" });
        // ÷ 231A × 0308 × 00AD ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈­", new string[] { "⌚̈­" });
        // ÷ 231A × 0300 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚̀", new string[] { "⌚̀" });
        // ÷ 231A × 0308 × 0300 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈̀", new string[] { "⌚̈̀" });
        // ÷ 231A × 200D ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚‍", new string[] { "⌚‍" });
        // ÷ 231A × 0308 × 200D ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈‍", new string[] { "⌚̈‍" });
        // ÷ 231A ÷ 0061 × 2060 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a⁠", new string[] { "⌚", "a⁠" });
        // ÷ 231A × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a⁠", new string[] { "⌚̈", "a⁠" });
        // ÷ 231A ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a:", new string[] { "⌚", "a" });
        // ÷ 231A × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a:", new string[] { "⌚̈", "a" });
        // ÷ 231A ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a'", new string[] { "⌚", "a" });
        // ÷ 231A × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a'", new string[] { "⌚̈", "a" });
        // ÷ 231A ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a'⁠", new string[] { "⌚", "a" });
        // ÷ 231A × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a'⁠", new string[] { "⌚̈", "a" });
        // ÷ 231A ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a,", new string[] { "⌚", "a" });
        // ÷ 231A × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a,", new string[] { "⌚̈", "a" });
        // ÷ 231A ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1:", new string[] { "⌚", "1" });
        // ÷ 231A × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1:", new string[] { "⌚̈", "1" });
        // ÷ 231A ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1'", new string[] { "⌚", "1" });
        // ÷ 231A × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1'", new string[] { "⌚̈", "1" });
        // ÷ 231A ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1,", new string[] { "⌚", "1" });
        // ÷ 231A × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1,", new string[] { "⌚̈", "1" });
        // ÷ 231A ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1.⁠", new string[] { "⌚", "1" });
        // ÷ 231A × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1.⁠", new string[] { "⌚̈", "1" });
        // ÷ 0020 ÷ 0001 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \u0001", new string[] { });
        // ÷ 0020 × 0308 ÷ 0001 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\u0001", new string[] { });
        // ÷ 0020 ÷ 000D ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \r", new string[] { });
        // ÷ 0020 × 0308 ÷ 000D ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\r", new string[] { });
        // ÷ 0020 ÷ 000A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \n", new string[] { });
        // ÷ 0020 × 0308 ÷ 000A ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\n", new string[] { });
        // ÷ 0020 ÷ 000B ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \v", new string[] { });
        // ÷ 0020 × 0308 ÷ 000B ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\v", new string[] { });
        // ÷ 0020 ÷ 3031 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 〱", new string[] { "〱" });
        // ÷ 0020 × 0308 ÷ 3031 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈〱", new string[] { "〱" });
        // ÷ 0020 ÷ 0041 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, " A", new string[] { "A" });
        // ÷ 0020 × 0308 ÷ 0041 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈A", new string[] { "A" });
        // ÷ 0020 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " :", new string[] { });
        // ÷ 0020 × 0308 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈:", new string[] { });
        // ÷ 0020 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ,", new string[] { });
        // ÷ 0020 × 0308 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈,", new string[] { });
        // ÷ 0020 ÷ 002E ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " .", new string[] { });
        // ÷ 0020 × 0308 ÷ 002E ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈.", new string[] { });
        // ÷ 0020 ÷ 0030 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 0", new string[] { "0" });
        // ÷ 0020 × 0308 ÷ 0030 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈0", new string[] { "0" });
        // ÷ 0020 ÷ 005F ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " _", new string[] { });
        // ÷ 0020 × 0308 ÷ 005F ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈_", new string[] { });
        // ÷ 0020 ÷ 1F1E6 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 🇦", new string[] { });
        // ÷ 0020 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈🇦", new string[] { });
        // ÷ 0020 ÷ 05D0 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, " א", new string[] { "א" });
        // ÷ 0020 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈א", new string[] { "א" });
        // ÷ 0020 ÷ 0022 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \"", new string[] { });
        // ÷ 0020 × 0308 ÷ 0022 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\"", new string[] { });
        // ÷ 0020 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " '", new string[] { });
        // ÷ 0020 × 0308 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈'", new string[] { });
        // ÷ 0020 ÷ 231A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ⌚", new string[] { "⌚" });
        // ÷ 0020 × 0308 ÷ 231A ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈⌚", new string[] { "⌚" });
        // ÷ 0020 × 0020 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [3.4] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "  ", new string[] { });
        // ÷ 0020 × 0308 ÷ 0020 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈ ", new string[] { });
        // ÷ 0020 × 00AD ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ­", new string[] { });
        // ÷ 0020 × 0308 × 00AD ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈­", new string[] { });
        // ÷ 0020 × 0300 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, " ̀", new string[] { });
        // ÷ 0020 × 0308 × 0300 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈̀", new string[] { });
        // ÷ 0020 × 200D ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ‍", new string[] { });
        // ÷ 0020 × 0308 × 200D ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈‍", new string[] { });
        // ÷ 0020 ÷ 0061 × 2060 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a⁠", new string[] { "a⁠" });
        // ÷ 0020 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a⁠", new string[] { "a⁠" });
        // ÷ 0020 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a:", new string[] { "a" });
        // ÷ 0020 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a:", new string[] { "a" });
        // ÷ 0020 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a'", new string[] { "a" });
        // ÷ 0020 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, " ̈a'", new string[] { "a" });
        // ÷ 0020 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a'⁠", new string[] { "a" });
        // ÷ 0020 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a'⁠", new string[] { "a" });
        // ÷ 0020 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a,", new string[] { "a" });
        // ÷ 0020 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a,", new string[] { "a" });
        // ÷ 0020 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1:", new string[] { "1" });
        // ÷ 0020 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1:", new string[] { "1" });
        // ÷ 0020 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1'", new string[] { "1" });
        // ÷ 0020 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1'", new string[] { "1" });
        // ÷ 0020 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1,", new string[] { "1" });
        // ÷ 0020 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1,", new string[] { "1" });
        // ÷ 0020 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1.⁠", new string[] { "1" });
        // ÷ 0020 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1.⁠", new string[] { "1" });
        // ÷ 00AD ÷ 0001 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\u0001", new string[] { });
        // ÷ 00AD × 0308 ÷ 0001 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\u0001", new string[] { });
        // ÷ 00AD ÷ 000D ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\r", new string[] { });
        // ÷ 00AD × 0308 ÷ 000D ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\r", new string[] { });
        // ÷ 00AD ÷ 000A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­\n", new string[] { });
        // ÷ 00AD × 0308 ÷ 000A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\n", new string[] { });
        // ÷ 00AD ÷ 000B ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\v", new string[] { });
        // ÷ 00AD × 0308 ÷ 000B ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\v", new string[] { });
        // ÷ 00AD ÷ 3031 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­〱", new string[] { "〱" });
        // ÷ 00AD × 0308 ÷ 3031 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈〱", new string[] { "〱" });
        // ÷ 00AD ÷ 0041 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­A", new string[] { "A" });
        // ÷ 00AD × 0308 ÷ 0041 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈A", new string[] { "A" });
        // ÷ 00AD ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­:", new string[] { });
        // ÷ 00AD × 0308 ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈:", new string[] { });
        // ÷ 00AD ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­,", new string[] { });
        // ÷ 00AD × 0308 ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈,", new string[] { });
        // ÷ 00AD ÷ 002E ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­.", new string[] { });
        // ÷ 00AD × 0308 ÷ 002E ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈.", new string[] { });
        // ÷ 00AD ÷ 0030 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­0", new string[] { "0" });
        // ÷ 00AD × 0308 ÷ 0030 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈0", new string[] { "0" });
        // ÷ 00AD ÷ 005F ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­_", new string[] { });
        // ÷ 00AD × 0308 ÷ 005F ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈_", new string[] { });
        // ÷ 00AD ÷ 1F1E6 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­🇦", new string[] { });
        // ÷ 00AD × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈🇦", new string[] { });
        // ÷ 00AD ÷ 05D0 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­א", new string[] { "א" });
        // ÷ 00AD × 0308 ÷ 05D0 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈א", new string[] { "א" });
        // ÷ 00AD ÷ 0022 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\"", new string[] { });
        // ÷ 00AD × 0308 ÷ 0022 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\"", new string[] { });
        // ÷ 00AD ÷ 0027 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­'", new string[] { });
        // ÷ 00AD × 0308 ÷ 0027 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈'", new string[] { });
        // ÷ 00AD ÷ 231A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­⌚", new string[] { "⌚" });
        // ÷ 00AD × 0308 ÷ 231A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈⌚", new string[] { "⌚" });
        // ÷ 00AD ÷ 0020 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­ ", new string[] { });
        // ÷ 00AD × 0308 ÷ 0020 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈ ", new string[] { });
        // ÷ 00AD × 00AD ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­­", new string[] { });
        // ÷ 00AD × 0308 × 00AD ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈­", new string[] { });
        // ÷ 00AD × 0300 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̀", new string[] { });
        // ÷ 00AD × 0308 × 0300 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈̀", new string[] { });
        // ÷ 00AD × 200D ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­‍", new string[] { });
        // ÷ 00AD × 0308 × 200D ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈‍", new string[] { });
        // ÷ 00AD ÷ 0061 × 2060 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a⁠", new string[] { "a⁠" });
        // ÷ 00AD × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a⁠", new string[] { "a⁠" });
        // ÷ 00AD ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a:", new string[] { "a" });
        // ÷ 00AD × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a:", new string[] { "a" });
        // ÷ 00AD ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a'", new string[] { "a" });
        // ÷ 00AD × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­̈a'", new string[] { "a" });
        // ÷ 00AD ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "­a'⁠", new string[] { "a" });
        // ÷ 00AD × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a'⁠", new string[] { "a" });
        // ÷ 00AD ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a,", new string[] { "a" });
        // ÷ 00AD × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a,", new string[] { "a" });
        // ÷ 00AD ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1:", new string[] { "1" });
        // ÷ 00AD × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1:", new string[] { "1" });
        // ÷ 00AD ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1'", new string[] { "1" });
        // ÷ 00AD × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1'", new string[] { "1" });
        // ÷ 00AD ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1,", new string[] { "1" });
        // ÷ 00AD × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1,", new string[] { "1" });
        // ÷ 00AD ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1.⁠", new string[] { "1" });
        // ÷ 00AD × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1.⁠", new string[] { "1" });
        // ÷ 0300 ÷ 0001 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] <START OF HEADING>
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\u0001", new string[] { });
        // ÷ 0300 × 0308 ÷ 0001 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\u0001", new string[] { });
        // ÷ 0300 ÷ 000D ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)>
        // (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\r", new string[] { });
        // ÷ 0300 × 0308 ÷ 000D ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\r", new string[] { });
        // ÷ 0300 ÷ 000A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\n", new string[] { });
        // ÷ 0300 × 0308 ÷ 000A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\n", new string[] { });
        // ÷ 0300 ÷ 000B ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [3.2] <LINE TABULATION>
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\v", new string[] { });
        // ÷ 0300 × 0308 ÷ 000B ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\v", new string[] { });
        // ÷ 0300 ÷ 3031 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT
        // MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀〱", new string[] { "〱" });
        // ÷ 0300 × 0308 ÷ 3031 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈〱", new string[] { "〱" });
        // ÷ 0300 ÷ 0041 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER
        // A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀A", new string[] { "A" });
        // ÷ 0300 × 0308 ÷ 0041 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈A", new string[] { "A" });
        // ÷ 0300 ÷ 003A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀:", new string[] { });
        // ÷ 0300 × 0308 ÷ 003A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈:", new string[] { });
        // ÷ 0300 ÷ 002C ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀,", new string[] { });
        // ÷ 0300 × 0308 ÷ 002C ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈,", new string[] { });
        // ÷ 0300 ÷ 002E ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀.", new string[] { });
        // ÷ 0300 × 0308 ÷ 002E ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈.", new string[] { });
        // ÷ 0300 ÷ 0030 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀0", new string[] { "0" });
        // ÷ 0300 × 0308 ÷ 0030 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈0", new string[] { "0" });
        // ÷ 0300 ÷ 005F ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LOW LINE
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀_", new string[] { });
        // ÷ 0300 × 0308 ÷ 005F ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈_", new string[] { });
        // ÷ 0300 ÷ 1F1E6 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] REGIONAL INDICATOR
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀🇦", new string[] { });
        // ÷ 0300 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈🇦", new string[] { });
        // ÷ 0300 ÷ 05D0 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀א", new string[] { "א" });
        // ÷ 0300 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈א", new string[] { "א" });
        // ÷ 0300 ÷ 0022 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\"", new string[] { });
        // ÷ 0300 × 0308 ÷ 0022 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\"", new string[] { });
        // ÷ 0300 ÷ 0027 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀'", new string[] { });
        // ÷ 0300 × 0308 ÷ 0027 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈'", new string[] { });
        // ÷ 0300 ÷ 231A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀⌚", new string[] { "⌚" });
        // ÷ 0300 × 0308 ÷ 231A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈⌚", new string[] { "⌚" });
        // ÷ 0300 ÷ 0020 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀ ", new string[] { });
        // ÷ 0300 × 0308 ÷ 0020 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈ ", new string[] { });
        // ÷ 0300 × 00AD ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] SOFT HYPHEN
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀­", new string[] { });
        // ÷ 0300 × 0308 × 00AD ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈­", new string[] { });
        // ÷ 0300 × 0300 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̀", new string[] { });
        // ÷ 0300 × 0308 × 0300 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈̀", new string[] { });
        // ÷ 0300 × 200D ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀‍", new string[] { });
        // ÷ 0300 × 0308 × 200D ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈‍", new string[] { });
        // ÷ 0300 ÷ 0061 × 2060 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a⁠", new string[] { "a⁠" });
        // ÷ 0300 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a⁠", new string[] { "a⁠" });
        // ÷ 0300 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a:", new string[] { "a" });
        // ÷ 0300 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a:", new string[] { "a" });
        // ÷ 0300 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a'", new string[] { "a" });
        // ÷ 0300 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a'", new string[] { "a" });
        // ÷ 0300 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LATIN
        // SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a'⁠", new string[] { "a" });
        // ÷ 0300 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a'⁠", new string[] { "a" });
        // ÷ 0300 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a,", new string[] { "a" });
        // ÷ 0300 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a,", new string[] { "a" });
        // ÷ 0300 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1:", new string[] { "1" });
        // ÷ 0300 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1:", new string[] { "1" });
        // ÷ 0300 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1'", new string[] { "1" });
        // ÷ 0300 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1'", new string[] { "1" });
        // ÷ 0300 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1,", new string[] { "1" });
        // ÷ 0300 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1,", new string[] { "1" });
        // ÷ 0300 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) ÷ [999.0] DIGIT
        // ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1.⁠", new string[] { "1" });
        // ÷ 0300 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] COMBINING GRAVE ACCENT (Extend_FE) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1.⁠", new string[] { "1" });
        // ÷ 200D ÷ 0001 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍\u0001", new string[] { });
        // ÷ 200D × 0308 ÷ 0001 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\u0001", new string[] { });
        // ÷ 200D ÷ 000D ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍\r", new string[] { });
        // ÷ 200D × 0308 ÷ 000D ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\r", new string[] { });
        // ÷ 200D ÷ 000A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍\n", new string[] { });
        // ÷ 200D × 0308 ÷ 000A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\n", new string[] { });
        // ÷ 200D ÷ 000B ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍\v", new string[] { });
        // ÷ 200D × 0308 ÷ 000B ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\v", new string[] { });
        // ÷ 200D ÷ 3031 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍〱", new string[] { "〱" });
        // ÷ 200D × 0308 ÷ 3031 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈〱", new string[] { "〱" });
        // ÷ 200D ÷ 0041 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍A", new string[] { "A" });
        // ÷ 200D × 0308 ÷ 0041 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈A", new string[] { "A" });
        // ÷ 200D ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍:", new string[] { });
        // ÷ 200D × 0308 ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈:", new string[] { });
        // ÷ 200D ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍,", new string[] { });
        // ÷ 200D × 0308 ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈,", new string[] { });
        // ÷ 200D ÷ 002E ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍.", new string[] { });
        // ÷ 200D × 0308 ÷ 002E ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈.", new string[] { });
        // ÷ 200D ÷ 0030 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍0", new string[] { "0" });
        // ÷ 200D × 0308 ÷ 0030 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈0", new string[] { "0" });
        // ÷ 200D ÷ 005F ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍_", new string[] { });
        // ÷ 200D × 0308 ÷ 005F ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈_", new string[] { });
        // ÷ 200D ÷ 1F1E6 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍🇦", new string[] { });
        // ÷ 200D × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈🇦", new string[] { });
        // ÷ 200D ÷ 05D0 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍א", new string[] { "א" });
        // ÷ 200D × 0308 ÷ 05D0 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈א", new string[] { "א" });
        // ÷ 200D ÷ 0022 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍\"", new string[] { });
        // ÷ 200D × 0308 ÷ 0022 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\"", new string[] { });
        // ÷ 200D ÷ 0027 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍'", new string[] { });
        // ÷ 200D × 0308 ÷ 0027 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈'", new string[] { });
        // ÷ 200D × 231A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [3.3] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍⌚", new string[] { "‍⌚" });
        // ÷ 200D × 0308 ÷ 231A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈⌚", new string[] { "⌚" });
        // ÷ 200D ÷ 0020 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍ ", new string[] { });
        // ÷ 200D × 0308 ÷ 0020 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈ ", new string[] { });
        // ÷ 200D × 00AD ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍­", new string[] { });
        // ÷ 200D × 0308 × 00AD ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈­", new string[] { });
        // ÷ 200D × 0300 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̀", new string[] { });
        // ÷ 200D × 0308 × 0300 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈̀", new string[] { });
        // ÷ 200D × 200D ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍‍", new string[] { });
        // ÷ 200D × 0308 × 200D ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈‍", new string[] { });
        // ÷ 200D ÷ 0061 × 2060 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a⁠", new string[] { "a⁠" });
        // ÷ 200D × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a⁠", new string[] { "a⁠" });
        // ÷ 200D ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a:", new string[] { "a" });
        // ÷ 200D × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a:", new string[] { "a" });
        // ÷ 200D ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a'", new string[] { "a" });
        // ÷ 200D × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a'", new string[] { "a" });
        // ÷ 200D ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍a'⁠", new string[] { "a" });
        // ÷ 200D × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a'⁠", new string[] { "a" });
        // ÷ 200D ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a,", new string[] { "a" });
        // ÷ 200D × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a,", new string[] { "a" });
        // ÷ 200D ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1:", new string[] { "1" });
        // ÷ 200D × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1:", new string[] { "1" });
        // ÷ 200D ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1'", new string[] { "1" });
        // ÷ 200D × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1'", new string[] { "1" });
        // ÷ 200D ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1,", new string[] { "1" });
        // ÷ 200D × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1,", new string[] { "1" });
        // ÷ 200D ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1.⁠", new string[] { "1" });
        // ÷ 200D × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1.⁠", new string[] { "1" });
        // ÷ 0061 × 2060 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\u0001", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\u0001", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\r", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\r", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\n", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\n", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\v", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\v", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠〱", new string[] { "a⁠", "〱" });
        // ÷ 0061 × 2060 × 0308 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈〱", new string[] { "a⁠̈", "〱" });
        // ÷ 0061 × 2060 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠A", new string[] { "a⁠A" });
        // ÷ 0061 × 2060 × 0308 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈A", new string[] { "a⁠̈A" });
        // ÷ 0061 × 2060 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠:", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈:", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠,", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈,", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠.", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈.", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 × 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠0", new string[] { "a⁠0" });
        // ÷ 0061 × 2060 × 0308 × 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈0", new string[] { "a⁠̈0" });
        // ÷ 0061 × 2060 × 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠_", new string[] { "a⁠_" });
        // ÷ 0061 × 2060 × 0308 × 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈_", new string[] { "a⁠̈_" });
        // ÷ 0061 × 2060 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠🇦", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈🇦", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [5.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠א", new string[] { "a⁠א" });
        // ÷ 0061 × 2060 × 0308 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈א", new string[] { "a⁠̈א" });
        // ÷ 0061 × 2060 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\"", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\"", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠'", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈'", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠⌚", new string[] { "a⁠", "⌚" });
        // ÷ 0061 × 2060 × 0308 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈⌚", new string[] { "a⁠̈", "⌚" });
        // ÷ 0061 × 2060 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠ ", new string[] { "a⁠" });
        // ÷ 0061 × 2060 × 0308 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈ ", new string[] { "a⁠̈" });
        // ÷ 0061 × 2060 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠­", new string[] { "a⁠­" });
        // ÷ 0061 × 2060 × 0308 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈­", new string[] { "a⁠̈­" });
        // ÷ 0061 × 2060 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̀", new string[] { "a⁠̀" });
        // ÷ 0061 × 2060 × 0308 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈̀", new string[] { "a⁠̈̀" });
        // ÷ 0061 × 2060 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠‍", new string[] { "a⁠‍" });
        // ÷ 0061 × 2060 × 0308 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈‍", new string[] { "a⁠̈‍" });
        // ÷ 0061 × 2060 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a⁠", new string[] { "a⁠a⁠" });
        // ÷ 0061 × 2060 × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a⁠", new string[] { "a⁠̈a⁠" });
        // ÷ 0061 × 2060 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a:", new string[] { "a⁠a" });
        // ÷ 0061 × 2060 × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a:", new string[] { "a⁠̈a" });
        // ÷ 0061 × 2060 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a'", new string[] { "a⁠a" });
        // ÷ 0061 × 2060 × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a'", new string[] { "a⁠̈a" });
        // ÷ 0061 × 2060 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a'⁠", new string[] { "a⁠a" });
        // ÷ 0061 × 2060 × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a'⁠", new string[] { "a⁠̈a" });
        // ÷ 0061 × 2060 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a,", new string[] { "a⁠a" });
        // ÷ 0061 × 2060 × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a,", new string[] { "a⁠̈a" });
        // ÷ 0061 × 2060 × 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1:", new string[] { "a⁠1" });
        // ÷ 0061 × 2060 × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1:", new string[] { "a⁠̈1" });
        // ÷ 0061 × 2060 × 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1'", new string[] { "a⁠1" });
        // ÷ 0061 × 2060 × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1'", new string[] { "a⁠̈1" });
        // ÷ 0061 × 2060 × 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER
        // (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1,", new string[] { "a⁠1" });
        // ÷ 0061 × 2060 × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1,", new string[] { "a⁠̈1" });
        // ÷ 0061 × 2060 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1.⁠", new string[] { "a⁠1" });
        // ÷ 0061 × 2060 × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1.⁠", new string[] { "a⁠̈1" });
        // ÷ 0061 ÷ 003A ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\r", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\r", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\n", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\n", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\v", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\v", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:〱", new string[] { "a", "〱" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈〱", new string[] { "a", "〱" });
        // ÷ 0061 × 003A × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON (MidLetter) ×
        // [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:A", new string[] { "a:A" });
        // ÷ 0061 × 003A × 0308 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN CAPITAL LETTER A (ALetter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈A", new string[] { "a:̈A" });
        // ÷ 0061 ÷ 003A ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a::", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈:", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:,", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈,", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:.", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈.", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 003A ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:_", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈_", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:🇦", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈🇦", new string[] { "a" });
        // ÷ 0061 × 003A × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON (MidLetter) ×
        // [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:א", new string[] { "a:א" });
        // ÷ 0061 × 003A × 0308 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈א", new string[] { "a:̈א" });
        // ÷ 0061 ÷ 003A ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\"", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\"", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:'", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈'", new string[] { "a" });
        // ÷ 0061 ÷ 003A ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 003A ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a: ", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈ ", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:­", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈­", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̀", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈̀", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter)
        // × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:‍", new string[] { "a" });
        // ÷ 0061 ÷ 003A × 0308 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈‍", new string[] { "a" });
        // ÷ 0061 × 003A × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a⁠", new string[] { "a:a⁠" });
        // ÷ 0061 × 003A × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a⁠", new string[] { "a:̈a⁠" });
        // ÷ 0061 × 003A × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a:", new string[] { "a:a" });
        // ÷ 0061 × 003A × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a:", new string[] { "a:̈a" });
        // ÷ 0061 × 003A × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:a'", new string[] { "a:a" });
        // ÷ 0061 × 003A × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a'", new string[] { "a:̈a" });
        // ÷ 0061 × 003A × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a'⁠", new string[] { "a:a" });
        // ÷ 0061 × 003A × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a'⁠", new string[] { "a:̈a" });
        // ÷ 0061 × 003A × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a,", new string[] { "a:a" });
        // ÷ 0061 × 003A × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a,", new string[] { "a:̈a" });
        // ÷ 0061 ÷ 003A ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 003A × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COLON (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\r", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\r", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\n", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\n", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\v", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\v", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'〱", new string[] { "a", "〱" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈〱", new string[] { "a", "〱" });
        // ÷ 0061 × 0027 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'A", new string[] { "a'A" });
        // ÷ 0061 × 0027 × 0308 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈A", new string[] { "a'̈A" });
        // ÷ 0061 ÷ 0027 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a':", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈:", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a',", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈,", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'.", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈.", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 0027 ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'_", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈_", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'🇦", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL
        // INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈🇦", new string[] { "a" });
        // ÷ 0061 × 0027 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'א", new string[] { "a'א" });
        // ÷ 0061 × 0027 × 0308 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈א", new string[] { "a'̈א" });
        // ÷ 0061 ÷ 0027 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\"", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\"", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a''", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈'", new string[] { "a" });
        // ÷ 0061 ÷ 0027 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 0027 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a' ", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈ ", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'­", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈­", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̀", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈̀", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'‍", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 0308 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈‍", new string[] { "a" });
        // ÷ 0061 × 0027 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a⁠", new string[] { "a'a⁠" });
        // ÷ 0061 × 0027 × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER
        // A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a⁠", new string[] { "a'̈a⁠" });
        // ÷ 0061 × 0027 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a:", new string[] { "a'a" });
        // ÷ 0061 × 0027 × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a:", new string[] { "a'̈a" });
        // ÷ 0061 × 0027 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'a'", new string[] { "a'a" });
        // ÷ 0061 × 0027 × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a'", new string[] { "a'̈a" });
        // ÷ 0061 × 0027 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a'⁠", new string[] { "a'a" });
        // ÷ 0061 × 0027 × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a'⁠", new string[] { "a'̈a" });
        // ÷ 0061 × 0027 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a,", new string[] { "a'a" });
        // ÷ 0061 × 0027 × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [7.0] LATIN SMALL LETTER
        // A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a,", new string[] { "a'̈a" });
        // ÷ 0061 ÷ 0027 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\r", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\r", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\n", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\n", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\v", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\v", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠〱", new string[] { "a", "〱" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈〱", new string[] { "a", "〱" });
        // ÷ 0061 × 0027 × 2060 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠A", new string[] { "a'⁠A" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈A", new string[] { "a'⁠̈A" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠:", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈:", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠,", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈,", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠.", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈.", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠_", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈_", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠🇦", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈🇦", new string[] { "a" });
        // ÷ 0061 × 0027 × 2060 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠א", new string[] { "a'⁠א" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈א", new string[] { "a'⁠̈א" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\"", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\"", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠'", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈'", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠ ", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈ ", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠­", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈­", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̀", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈̀", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠‍", new string[] { "a" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈‍", new string[] { "a" });
        // ÷ 0061 × 0027 × 2060 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a⁠", new string[] { "a'⁠a⁠" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a⁠", new string[] { "a'⁠̈a⁠" });
        // ÷ 0061 × 0027 × 2060 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a:", new string[] { "a'⁠a" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a:", new string[] { "a'⁠̈a" });
        // ÷ 0061 × 0027 × 2060 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a'", new string[] { "a'⁠a" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a'", new string[] { "a'⁠̈a" });
        // ÷ 0061 × 0027 × 2060 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a'⁠", new string[] { "a'⁠a" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter)
        // × [6.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a'⁠", new string[] { "a'⁠̈a" });
        // ÷ 0061 × 0027 × 2060 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [6.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [7.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a,", new string[] { "a'⁠a" });
        // ÷ 0061 × 0027 × 2060 × 0308 × 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [6.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a,", new string[] { "a'⁠̈a" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 0027 × 2060 × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0001 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\u0001", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\r", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 000D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\r", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\n", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 000A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\n", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\v", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 000B ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\v", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,〱", new string[] { "a", "〱" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 3031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈〱", new string[] { "a", "〱" });
        // ÷ 0061 ÷ 002C ÷ 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,A", new string[] { "a", "A" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0041 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a,̈A", new string[] { "a", "A" });
        // ÷ 0061 ÷ 002C ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,:", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈:", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,,", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈,", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,.", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 002E ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈.", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0030 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈0", new string[] { "a", "0" });
        // ÷ 0061 ÷ 002C ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,_", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 005F ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈_", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,🇦", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈🇦", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,א", new string[] { "a", "א" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 05D0 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈א", new string[] { "a", "א" });
        // ÷ 0061 ÷ 002C ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\"", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0022 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\"", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,'", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈'", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 231A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈⌚", new string[] { "a", "⌚" });
        // ÷ 0061 ÷ 002C ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a, ", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0020 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈ ", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,­", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 × 00AD ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈­", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̀", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 × 0300 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a,̈̀", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,‍", new string[] { "a" });
        // ÷ 0061 ÷ 002C × 0308 × 200D ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈‍", new string[] { "a" });
        // ÷ 0061 ÷ 002C ÷ 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a⁠", new string[] { "a", "a⁠" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a⁠", new string[] { "a", "a⁠" });
        // ÷ 0061 ÷ 002C ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a:", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a:", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a'", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a'", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a'⁠", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a'⁠", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a,", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a,", new string[] { "a", "a" });
        // ÷ 0061 ÷ 002C ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1:", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1'", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1,", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1.⁠", new string[] { "a", "1" });
        // ÷ 0061 ÷ 002C × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COMMA (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric)
        // ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1.⁠", new string[] { "a", "1" });
        // ÷ 0031 ÷ 003A ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [3.2]
        // <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\r", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\r", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [3.2]
        // <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\n", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\n", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [3.2]
        // <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\v", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\v", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 003A ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 003A ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1::", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈:", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:,", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈,", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:.", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈.", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:0", new string[] { "1", "0" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈0", new string[] { "1", "0" });
        // ÷ 0031 ÷ 003A ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:_", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈_", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:🇦", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1:̈🇦", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 003A ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\"", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\"", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:'", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈'", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 003A ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1: ", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈ ", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) × [4.0]
        // SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:­", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈­", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) × [4.0]
        // COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̀", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈̀", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) × [4.0]
        // ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:‍", new string[] { "1" });
        // ÷ 0031 ÷ 003A × 0308 × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈‍", new string[] { "1" });
        // ÷ 0031 ÷ 003A ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 003A ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a,", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter)
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a,", new string[] { "1", "a" });
        // ÷ 0031 ÷ 003A ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1:", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1:", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1'", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1'", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1,", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1,", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1.⁠", new string[] { "1", "1" });
        // ÷ 0031 ÷ 003A × 0308 ÷ 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0]
        // FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1.⁠", new string[] { "1", "1" });
        // ÷ 0031 ÷ 0027 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\r", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\r", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\n", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\n", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\v", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\v", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 0027 ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 0027 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1':", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈:", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1',", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈,", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'.", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈.", new string[] { "1" });
        // ÷ 0031 × 0027 × 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE (Single_Quote) ×
        // [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'0", new string[] { "1'0" });
        // ÷ 0031 × 0027 × 0308 × 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈0", new string[] { "1'̈0" });
        // ÷ 0031 ÷ 0027 ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'_", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈_", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'🇦", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈🇦", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 0027 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\"", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\"", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1''", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈'", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 0027 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1' ", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈ ", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'­", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈­", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̀", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈̀", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'‍", new string[] { "1" });
        // ÷ 0031 ÷ 0027 × 0308 × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈‍", new string[] { "1" });
        // ÷ 0031 ÷ 0027 ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 0027 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ×
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'a,", new string[] { "1", "a" });
        // ÷ 0031 ÷ 0027 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a,", new string[] { "1", "a" });
        // ÷ 0031 × 0027 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1:", new string[] { "1'1" });
        // ÷ 0031 × 0027 × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1:", new string[] { "1'̈1" });
        // ÷ 0031 × 0027 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1'", new string[] { "1'1" });
        // ÷ 0031 × 0027 × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1'", new string[] { "1'̈1" });
        // ÷ 0031 × 0027 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1,", new string[] { "1'1" });
        // ÷ 0031 × 0027 × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1,", new string[] { "1'̈1" });
        // ÷ 0031 × 0027 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] APOSTROPHE
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1.⁠", new string[] { "1'1" });
        // ÷ 0031 × 0027 × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0]
        // APOSTROPHE (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1.⁠", new string[] { "1'̈1" });
        // ÷ 0031 ÷ 002C ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [3.2]
        // <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\r", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\r", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [3.2] <LINE
        // FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\n", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\n", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [3.2] <LINE
        // TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\v", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\v", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 002C ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 002C ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,:", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈:", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,,", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈,", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,.", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈.", new string[] { "1" });
        // ÷ 0031 × 002C × 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum) × [11.0] DIGIT
        // ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,0", new string[] { "1,0" });
        // ÷ 0031 × 002C × 0308 × 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈0", new string[] { "1,̈0" });
        // ÷ 0031 ÷ 002C ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LOW
        // LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,_", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈_", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,🇦", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "1,̈🇦", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 002C ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\"", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\"", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,'", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈'", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 002C ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1, ", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈ ", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) × [4.0] SOFT
        // HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,­", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈­", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) × [4.0]
        // COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̀", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈̀", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) × [4.0] ZERO
        // WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,‍", new string[] { "1" });
        // ÷ 0031 ÷ 002C × 0308 × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ×
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈‍", new string[] { "1" });
        // ÷ 0031 ÷ 002C ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 002C ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum)
        // ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a,", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002C × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a,", new string[] { "1", "a" });
        // ÷ 0031 × 002C × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum) ×
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1:", new string[] { "1,1" });
        // ÷ 0031 × 002C × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1:", new string[] { "1,̈1" });
        // ÷ 0031 × 002C × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum) ×
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1'", new string[] { "1,1" });
        // ÷ 0031 × 002C × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1'", new string[] { "1,̈1" });
        // ÷ 0031 × 002C × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum) ×
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1,", new string[] { "1,1" });
        // ÷ 0031 × 002C × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum)
        // × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1,", new string[] { "1,̈1" });
        // ÷ 0031 × 002C × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA (MidNum)
        // × [11.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1.⁠", new string[] { "1,1" });
        // ÷ 0031 × 002C × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] COMMA
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1.⁠", new string[] { "1,̈1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\u0001", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\r", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 000D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2]
        // <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\r", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\n", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 000A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2]
        // <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\n", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\v", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 000B ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2]
        // <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\v", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 3031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈〱", new string[] { "1", "〱" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0041 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈A", new string[] { "1", "A" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠:", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈:", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠,", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈,", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠.", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 002E ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈.", new string[] { "1" });
        // ÷ 0031 × 002E × 2060 × 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) × [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠0", new string[] { "1.⁠0" });
        // ÷ 0031 × 002E × 2060 × 0308 × 0030 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0]
        // DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈0", new string[] { "1.⁠̈0" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠_", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 005F ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈_", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠🇦", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 1F1E6 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈🇦", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 05D0 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈א", new string[] { "1", "א" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\"", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0022 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\"", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠'", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈'", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 231A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈⌚", new string[] { "1", "⌚" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠ ", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0]
        // SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈ ", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠­", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 × 00AD ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0]
        // SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈­", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̀", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 × 0300 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0]
        // COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈̀", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // × [4.0] WORD JOINER (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠‍", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 × 200D ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0]
        // ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈‍", new string[] { "1" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0]
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0061 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a⁠", new string[] { "1", "a⁠" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0061 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a:", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0061 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a'", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0061 ÷ 0027 × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0]
        // FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a'⁠", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a,", new string[] { "1", "a" });
        // ÷ 0031 ÷ 002E × 2060 × 0308 ÷ 0061 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a,", new string[] { "1", "a" });
        // ÷ 0031 × 002E × 2060 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1:", new string[] { "1.⁠1" });
        // ÷ 0031 × 002E × 2060 × 0308 × 0031 ÷ 003A ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1:", new string[] { "1.⁠̈1" });
        // ÷ 0031 × 002E × 2060 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1'", new string[] { "1.⁠1" });
        // ÷ 0031 × 002E × 2060 × 0308 × 0031 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1'", new string[] { "1.⁠̈1" });
        // ÷ 0031 × 002E × 2060 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL STOP
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1,", new string[] { "1.⁠1" });
        // ÷ 0031 × 002E × 2060 × 0308 × 0031 ÷ 002C ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ×
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1,", new string[] { "1.⁠̈1" });
        // ÷ 0031 × 002E × 2060 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] FULL
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1.⁠", new string[] { "1.⁠1" });
        // ÷ 0031 × 002E × 2060 × 0308 × 0031 ÷ 002E × 2060 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [12.0]
        // FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE)
        // × [11.0] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE)
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1.⁠", new string[] { "1.⁠̈1" });
        // ÷ 000D × 000A ÷ 0061 ÷ 000A ÷ 0308 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) × [3.0] <LINE
        // FEED (LF)> (LF) ÷ [3.1] LATIN SMALL LETTER A (ALetter) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [3.1]
        // COMBINING DIAERESIS (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r\na\n̈", new string[] { "a" });
        // ÷ 0061 × 0308 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] COMBINING DIAERESIS
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ä", new string[] { "ä" });
        // ÷ 0020 × 200D ÷ 0646 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷
        // [999.0] ARABIC LETTER NOON (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ‍ن", new string[] { "ن" });
        // ÷ 0646 × 200D ÷ 0020 ÷  #  ÷ [0.2] ARABIC LETTER NOON (ALetter) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ن‍ ", new string[] { "ن‍" });
        // ÷ 0041 × 0041 × 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [5.0] LATIN CAPITAL
        // LETTER A (ALetter) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "AAA", new string[] { "AAA" });
        // ÷ 0041 × 003A × 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [6.0] COLON (MidLetter)
        // × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A:A", new string[] { "A:A" });
        // ÷ 0041 ÷ 003A ÷ 003A ÷ 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A::A", new string[] { "A", "A" });
        // ÷ 05D0 × 0027 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [7.1] APOSTROPHE
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א'", new string[] { "א'" });
        // ÷ 05D0 × 0022 × 05D0 ÷  #  ÷ [0.2] HEBREW LETTER ALEF (Hebrew_Letter) × [7.2] QUOTATION MARK
        // (Double_Quote) × [7.3] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\"א", new string[] { "א\"א" });
        // ÷ 0041 × 0030 × 0030 × 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [9.0] DIGIT ZERO
        // (Numeric) × [8.0] DIGIT ZERO (Numeric) × [10.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A00A", new string[] { "A00A" });
        // ÷ 0030 × 002C × 0030 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [12.0] COMMA (MidNum) × [11.0]
        // DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0,0", new string[] { "0,0" });
        // ÷ 0030 ÷ 002C ÷ 002C ÷ 0030 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0,,0", new string[] { "0", "0" });
        // ÷ 3031 × 3031 ÷  #  ÷ [0.2] VERTICAL KANA REPEAT MARK (Katakana) × [13.0] VERTICAL KANA
        // REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱〱", new string[] { "〱〱" });
        // ÷ 0041 × 005F × 0030 × 005F × 3031 × 005F ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ZERO (Numeric) × [13.1] LOW LINE (ExtendNumLet)
        // × [13.2] VERTICAL KANA REPEAT MARK (Katakana) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A_0_〱_", new string[] { "A_0_〱_" });
        // ÷ 0041 × 005F × 005F × 0041 ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN CAPITAL LETTER A (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "A__A", new string[] { "A__A" });
        // ÷ 1F1E6 × 1F1E7 ÷ 1F1E8 ÷ 0062 ÷  #  ÷ [0.2] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [15.0]
        // REGIONAL INDICATOR SYMBOL LETTER B (RI) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER C (RI) ÷
        // [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦🇧🇨b", new string[] { "🇦🇧", "b" });
        // ÷ 0061 ÷ 1F1E6 × 1F1E7 ÷ 1F1E8 ÷ 0062 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0]
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) × [16.0] REGIONAL INDICATOR SYMBOL LETTER B (RI) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER C (RI) ÷ [999.0] LATIN SMALL LETTER B (ALetter) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "a🇦🇧🇨b", new string[] { "a", "🇦🇧", "b" });
        // ÷ 0061 ÷ 1F1E6 × 1F1E7 × 200D ÷ 1F1E8 ÷ 0062 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [16.0] REGIONAL INDICATOR SYMBOL LETTER B
        // (RI) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER C (RI) ÷
        // [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a🇦🇧‍🇨b", new string[] { "a", "🇦🇧‍", "b" });
        // ÷ 0061 ÷ 1F1E6 × 200D × 1F1E7 ÷ 1F1E8 ÷ 0062 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) × [16.0]
        // REGIONAL INDICATOR SYMBOL LETTER B (RI) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER C (RI) ÷
        // [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a🇦‍🇧🇨b", new string[] { "a", "🇦‍🇧", "b" });
        // ÷ 0061 ÷ 1F1E6 × 1F1E7 ÷ 1F1E8 × 1F1E9 ÷ 0062 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) × [16.0] REGIONAL INDICATOR SYMBOL LETTER B
        // (RI) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER C (RI) × [16.0] REGIONAL INDICATOR SYMBOL
        // LETTER D (RI) ÷ [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a🇦🇧🇨🇩b", new string[] { "a", "🇦🇧", "🇨🇩", "b" });
        // ÷ 1F476 × 1F3FF ÷ 1F476 ÷  #  ÷ [0.2] BABY (ExtPict) × [4.0] EMOJI MODIFIER FITZPATRICK
        // TYPE-6 (Extend_FE) ÷ [999.0] BABY (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "👶🏿👶", new string[] { "👶🏿", "👶" });
        // ÷ 1F6D1 × 200D × 1F6D1 ÷  #  ÷ [0.2] OCTAGONAL SIGN (ExtPict) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) × [3.3] OCTAGONAL SIGN (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🛑‍🛑", new string[] { "🛑‍🛑" });
        // ÷ 0061 × 200D × 1F6D1 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) × [3.3] OCTAGONAL SIGN (ExtPict) ÷ [0.3]
        // Skipping this test because it conflicts with TR#51 v11.0 rules.
        // ÷ 2701 × 200D × 2701 ÷  #  ÷ [0.2] UPPER BLADE SCISSORS (Other) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) × [3.3] UPPER BLADE SCISSORS (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "✁‍✁", new string[] { "✁‍✁" });
        // ÷ 0061 × 200D × 2701 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0] ZERO WIDTH JOINER
        // (ZWJ_FE) × [3.3] UPPER BLADE SCISSORS (Other) ÷ [0.3]
        // Skipping this test because it conflicts with TR#51 v11.0 rules.
        // ÷ 1F476 × 1F3FF × 0308 × 200D × 1F476 × 1F3FF ÷  #  ÷ [0.2] BABY (ExtPict) × [4.0] EMOJI
        // MODIFIER FITZPATRICK TYPE-6 (Extend_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO
        // WIDTH JOINER (ZWJ_FE) × [3.3] BABY (ExtPict) × [4.0] EMOJI MODIFIER FITZPATRICK TYPE-6
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "👶🏿̈‍👶🏿", new string[] { "👶🏿̈‍👶🏿" });
        // ÷ 1F6D1 × 1F3FF ÷  #  ÷ [0.2] OCTAGONAL SIGN (ExtPict) × [4.0] EMOJI MODIFIER FITZPATRICK
        // TYPE-6 (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🛑🏿", new string[] { "🛑🏿" });
        // ÷ 200D × 1F6D1 × 1F3FF ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [3.3] OCTAGONAL SIGN
        // (ExtPict) × [4.0] EMOJI MODIFIER FITZPATRICK TYPE-6 (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍🛑🏿", new string[] { "‍🛑🏿" });
        // ÷ 200D × 1F6D1 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [3.3] OCTAGONAL SIGN (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍🛑", new string[] { "‍🛑" });
        // ÷ 200D × 1F6D1 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [3.3] OCTAGONAL SIGN (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍🛑", new string[] { "‍🛑" });
        // ÷ 1F6D1 ÷ 1F6D1 ÷  #  ÷ [0.2] OCTAGONAL SIGN (ExtPict) ÷ [999.0] OCTAGONAL SIGN (ExtPict) ÷
        // [0.3]
        AssertAnalyzesTo(analyzer, "🛑🛑", new string[] { "🛑", "🛑" });
        // ÷ 0061 × 0308 × 200D × 0308 × 0062 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) × [4.0]
        // COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) × [4.0] COMBINING
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ä‍̈b", new string[] { "ä‍̈b" });
        // ÷ 0061 ÷ 0020 × 0020 ÷ 0062 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] SPACE
        // (WSegSpace) × [3.4] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a  b", new string[] { "a", "b" });
        // ÷ 0031 ÷ 003A ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1::1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 003A ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1::1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 003A ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a::1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 003A ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1::a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 003A ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1::a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 003A ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a::a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 003A ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:.1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 003A ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:.1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 003A ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:.1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 003A ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:.a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 003A ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:.a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 003A ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:.a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 003A ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:,1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 003A ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:,1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 003A ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:,1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 003A ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:,a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 003A ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:,a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 003A ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0]
        // COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:,a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 002E ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.:1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 002E ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.:1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 002E ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.:1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 002E ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.:a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 002E ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.:a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 002E ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.:a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 002E ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1..1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 002E ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] FULL
        // STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1..1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 002E ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a..1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 002E ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1..a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 002E ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] FULL
        // STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1..a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 002E ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a..a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 002E ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.,1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 002E ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.,1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 002E ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.,1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 002E ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet)
        // ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.,a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 002E ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.,a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 002E ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.,a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 002C ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,:1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 002C ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,:1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 002C ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,:1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 002C ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,:a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 002C ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,:a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 002C ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,:a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 002C ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,.1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 002C ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,.1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 002C ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,.1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 002C ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,.a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 002C ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,.a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 002C ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,.a", new string[] { "1_a", "a" });
        // ÷ 0031 ÷ 002C ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,,1", new string[] { "1", "1" });
        // ÷ 0031 × 005F × 0031 ÷ 002C ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] COMMA (MidNum)
        // ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,,1", new string[] { "1_1", "1" });
        // ÷ 0031 × 005F × 0061 ÷ 002C ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,,1", new string[] { "1_a", "1" });
        // ÷ 0031 ÷ 002C ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,,a", new string[] { "1", "a" });
        // ÷ 0031 × 005F × 0031 ÷ 002C ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [999.0] COMMA (MidNum)
        // ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,,a", new string[] { "1_1", "a" });
        // ÷ 0031 × 005F × 0061 ÷ 002C ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] DIGIT ONE (Numeric) × [13.1] LOW LINE
        // (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0]
        // COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,,a", new string[] { "1_a", "a" });
        // ÷ 0061 ÷ 003A ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a::1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 003A ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1::1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 003A ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a::1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 003A ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a::a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 003A ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1::a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 003A ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a::a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 003A ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:.1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 003A ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:.1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 003A ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:.1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 003A ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:.a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 003A ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:.a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 003A ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:.a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 003A ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:,1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 003A ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:,1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 003A ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:,1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 003A ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:,a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 003A ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:,a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 003A ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:,a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 002E ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.:1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 002E ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.:1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 002E ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.:1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 002E ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.:a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 002E ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.:a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 002E ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.:a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 002E ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a..1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 002E ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1..1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 002E ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a..1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 002E ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a..a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 002E ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1..a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 002E ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a..a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 002E ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.,1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 002E ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.,1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 002E ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.,1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 002E ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.,a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 002E ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.,a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 002E ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] FULL STOP
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.,a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 002C ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,:1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 002C ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,:1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 002C ÷ 003A ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,:1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 002C ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,:a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 002C ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,:a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 002C ÷ 003A ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,:a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 002C ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,.1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 002C ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,.1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 002C ÷ 002E ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,.1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 002C ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,.a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 002C ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,.a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 002C ÷ 002E ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,.a", new string[] { "a_a", "a" });
        // ÷ 0061 ÷ 002C ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,,1", new string[] { "a", "1" });
        // ÷ 0061 × 005F × 0031 ÷ 002C ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,,1", new string[] { "a_1", "1" });
        // ÷ 0061 × 005F × 0061 ÷ 002C ÷ 002C ÷ 0031 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,,1", new string[] { "a_a", "1" });
        // ÷ 0061 ÷ 002C ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,,a", new string[] { "a", "a" });
        // ÷ 0061 × 005F × 0031 ÷ 002C ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,,a", new string[] { "a_1", "a" });
        // ÷ 0061 × 005F × 0061 ÷ 002C ÷ 002C ÷ 0061 ÷  #  ÷ [0.2] LATIN SMALL LETTER A (ALetter) ×
        // [13.1] LOW LINE (ExtendNumLet) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,,a", new string[] { "a_a", "a" });
    }
}