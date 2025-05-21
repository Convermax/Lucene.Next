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
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\r", new string[] { });
        // ÷ 0001 ÷ 000A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001A", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈A", new string[] { "A" });
        // ÷ 0001 ÷ 003A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈:", new string[] { });
        // ÷ 0001 ÷ 002C ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈,", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈.", new string[] { });
        // ÷ 0001 ÷ 0030 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00010", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈0", new string[] { "0" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001א", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈א", new string[] { "א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈'", new string[] { });
        // ÷ 0001 ÷ 231A ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈⌚", new string[] { "⌚" });
        // ÷ 0001 ÷ 0020 ÷  #  ÷ [0.2] <START OF HEADING> (Other) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001 ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈ ", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a:", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001a,", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011:", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011'", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011,", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u00011.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\u0001̈1.⁠", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\r", new string[] { });
        // ÷ 000D × 000A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) × [3.0] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\rA", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈A", new string[] { "A" });
        // ÷ 000D ÷ 003A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈:", new string[] { });
        // ÷ 000D ÷ 002C ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈,", new string[] { });
        // ÷ 000D ÷ 002E ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈.", new string[] { });
        // ÷ 000D ÷ 0030 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈0", new string[] { "0" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\rא", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈א", new string[] { "א" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈'", new string[] { });
        // ÷ 000D ÷ 231A ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈⌚", new string[] { "⌚" });
        // ÷ 000D ÷ 0020 ÷  #  ÷ [0.2] <CARRIAGE RETURN (CR)> (CR) ÷ [3.1] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈ ", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra:", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\ra'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ra,", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1:", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1'", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1,", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r1.⁠", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r̈1.⁠", new string[] { "1" });
        // ÷ 000A ÷ 0001 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\u0001", new string[] { });
        // ÷ 000A ÷ 000D ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\r", new string[] { });
        // ÷ 000A ÷ 000A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\n", new string[] { });
        // ÷ 000A ÷ 000B ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈〱", new string[] { "〱" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\nA", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈A", new string[] { "A" });
        // ÷ 000A ÷ 003A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈:", new string[] { });
        // ÷ 000A ÷ 002C ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈,", new string[] { });
        // ÷ 000A ÷ 002E ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈.", new string[] { });
        // ÷ 000A ÷ 0030 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈0", new string[] { "0" });
        // ÷ 000A ÷ 005F ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈_", new string[] { });
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈🇦", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\nא", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈א", new string[] { "א" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\n\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈\"", new string[] { });
        // ÷ 000A ÷ 0027 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈'", new string[] { });
        // ÷ 000A ÷ 231A ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈⌚", new string[] { "⌚" });
        // ÷ 000A ÷ 0020 ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈ ", new string[] { });
        // ÷ 000A ÷ 00AD ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈­", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\ǹ", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈̀", new string[] { });
        // ÷ 000A ÷ 200D ÷  #  ÷ [0.2] <LINE FEED (LF)> (LF) ÷ [3.1] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na⁠", new string[] { "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a'", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\na,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1:", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1'", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1,", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1,", new string[] { "1" });
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\n̈1.⁠", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\r", new string[] { });
        // ÷ 000B ÷ 000A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\vA", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈A", new string[] { "A" });
        // ÷ 000B ÷ 003A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈:", new string[] { });
        // ÷ 000B ÷ 002C ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈,", new string[] { });
        // ÷ 000B ÷ 002E ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈.", new string[] { });
        // ÷ 000B ÷ 0030 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈0", new string[] { "0" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\vא", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈א", new string[] { "א" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈'", new string[] { });
        // ÷ 000B ÷ 231A ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈⌚", new string[] { "⌚" });
        // ÷ 000B ÷ 0020 ÷  #  ÷ [0.2] <LINE TABULATION> (Newline) ÷ [3.1] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈ ", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va:", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\va'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\va,", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1:", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1'", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1,", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v1.⁠", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\v̈1.⁠", new string[] { "1" });
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\u0001", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\u0001", new string[] { "〱̈" });
        // (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\r", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\r", new string[] { "〱̈" });
        // (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\n", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\n", new string[] { "〱̈" });
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\v", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\v", new string[] { "〱̈" });
        // REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱〱", new string[] { "〱〱" });
        // DIAERESIS (Extend_FE) × [13.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈〱", new string[] { "〱̈〱" });
        // LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱A", new string[] { "〱", "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈A", new string[] { "〱̈", "A" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱:", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈:", new string[] { "〱̈" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱,", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈,", new string[] { "〱̈" });
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱.", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈.", new string[] { "〱̈" });
        // (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱0", new string[] { "〱", "0" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈0", new string[] { "〱̈", "0" });
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱_", new string[] { "〱_" });
        // DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈_", new string[] { "〱̈_" });
        // INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱🇦", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈🇦", new string[] { "〱̈" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱א", new string[] { "〱", "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈א", new string[] { "〱̈", "א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱\"", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈\"", new string[] { "〱̈" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱'", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈'", new string[] { "〱̈" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱⌚", new string[] { "〱", "⌚" });
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈⌚", new string[] { "〱̈", "⌚" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱 ", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈ ", new string[] { "〱̈" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱­", new string[] { "〱­" });
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈­", new string[] { "〱̈­" });
        // ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̀", new string[] { "〱̀" });
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈̀", new string[] { "〱̈̀" });
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱‍", new string[] { "〱‍" });
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈‍", new string[] { "〱̈‍" });
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a⁠", new string[] { "〱", "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a⁠", new string[] { "〱̈", "a⁠" });
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a:", new string[] { "〱", "a" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a:", new string[] { "〱̈", "a" });
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a'", new string[] { "〱", "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a'", new string[] { "〱̈", "a" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a'⁠", new string[] { "〱", "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a'⁠", new string[] { "〱̈", "a" });
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱a,", new string[] { "〱", "a" });
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈a,", new string[] { "〱̈", "a" });
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1:", new string[] { "〱", "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1:", new string[] { "〱̈", "1" });
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1'", new string[] { "〱", "1" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1'", new string[] { "〱̈", "1" });
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1,", new string[] { "〱", "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1,", new string[] { "〱̈", "1" });
        // DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱1.⁠", new string[] { "〱", "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱̈1.⁠", new string[] { "〱̈", "1" });
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\u0001", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\u0001", new string[] { "Ä" });
        // (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\r", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\r", new string[] { "Ä" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "A\n", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\n", new string[] { "Ä" });
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\v", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\v", new string[] { "Ä" });
        // MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A〱", new string[] { "A", "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä〱", new string[] { "Ä", "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "AA", new string[] { "AA" });
        // DIAERESIS (Extend_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ÄA", new string[] { "ÄA" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "A:", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä:", new string[] { "Ä" });
        // ÷ 0041 ÷ 002C ÷  #  ÷ [0.2] LATIN CAPITAL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A,", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä,", new string[] { "Ä" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A.", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä.", new string[] { "Ä" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "A0", new string[] { "A0" });
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä0", new string[] { "Ä0" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A_", new string[] { "A_" });
        // DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä_", new string[] { "Ä_" });
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A🇦", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä🇦", new string[] { "Ä" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aא", new string[] { "Aא" });
        // DIAERESIS (Extend_FE) × [5.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äא", new string[] { "Äא" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A\"", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä\"", new string[] { "Ä" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A'", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä'", new string[] { "Ä" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "A⌚", new string[] { "A", "⌚" });
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä⌚", new string[] { "Ä", "⌚" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "A ", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä ", new string[] { "Ä" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A­", new string[] { "A­" });
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä­", new string[] { "Ä­" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "À", new string[] { "À" });
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä̀", new string[] { "Ä̀" });
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A‍", new string[] { "A‍" });
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä‍", new string[] { "Ä‍" });
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa⁠", new string[] { "Aa⁠" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa⁠", new string[] { "Äa⁠" });
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa:", new string[] { "Aa" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "Äa:", new string[] { "Äa" });
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa'", new string[] { "Aa" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa'", new string[] { "Äa" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa'⁠", new string[] { "Aa" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa'⁠", new string[] { "Äa" });
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Aa,", new string[] { "Aa" });
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Äa,", new string[] { "Äa" });
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1:", new string[] { "A1" });
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1:", new string[] { "Ä1" });
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1'", new string[] { "A1" });
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1'", new string[] { "Ä1" });
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1,", new string[] { "A1" });
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1,", new string[] { "Ä1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A1.⁠", new string[] { "A1" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "Ä1.⁠", new string[] { "Ä1" });
        // ÷ 003A ÷ 0001 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\u0001", new string[] { });
        // ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\u0001", new string[] { });
        // ÷ 003A ÷ 000D ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\r", new string[] { });
        // ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\r", new string[] { });
        // ÷ 003A ÷ 000A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\n", new string[] { });
        // ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\n", new string[] { });
        // ÷ 003A ÷ 000B ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\v", new string[] { });
        // ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\v", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":〱", new string[] { "〱" });
        // ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈〱", new string[] { "〱" });
        // [0.3]
        AssertAnalyzesTo(analyzer, ":A", new string[] { "A" });
        // ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈A", new string[] { "A" });
        // ÷ 003A ÷ 003A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "::", new string[] { });
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈:", new string[] { });
        // ÷ 003A ÷ 002C ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":,", new string[] { });
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈,", new string[] { });
        // ÷ 003A ÷ 002E ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":.", new string[] { });
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈.", new string[] { });
        // ÷ 003A ÷ 0030 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":0", new string[] { "0" });
        // ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈0", new string[] { "0" });
        // ÷ 003A ÷ 005F ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":_", new string[] { });
        // ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈_", new string[] { });
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":🇦", new string[] { });
        // ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈🇦", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, ":א", new string[] { "א" });
        // ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈א", new string[] { "א" });
        // ÷ 003A ÷ 0022 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":\"", new string[] { });
        // ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈\"", new string[] { });
        // ÷ 003A ÷ 0027 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":'", new string[] { });
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈'", new string[] { });
        // ÷ 003A ÷ 231A ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":⌚", new string[] { "⌚" });
        // ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈⌚", new string[] { "⌚" });
        // ÷ 003A ÷ 0020 ÷  #  ÷ [0.2] COLON (MidLetter) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ": ", new string[] { });
        // ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈ ", new string[] { });
        // ÷ 003A × 00AD ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":­", new string[] { });
        // × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈­", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, ":̀", new string[] { });
        // × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈̀", new string[] { });
        // ÷ 003A × 200D ÷  #  ÷ [0.2] COLON (MidLetter) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":‍", new string[] { });
        // × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈‍", new string[] { });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a⁠", new string[] { "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a⁠", new string[] { "a⁠" });
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a:", new string[] { "a" });
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, ":̈a'", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a'⁠", new string[] { "a" });
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":a,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈a,", new string[] { "a" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1:", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1:", new string[] { "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1'", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1'", new string[] { "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1,", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1,", new string[] { "1" });
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ":̈1.⁠", new string[] { "1" });
        // ÷ 002C ÷ 0001 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\u0001", new string[] { });
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\u0001", new string[] { });
        // ÷ 002C ÷ 000D ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\r", new string[] { });
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\r", new string[] { });
        // ÷ 002C ÷ 000A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\n", new string[] { });
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\n", new string[] { });
        // ÷ 002C ÷ 000B ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\v", new string[] { });
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\v", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, ",〱", new string[] { "〱" });
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈〱", new string[] { "〱" });
        // ÷ 002C ÷ 0041 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",A", new string[] { "A" });
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈A", new string[] { "A" });
        // ÷ 002C ÷ 003A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",:", new string[] { });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈:", new string[] { });
        // ÷ 002C ÷ 002C ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",,", new string[] { });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈,", new string[] { });
        // ÷ 002C ÷ 002E ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",.", new string[] { });
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈.", new string[] { });
        // ÷ 002C ÷ 0030 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",0", new string[] { "0" });
        // [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈0", new string[] { "0" });
        // ÷ 002C ÷ 005F ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",_", new string[] { });
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈_", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",🇦", new string[] { });
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈🇦", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, ",א", new string[] { "א" });
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈א", new string[] { "א" });
        // ÷ 002C ÷ 0022 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",\"", new string[] { });
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈\"", new string[] { });
        // ÷ 002C ÷ 0027 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",'", new string[] { });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈'", new string[] { });
        // ÷ 002C ÷ 231A ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",⌚", new string[] { "⌚" });
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈⌚", new string[] { "⌚" });
        // ÷ 002C ÷ 0020 ÷  #  ÷ [0.2] COMMA (MidNum) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ", ", new string[] { });
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈ ", new string[] { });
        // ÷ 002C × 00AD ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",­", new string[] { });
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈­", new string[] { });
        // ÷ 002C × 0300 ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̀", new string[] { });
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈̀", new string[] { });
        // ÷ 002C × 200D ÷  #  ÷ [0.2] COMMA (MidNum) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",‍", new string[] { });
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈‍", new string[] { });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a⁠", new string[] { "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a⁠", new string[] { "a⁠" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a:", new string[] { "a" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, ",̈a'", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a'⁠", new string[] { "a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a'⁠", new string[] { "a" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",a,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈a,", new string[] { "a" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1:", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1:", new string[] { "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1'", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1'", new string[] { "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1,", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1,", new string[] { "1" });
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",1.⁠", new string[] { "1" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ",̈1.⁠", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, ".\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\u0001", new string[] { });
        // ÷ 002E ÷ 000D ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\r", new string[] { });
        // ÷ 002E ÷ 000A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\n", new string[] { });
        // ÷ 002E ÷ 000B ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈〱", new string[] { "〱" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".A", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈A", new string[] { "A" });
        // ÷ 002E ÷ 003A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈:", new string[] { });
        // ÷ 002E ÷ 002C ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈,", new string[] { });
        // ÷ 002E ÷ 002E ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "..", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈.", new string[] { });
        // ÷ 002E ÷ 0030 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈0", new string[] { "0" });
        // ÷ 002E ÷ 005F ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "._", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈_", new string[] { });
        // A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".א", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈א", new string[] { "א" });
        // [0.3]
        AssertAnalyzesTo(analyzer, ".\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈\"", new string[] { });
        // ÷ 002E ÷ 0027 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈'", new string[] { });
        // ÷ 002E ÷ 231A ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈⌚", new string[] { "⌚" });
        // ÷ 002E ÷ 0020 ÷  #  ÷ [0.2] FULL STOP (MidNumLet) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ". ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈ ", new string[] { });
        // ÷ 002E × 00AD ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈­", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈̀", new string[] { });
        // ÷ 002E × 200D ÷  #  ÷ [0.2] FULL STOP (MidNumLet) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a⁠", new string[] { "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, ".̈a'", new string[] { "a" });
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".a,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1:", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1'", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1,", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1,", new string[] { "1" });
        // ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, ".̈1.⁠", new string[] { "1" });
        // ÷ 0030 ÷ 0001 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\u0001", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\u0001", new string[] { "0̈" });
        // ÷ 0030 ÷ 000D ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\r", new string[] { "0" });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\r", new string[] { "0̈" });
        // ÷ 0030 ÷ 000A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\n", new string[] { "0" });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\n", new string[] { "0̈" });
        // ÷ 0030 ÷ 000B ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0\v", new string[] { "0" });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\v", new string[] { "0̈" });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0〱", new string[] { "0", "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈〱", new string[] { "0̈", "〱" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "0A", new string[] { "0A" });
        // (Extend_FE) × [10.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈A", new string[] { "0̈A" });
        // ÷ 0030 ÷ 003A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0:", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈:", new string[] { "0̈" });
        // ÷ 0030 ÷ 002C ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0,", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈,", new string[] { "0̈" });
        // ÷ 0030 ÷ 002E ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0.", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈.", new string[] { "0̈" });
        // ÷ 0030 × 0030 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [8.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "00", new string[] { "00" });
        // (Extend_FE) × [8.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈0", new string[] { "0̈0" });
        // ÷ 0030 × 005F ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0_", new string[] { "0_" });
        // (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈_", new string[] { "0̈_" });
        // A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0🇦", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈🇦", new string[] { "0̈" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0א", new string[] { "0א" });
        // (Extend_FE) × [10.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈א", new string[] { "0̈א" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "0\"", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈\"", new string[] { "0̈" });
        // ÷ 0030 ÷ 0027 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0'", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈'", new string[] { "0̈" });
        // ÷ 0030 ÷ 231A ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0⌚", new string[] { "0", "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈⌚", new string[] { "0̈", "⌚" });
        // ÷ 0030 ÷ 0020 ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0 ", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈ ", new string[] { "0̈" });
        // ÷ 0030 × 00AD ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0­", new string[] { "0­" });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈­", new string[] { "0̈­" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "0̀", new string[] { "0̀" });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈̀", new string[] { "0̈̀" });
        // ÷ 0030 × 200D ÷  #  ÷ [0.2] DIGIT ZERO (Numeric) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0‍", new string[] { "0‍" });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈‍", new string[] { "0̈‍" });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a⁠", new string[] { "0a⁠" });
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a⁠", new string[] { "0̈a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a:", new string[] { "0a" });
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a:", new string[] { "0̈a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a'", new string[] { "0a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "0̈a'", new string[] { "0̈a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a'⁠", new string[] { "0a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a'⁠", new string[] { "0̈a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0a,", new string[] { "0a" });
        // (Extend_FE) × [10.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈a,", new string[] { "0̈a" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01:", new string[] { "01" });
        // (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1:", new string[] { "0̈1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01'", new string[] { "01" });
        // (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1'", new string[] { "0̈1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01,", new string[] { "01" });
        // (Extend_FE) × [8.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1,", new string[] { "0̈1" });
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "01.⁠", new string[] { "01" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0̈1.⁠", new string[] { "0̈1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\r", new string[] { });
        // ÷ 005F ÷ 000A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_〱", new string[] { "_〱" });
        // (Extend_FE) × [13.2] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈〱", new string[] { "_̈〱" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_A", new string[] { "_A" });
        // (Extend_FE) × [13.2] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈A", new string[] { "_̈A" });
        // ÷ 005F ÷ 003A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈:", new string[] { });
        // ÷ 005F ÷ 002C ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈,", new string[] { });
        // ÷ 005F ÷ 002E ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈.", new string[] { });
        // ÷ 005F × 0030 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.2] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_0", new string[] { "_0" });
        // (Extend_FE) × [13.2] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈0", new string[] { "_̈0" });
        // ÷ 005F × 005F ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "__", new string[] { });
        // (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_א", new string[] { "_א" });
        // (Extend_FE) × [13.2] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈א", new string[] { "_̈א" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈'", new string[] { });
        // ÷ 005F ÷ 231A ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈⌚", new string[] { "⌚" });
        // ÷ 005F ÷ 0020 ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_ ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈ ", new string[] { });
        // ÷ 005F × 00AD ÷  #  ÷ [0.2] LOW LINE (ExtendNumLet) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a⁠", new string[] { "_a⁠" });
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a⁠", new string[] { "_̈a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a:", new string[] { "_a" });
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a:", new string[] { "_̈a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a'", new string[] { "_a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "_̈a'", new string[] { "_̈a" });
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a'⁠", new string[] { "_a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a'⁠", new string[] { "_̈a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_a,", new string[] { "_a" });
        // (Extend_FE) × [13.2] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈a,", new string[] { "_̈a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1:", new string[] { "_1" });
        // (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1:", new string[] { "_̈1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1'", new string[] { "_1" });
        // (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1'", new string[] { "_̈1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1,", new string[] { "_1" });
        // (Extend_FE) × [13.2] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1,", new string[] { "_̈1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_1.⁠", new string[] { "_1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "_̈1.⁠", new string[] { "_̈1" });
        // HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\u0001", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\u0001", new string[] { });
        // (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\r", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\r", new string[] { });
        // (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\n", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\n", new string[] { });
        // TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\v", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\v", new string[] { });
        // REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦〱", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈〱", new string[] { "〱" });
        // LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦A", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈A", new string[] { "A" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦:", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈:", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦,", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈,", new string[] { });
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦.", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈.", new string[] { });
        // (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦0", new string[] { "0" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈0", new string[] { "0" });
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦_", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈_", new string[] { });
        // INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦🇦", new string[] { "🇦🇦" });
        // COMBINING DIAERESIS (Extend_FE) × [15.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈🇦", new string[] { "🇦̈🇦" });
        // ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦א", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈א", new string[] { "א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦\"", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈\"", new string[] { });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦'", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈'", new string[] { });
        // (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦⌚", new string[] { "⌚" });
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈⌚", new string[] { "⌚" });
        // (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦 ", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈ ", new string[] { });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦­", new string[] { });
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈­", new string[] { });
        // ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̀", new string[] { });
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈̀", new string[] { });
        // JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦‍", new string[] { });
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈‍", new string[] { });
        // SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a⁠", new string[] { "a⁠" });
        // SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a:", new string[] { "a" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a:", new string[] { "a" });
        // SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a'", new string[] { "a" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a'⁠", new string[] { "a" });
        // APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a'⁠", new string[] { "a" });
        // SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦a,", new string[] { "a" });
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈a,", new string[] { "a" });
        // ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1:", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1:", new string[] { "1" });
        // ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1'", new string[] { "1" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1'", new string[] { "1" });
        // ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1,", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1,", new string[] { "1" });
        // DIGIT ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦1.⁠", new string[] { "1" });
        // (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦̈1.⁠", new string[] { "1" });
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\u0001", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\u0001", new string[] { "א̈" });
        // (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\r", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\r", new string[] { "א̈" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\n", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\n", new string[] { "א̈" });
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\v", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\v", new string[] { "א̈" });
        // MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א〱", new string[] { "א", "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈〱", new string[] { "א̈", "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אA", new string[] { "אA" });
        // DIAERESIS (Extend_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈A", new string[] { "א̈A" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "א:", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈:", new string[] { "א̈" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "א,", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈,", new string[] { "א̈" });
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א.", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈.", new string[] { "א̈" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "א0", new string[] { "א0" });
        // DIAERESIS (Extend_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈0", new string[] { "א̈0" });
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א_", new string[] { "א_" });
        // DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈_", new string[] { "א̈_" });
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א🇦", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈🇦", new string[] { "א̈" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אא", new string[] { "אא" });
        // DIAERESIS (Extend_FE) × [5.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈א", new string[] { "א̈א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\"", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈\"", new string[] { "א̈" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א'", new string[] { "א'" });
        // DIAERESIS (Extend_FE) × [7.1] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈'", new string[] { "א̈'" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "א⌚", new string[] { "א", "⌚" });
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈⌚", new string[] { "א̈", "⌚" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "א ", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈ ", new string[] { "א̈" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א­", new string[] { "א­" });
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈­", new string[] { "א̈­" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̀", new string[] { "א̀" });
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈̀", new string[] { "א̈̀" });
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א‍", new string[] { "א‍" });
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈‍", new string[] { "א̈‍" });
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa⁠", new string[] { "אa⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a⁠", new string[] { "א̈a⁠" });
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa:", new string[] { "אa" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a:", new string[] { "א̈a" });
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa'", new string[] { "אa" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a'", new string[] { "א̈a" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa'⁠", new string[] { "אa" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a'⁠", new string[] { "א̈a" });
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "אa,", new string[] { "אa" });
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈a,", new string[] { "א̈a" });
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1:", new string[] { "א1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "א̈1:", new string[] { "א̈1" });
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1'", new string[] { "א1" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈1'", new string[] { "א̈1" });
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1,", new string[] { "א1" });
        // COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈1,", new string[] { "א̈1" });
        // ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א1.⁠", new string[] { "א1" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א̈1.⁠", new string[] { "א̈1" });
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\u0001", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\r", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\n", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"A", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈A", new string[] { "A" });
        // ÷ 0022 ÷ 003A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\":", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈:", new string[] { });
        // ÷ 0022 ÷ 002C ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\",", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈,", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\".", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈.", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈0", new string[] { "0" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈_", new string[] { });
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"א", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈א", new string[] { "א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈\"", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈'", new string[] { });
        // ÷ 0022 ÷ 231A ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈⌚", new string[] { "⌚" });
        // ÷ 0022 ÷ 0020 ÷  #  ÷ [0.2] QUOTATION MARK (Double_Quote) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\" ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈ ", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈̀", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈‍", new string[] { });
        // A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a⁠", new string[] { "a⁠" });
        // A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a:", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a:", new string[] { "a" });
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a'⁠", new string[] { "a" });
        // A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"a,", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"̈a,", new string[] { "a" });
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1:", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1:", new string[] { "1" });
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1'", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1'", new string[] { "1" });
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1,", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"1.⁠", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\"̈1.⁠", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\r", new string[] { });
        // ÷ 0027 ÷ 000A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'A", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈A", new string[] { "A" });
        // ÷ 0027 ÷ 003A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "':", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈:", new string[] { });
        // ÷ 0027 ÷ 002C ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "',", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈,", new string[] { });
        // ÷ 0027 ÷ 002E ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈.", new string[] { });
        // ÷ 0027 ÷ 0030 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈0", new string[] { "0" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'א", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈א", new string[] { "א" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "''", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈'", new string[] { });
        // ÷ 0027 ÷ 231A ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈⌚", new string[] { "⌚" });
        // ÷ 0027 ÷ 0020 ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "' ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈ ", new string[] { });
        // ÷ 0027 × 00AD ÷  #  ÷ [0.2] APOSTROPHE (Single_Quote) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a:", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'a,", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1:", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1'", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "'̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1,", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "'̈1.⁠", new string[] { "1" });
        // ÷ 231A ÷ 0001 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\u0001", new string[] { "⌚" });
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\u0001", new string[] { "⌚̈" });
        // ÷ 231A ÷ 000D ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\r", new string[] { "⌚" });
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\r", new string[] { "⌚̈" });
        // ÷ 231A ÷ 000A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\n", new string[] { "⌚" });
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\n", new string[] { "⌚̈" });
        // ÷ 231A ÷ 000B ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\v", new string[] { "⌚" });
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\v", new string[] { "⌚̈" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚〱", new string[] { "⌚", "〱" });
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈〱", new string[] { "⌚̈", "〱" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚A", new string[] { "⌚", "A" });
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈A", new string[] { "⌚̈", "A" });
        // ÷ 231A ÷ 003A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚:", new string[] { "⌚" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈:", new string[] { "⌚̈" });
        // ÷ 231A ÷ 002C ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚,", new string[] { "⌚" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈,", new string[] { "⌚̈" });
        // ÷ 231A ÷ 002E ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚.", new string[] { "⌚" });
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈.", new string[] { "⌚̈" });
        // ÷ 231A ÷ 0030 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚0", new string[] { "⌚", "0" });
        // [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈0", new string[] { "⌚̈", "0" });
        // ÷ 231A ÷ 005F ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚_", new string[] { "⌚" });
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈_", new string[] { "⌚̈" });
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚🇦", new string[] { "⌚" });
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈🇦", new string[] { "⌚̈" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚א", new string[] { "⌚", "א" });
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈א", new string[] { "⌚̈", "א" });
        // ÷ 231A ÷ 0022 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚\"", new string[] { "⌚" });
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈\"", new string[] { "⌚̈" });
        // ÷ 231A ÷ 0027 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚'", new string[] { "⌚" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈'", new string[] { "⌚̈" });
        // ÷ 231A ÷ 231A ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚⌚", new string[] { "⌚", "⌚" });
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈⌚", new string[] { "⌚̈", "⌚" });
        // ÷ 231A ÷ 0020 ÷  #  ÷ [0.2] WATCH (ExtPict) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚ ", new string[] { "⌚" });
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈ ", new string[] { "⌚̈" });
        // ÷ 231A × 00AD ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚­", new string[] { "⌚­" });
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈­", new string[] { "⌚̈­" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚̀", new string[] { "⌚̀" });
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈̀", new string[] { "⌚̈̀" });
        // ÷ 231A × 200D ÷  #  ÷ [0.2] WATCH (ExtPict) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚‍", new string[] { "⌚‍" });
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈‍", new string[] { "⌚̈‍" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a⁠", new string[] { "⌚", "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a⁠", new string[] { "⌚̈", "a⁠" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a:", new string[] { "⌚", "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a:", new string[] { "⌚̈", "a" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a'", new string[] { "⌚", "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a'", new string[] { "⌚̈", "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a'⁠", new string[] { "⌚", "a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a'⁠", new string[] { "⌚̈", "a" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚a,", new string[] { "⌚", "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈a,", new string[] { "⌚̈", "a" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1:", new string[] { "⌚", "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1:", new string[] { "⌚̈", "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1'", new string[] { "⌚", "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1'", new string[] { "⌚̈", "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1,", new string[] { "⌚", "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1,", new string[] { "⌚̈", "1" });
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚1.⁠", new string[] { "⌚", "1" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "⌚̈1.⁠", new string[] { "⌚̈", "1" });
        // ÷ 0020 ÷ 0001 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \u0001", new string[] { });
        // ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\u0001", new string[] { });
        // ÷ 0020 ÷ 000D ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \r", new string[] { });
        // ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\r", new string[] { });
        // ÷ 0020 ÷ 000A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \n", new string[] { });
        // ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\n", new string[] { });
        // ÷ 0020 ÷ 000B ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \v", new string[] { });
        // ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\v", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 〱", new string[] { "〱" });
        // ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈〱", new string[] { "〱" });
        // [0.3]
        AssertAnalyzesTo(analyzer, " A", new string[] { "A" });
        // ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈A", new string[] { "A" });
        // ÷ 0020 ÷ 003A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " :", new string[] { });
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈:", new string[] { });
        // ÷ 0020 ÷ 002C ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ,", new string[] { });
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈,", new string[] { });
        // ÷ 0020 ÷ 002E ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " .", new string[] { });
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈.", new string[] { });
        // ÷ 0020 ÷ 0030 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 0", new string[] { "0" });
        // ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈0", new string[] { "0" });
        // ÷ 0020 ÷ 005F ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " _", new string[] { });
        // ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈_", new string[] { });
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 🇦", new string[] { });
        // ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈🇦", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, " א", new string[] { "א" });
        // ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈א", new string[] { "א" });
        // ÷ 0020 ÷ 0022 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " \"", new string[] { });
        // ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈\"", new string[] { });
        // ÷ 0020 ÷ 0027 ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " '", new string[] { });
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈'", new string[] { });
        // ÷ 0020 ÷ 231A ÷  #  ÷ [0.2] SPACE (WSegSpace) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ⌚", new string[] { "⌚" });
        // ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈⌚", new string[] { "⌚" });
        // ÷ 0020 × 0020 ÷  #  ÷ [0.2] SPACE (WSegSpace) × [3.4] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "  ", new string[] { });
        // ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈ ", new string[] { });
        // ÷ 0020 × 00AD ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ­", new string[] { });
        // × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈­", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, " ̀", new string[] { });
        // × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈̀", new string[] { });
        // ÷ 0020 × 200D ÷  #  ÷ [0.2] SPACE (WSegSpace) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ‍", new string[] { });
        // × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈‍", new string[] { });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a⁠", new string[] { "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a⁠", new string[] { "a⁠" });
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a:", new string[] { "a" });
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, " ̈a'", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a'⁠", new string[] { "a" });
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " a,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈a,", new string[] { "a" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1:", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1:", new string[] { "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1'", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1'", new string[] { "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1,", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1,", new string[] { "1" });
        // [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " 1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ̈1.⁠", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\r", new string[] { });
        // ÷ 00AD ÷ 000A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­A", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈A", new string[] { "A" });
        // ÷ 00AD ÷ 003A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈:", new string[] { });
        // ÷ 00AD ÷ 002C ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈,", new string[] { });
        // ÷ 00AD ÷ 002E ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈.", new string[] { });
        // ÷ 00AD ÷ 0030 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈0", new string[] { "0" });
        // ÷ 00AD ÷ 005F ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­א", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈א", new string[] { "א" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈'", new string[] { });
        // ÷ 00AD ÷ 231A ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­⌚", new string[] { "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈⌚", new string[] { "⌚" });
        // ÷ 00AD ÷ 0020 ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­ ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈ ", new string[] { });
        // ÷ 00AD × 00AD ÷  #  ÷ [0.2] SOFT HYPHEN (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a⁠", new string[] { "a⁠" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "­a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­a,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1:", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1'", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1,", new string[] { "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "­̈1.⁠", new string[] { "1" });
        // (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\u0001", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\u0001", new string[] { });
        // (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\r", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\r", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\n", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\n", new string[] { });
        // (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\v", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\v", new string[] { });
        // MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀〱", new string[] { "〱" });
        // DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈〱", new string[] { "〱" });
        // A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀A", new string[] { "A" });
        // DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈A", new string[] { "A" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀:", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈:", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀,", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈,", new string[] { });
        // (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀.", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈.", new string[] { });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀0", new string[] { "0" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈0", new string[] { "0" });
        // (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀_", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈_", new string[] { });
        // SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀🇦", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀א", new string[] { "א" });
        // DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈א", new string[] { "א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀\"", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈\"", new string[] { });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀'", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈'", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀⌚", new string[] { "⌚" });
        // DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈⌚", new string[] { "⌚" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀ ", new string[] { });
        // DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈ ", new string[] { });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀­", new string[] { });
        // DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̀", new string[] { });
        // DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈̀", new string[] { });
        // (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀‍", new string[] { });
        // DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈‍", new string[] { });
        // LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a⁠", new string[] { "a⁠" });
        // LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a:", new string[] { "a" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a:", new string[] { "a" });
        // LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a'", new string[] { "a" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a'⁠", new string[] { "a" });
        // LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀a,", new string[] { "a" });
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈a,", new string[] { "a" });
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1:", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1:", new string[] { "1" });
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1'", new string[] { "1" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1'", new string[] { "1" });
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1,", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1,", new string[] { "1" });
        // ONE (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀1.⁠", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "̀̈1.⁠", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍\u0001", new string[] { });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\u0001", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍\r", new string[] { });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\r", new string[] { });
        // ÷ 200D ÷ 000A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍\n", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\n", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍\v", new string[] { });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\v", new string[] { });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍〱", new string[] { "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈〱", new string[] { "〱" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍A", new string[] { "A" });
        // (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈A", new string[] { "A" });
        // ÷ 200D ÷ 003A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍:", new string[] { });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈:", new string[] { });
        // ÷ 200D ÷ 002C ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍,", new string[] { });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈,", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍.", new string[] { });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈.", new string[] { });
        // ÷ 200D ÷ 0030 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍0", new string[] { "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈0", new string[] { "0" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍_", new string[] { });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈_", new string[] { });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍🇦", new string[] { });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈🇦", new string[] { });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍א", new string[] { "א" });
        // (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈א", new string[] { "א" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍\"", new string[] { });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈\"", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍'", new string[] { });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈'", new string[] { });
        // ÷ 200D × 231A ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) × [3.3] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍⌚", new string[] { "‍⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈⌚", new string[] { "⌚" });
        // ÷ 200D ÷ 0020 ÷  #  ÷ [0.2] ZERO WIDTH JOINER (ZWJ_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍ ", new string[] { });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈ ", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍­", new string[] { });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈­", new string[] { });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̀", new string[] { });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈̀", new string[] { });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍‍", new string[] { });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈‍", new string[] { });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a⁠", new string[] { "a⁠" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a⁠", new string[] { "a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a:", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a:", new string[] { "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a'", new string[] { "a" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍a'⁠", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a'⁠", new string[] { "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍a,", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍̈a,", new string[] { "a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1:", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1:", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1'", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1'", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1,", new string[] { "1" });
        // DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1,", new string[] { "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍1.⁠", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍̈1.⁠", new string[] { "1" });
        // (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\u0001", new string[] { "a⁠" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\u0001", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\r", new string[] { "a⁠" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\r", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\n", new string[] { "a⁠" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\n", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\v", new string[] { "a⁠" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\v", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠〱", new string[] { "a⁠", "〱" });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈〱", new string[] { "a⁠̈", "〱" });
        // (Format_FE) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠A", new string[] { "a⁠A" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈A", new string[] { "a⁠̈A" });
        // (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠:", new string[] { "a⁠" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈:", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠,", new string[] { "a⁠" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈,", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠.", new string[] { "a⁠" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈.", new string[] { "a⁠̈" });
        // (Format_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠0", new string[] { "a⁠0" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [9.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈0", new string[] { "a⁠̈0" });
        // (Format_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠_", new string[] { "a⁠_" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈_", new string[] { "a⁠̈_" });
        // (Format_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠🇦", new string[] { "a⁠" });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈🇦", new string[] { "a⁠̈" });
        // (Format_FE) × [5.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠א", new string[] { "a⁠א" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈א", new string[] { "a⁠̈א" });
        // (Format_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠\"", new string[] { "a⁠" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈\"", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠'", new string[] { "a⁠" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈'", new string[] { "a⁠̈" });
        // (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠⌚", new string[] { "a⁠", "⌚" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈⌚", new string[] { "a⁠̈", "⌚" });
        // (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠ ", new string[] { "a⁠" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈ ", new string[] { "a⁠̈" });
        // (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠­", new string[] { "a⁠­" });
        // (Format_FE) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈­", new string[] { "a⁠̈­" });
        // (Format_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̀", new string[] { "a⁠̀" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈̀", new string[] { "a⁠̈̀" });
        // (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠‍", new string[] { "a⁠‍" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈‍", new string[] { "a⁠̈‍" });
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a⁠", new string[] { "a⁠a⁠" });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a⁠", new string[] { "a⁠̈a⁠" });
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a:", new string[] { "a⁠a" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a:", new string[] { "a⁠̈a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a'", new string[] { "a⁠a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a'", new string[] { "a⁠̈a" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a'⁠", new string[] { "a⁠a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a'⁠", new string[] { "a⁠̈a" });
        // (Format_FE) × [5.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠a,", new string[] { "a⁠a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈a,", new string[] { "a⁠̈a" });
        // (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1:", new string[] { "a⁠1" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1:", new string[] { "a⁠̈1" });
        // (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1'", new string[] { "a⁠1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1'", new string[] { "a⁠̈1" });
        // (Format_FE) × [9.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1,", new string[] { "a⁠1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1,", new string[] { "a⁠̈1" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠1.⁠", new string[] { "a⁠1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a⁠̈1.⁠", new string[] { "a⁠̈1" });
        // ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\u0001", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\u0001", new string[] { "a" });
        // ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\r", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\r", new string[] { "a" });
        // ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\n", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\n", new string[] { "a" });
        // ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\v", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\v", new string[] { "a" });
        // ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:〱", new string[] { "a", "〱" });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈〱", new string[] { "a", "〱" });
        // [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:A", new string[] { "a:A" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈A", new string[] { "a:̈A" });
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a::", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈:", new string[] { "a" });
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:,", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈,", new string[] { "a" });
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:.", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈.", new string[] { "a" });
        // ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:0", new string[] { "a", "0" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈0", new string[] { "a", "0" });
        // ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:_", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈_", new string[] { "a" });
        // (MidLetter) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:🇦", new string[] { "a" });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈🇦", new string[] { "a" });
        // [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:א", new string[] { "a:א" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈א", new string[] { "a:̈א" });
        // ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:\"", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈\"", new string[] { "a" });
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:'", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈'", new string[] { "a" });
        // ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:⌚", new string[] { "a", "⌚" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈⌚", new string[] { "a", "⌚" });
        // ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a: ", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈ ", new string[] { "a" });
        // × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:­", new string[] { "a" });
        // (MidLetter) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈­", new string[] { "a" });
        // × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̀", new string[] { "a" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈̀", new string[] { "a" });
        // × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:‍", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:̈‍", new string[] { "a" });
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a⁠", new string[] { "a:a⁠" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a⁠", new string[] { "a:̈a⁠" });
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a:", new string[] { "a:a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a:", new string[] { "a:̈a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a:a'", new string[] { "a:a" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a'", new string[] { "a:̈a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a'⁠", new string[] { "a:a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a'⁠", new string[] { "a:̈a" });
        // (MidLetter) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:a,", new string[] { "a:a" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈a,", new string[] { "a:̈a" });
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1:", new string[] { "a", "1" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1:", new string[] { "a", "1" });
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1'", new string[] { "a", "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1'", new string[] { "a", "1" });
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1,", new string[] { "a", "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1,", new string[] { "a", "1" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:1.⁠", new string[] { "a", "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:̈1.⁠", new string[] { "a", "1" });
        // (Single_Quote) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\u0001", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\u0001", new string[] { "a" });
        // (Single_Quote) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\r", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\r", new string[] { "a" });
        // (Single_Quote) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\n", new string[] { "a" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\n", new string[] { "a" });
        // (Single_Quote) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\v", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\v", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'〱", new string[] { "a", "〱" });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈〱", new string[] { "a", "〱" });
        // (Single_Quote) × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'A", new string[] { "a'A" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈A", new string[] { "a'̈A" });
        // (Single_Quote) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a':", new string[] { "a" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈:", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a',", new string[] { "a" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈,", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'.", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈.", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'0", new string[] { "a", "0" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈0", new string[] { "a", "0" });
        // (Single_Quote) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'_", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈_", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'🇦", new string[] { "a" });
        // INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈🇦", new string[] { "a" });
        // (Single_Quote) × [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'א", new string[] { "a'א" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈א", new string[] { "a'̈א" });
        // (Single_Quote) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'\"", new string[] { "a" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈\"", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a''", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈'", new string[] { "a" });
        // (Single_Quote) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⌚", new string[] { "a", "⌚" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈⌚", new string[] { "a", "⌚" });
        // (Single_Quote) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a' ", new string[] { "a" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈ ", new string[] { "a" });
        // (Single_Quote) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'­", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈­", new string[] { "a" });
        // (Single_Quote) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̀", new string[] { "a" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈̀", new string[] { "a" });
        // (Single_Quote) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'‍", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈‍", new string[] { "a" });
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a⁠", new string[] { "a'a⁠" });
        // A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a⁠", new string[] { "a'̈a⁠" });
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a:", new string[] { "a'a" });
        // A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a:", new string[] { "a'̈a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'a'", new string[] { "a'a" });
        // A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a'", new string[] { "a'̈a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a'⁠", new string[] { "a'a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a'⁠", new string[] { "a'̈a" });
        // (Single_Quote) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'a,", new string[] { "a'a" });
        // A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈a,", new string[] { "a'̈a" });
        // (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1:", new string[] { "a", "1" });
        // (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1:", new string[] { "a", "1" });
        // (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1'", new string[] { "a", "1" });
        // (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1'", new string[] { "a", "1" });
        // (Single_Quote) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1,", new string[] { "a", "1" });
        // (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1,", new string[] { "a", "1" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'1.⁠", new string[] { "a", "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'̈1.⁠", new string[] { "a", "1" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\u0001", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\u0001", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\r", new string[] { "a" });
        // (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\r", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\n", new string[] { "a" });
        // (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\n", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\v", new string[] { "a" });
        // (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\v", new string[] { "a" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠〱", new string[] { "a", "〱" });
        // (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈〱", new string[] { "a", "〱" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠A", new string[] { "a'⁠A" });
        // (Extend_FE) × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈A", new string[] { "a'⁠̈A" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠:", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈:", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠,", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈,", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠.", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈.", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠0", new string[] { "a", "0" });
        // (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈0", new string[] { "a", "0" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠_", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈_", new string[] { "a" });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠🇦", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈🇦", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠א", new string[] { "a'⁠א" });
        // (Extend_FE) × [7.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈א", new string[] { "a'⁠̈א" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠\"", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈\"", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠'", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈'", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠⌚", new string[] { "a", "⌚" });
        // (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈⌚", new string[] { "a", "⌚" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠ ", new string[] { "a" });
        // (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈ ", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠­", new string[] { "a" });
        // (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈­", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̀", new string[] { "a" });
        // (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈̀", new string[] { "a" });
        // (Single_Quote) × [4.0] WORD JOINER (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠‍", new string[] { "a" });
        // (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈‍", new string[] { "a" });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a⁠", new string[] { "a'⁠a⁠" });
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a⁠", new string[] { "a'⁠̈a⁠" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a:", new string[] { "a'⁠a" });
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a:", new string[] { "a'⁠̈a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a'", new string[] { "a'⁠a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a'", new string[] { "a'⁠̈a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a'⁠", new string[] { "a'⁠a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a'⁠", new string[] { "a'⁠̈a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠a,", new string[] { "a'⁠a" });
        // (Extend_FE) × [7.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈a,", new string[] { "a'⁠̈a" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1:", new string[] { "a", "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1:", new string[] { "a", "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1'", new string[] { "a", "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1'", new string[] { "a", "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1,", new string[] { "a", "1" });
        // (Extend_FE) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1,", new string[] { "a", "1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠1.⁠", new string[] { "a", "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a'⁠̈1.⁠", new string[] { "a", "1" });
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\u0001", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\u0001", new string[] { "a" });
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\r", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\r", new string[] { "a" });
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\n", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\n", new string[] { "a" });
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\v", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\v", new string[] { "a" });
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,〱", new string[] { "a", "〱" });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈〱", new string[] { "a", "〱" });
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,A", new string[] { "a", "A" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a,̈A", new string[] { "a", "A" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,:", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈:", new string[] { "a" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,,", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈,", new string[] { "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,.", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈.", new string[] { "a" });
        // [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,0", new string[] { "a", "0" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈0", new string[] { "a", "0" });
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,_", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈_", new string[] { "a" });
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,🇦", new string[] { "a" });
        // (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈🇦", new string[] { "a" });
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,א", new string[] { "a", "א" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈א", new string[] { "a", "א" });
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,\"", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a,̈\"", new string[] { "a" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,'", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈'", new string[] { "a" });
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,⌚", new string[] { "a", "⌚" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈⌚", new string[] { "a", "⌚" });
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a, ", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈ ", new string[] { "a" });
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,­", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈­", new string[] { "a" });
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̀", new string[] { "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a,̈̀", new string[] { "a" });
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,‍", new string[] { "a" });
        // (MidNum) × [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈‍", new string[] { "a" });
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a⁠", new string[] { "a", "a⁠" });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a⁠", new string[] { "a", "a⁠" });
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a:", new string[] { "a", "a" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a:", new string[] { "a", "a" });
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a'", new string[] { "a", "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a'", new string[] { "a", "a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a'⁠", new string[] { "a", "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a'⁠", new string[] { "a", "a" });
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,a,", new string[] { "a", "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈a,", new string[] { "a", "a" });
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1:", new string[] { "a", "1" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1:", new string[] { "a", "1" });
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1'", new string[] { "a", "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1'", new string[] { "a", "1" });
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1,", new string[] { "a", "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1,", new string[] { "a", "1" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,1.⁠", new string[] { "a", "1" });
        // ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,̈1.⁠", new string[] { "a", "1" });
        // <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\u0001", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\u0001", new string[] { "1" });
        // <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\r", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\r", new string[] { "1" });
        // <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\n", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\n", new string[] { "1" });
        // <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\v", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\v", new string[] { "1" });
        // VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:〱", new string[] { "1", "〱" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈〱", new string[] { "1", "〱" });
        // LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:A", new string[] { "1", "A" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈A", new string[] { "1", "A" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1::", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈:", new string[] { "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:,", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈,", new string[] { "1" });
        // FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:.", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈.", new string[] { "1" });
        // DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:0", new string[] { "1", "0" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈0", new string[] { "1", "0" });
        // LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:_", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈_", new string[] { "1" });
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:🇦", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1:̈🇦", new string[] { "1" });
        // HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:א", new string[] { "1", "א" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈א", new string[] { "1", "א" });
        // QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:\"", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈\"", new string[] { "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:'", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈'", new string[] { "1" });
        // WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:⌚", new string[] { "1", "⌚" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈⌚", new string[] { "1", "⌚" });
        // SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1: ", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈ ", new string[] { "1" });
        // SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:­", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈­", new string[] { "1" });
        // COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̀", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈̀", new string[] { "1" });
        // ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:‍", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈‍", new string[] { "1" });
        // [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a⁠", new string[] { "1", "a⁠" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a⁠", new string[] { "1", "a⁠" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a:", new string[] { "1", "a" });
        // ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a:", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a'", new string[] { "1", "a" });
        // ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a'", new string[] { "1", "a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a'⁠", new string[] { "1", "a" });
        // ÷ [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a'⁠", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:a,", new string[] { "1", "a" });
        // ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈a,", new string[] { "1", "a" });
        // [999.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1:", new string[] { "1", "1" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1:", new string[] { "1", "1" });
        // [999.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1'", new string[] { "1", "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1'", new string[] { "1", "1" });
        // [999.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1,", new string[] { "1", "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1,", new string[] { "1", "1" });
        // (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:1.⁠", new string[] { "1", "1" });
        // FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:̈1.⁠", new string[] { "1", "1" });
        // [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\u0001", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\u0001", new string[] { "1" });
        // [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\r", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\r", new string[] { "1" });
        // [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\n", new string[] { "1" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\n", new string[] { "1" });
        // [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\v", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\v", new string[] { "1" });
        // [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'〱", new string[] { "1", "〱" });
        // (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈〱", new string[] { "1", "〱" });
        // [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'A", new string[] { "1", "A" });
        // (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈A", new string[] { "1", "A" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1':", new string[] { "1" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈:", new string[] { "1" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1',", new string[] { "1" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈,", new string[] { "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'.", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈.", new string[] { "1" });
        // [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'0", new string[] { "1'0" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈0", new string[] { "1'̈0" });
        // [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'_", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈_", new string[] { "1" });
        // [999.0] REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'🇦", new string[] { "1" });
        // LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈🇦", new string[] { "1" });
        // [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'א", new string[] { "1", "א" });
        // (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈א", new string[] { "1", "א" });
        // [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'\"", new string[] { "1" });
        // (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈\"", new string[] { "1" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1''", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈'", new string[] { "1" });
        // [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'⌚", new string[] { "1", "⌚" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈⌚", new string[] { "1", "⌚" });
        // [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1' ", new string[] { "1" });
        // (Single_Quote) × [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈ ", new string[] { "1" });
        // [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'­", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈­", new string[] { "1" });
        // [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̀", new string[] { "1" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈̀", new string[] { "1" });
        // [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'‍", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈‍", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'a⁠", new string[] { "1", "a⁠" });
        // (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a⁠", new string[] { "1", "a⁠" });
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'a:", new string[] { "1", "a" });
        // (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a:", new string[] { "1", "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'a'", new string[] { "1", "a" });
        // (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a'", new string[] { "1", "a" });
        // [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'a'⁠", new string[] { "1", "a" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a'⁠", new string[] { "1", "a" });
        // (Single_Quote) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'a,", new string[] { "1", "a" });
        // (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈a,", new string[] { "1", "a" });
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1:", new string[] { "1'1" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1:", new string[] { "1'̈1" });
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1'", new string[] { "1'1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1'", new string[] { "1'̈1" });
        // (Single_Quote) × [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1,", new string[] { "1'1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1,", new string[] { "1'̈1" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'1.⁠", new string[] { "1'1" });
        // (Numeric) ÷ [999.0] FULL STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1'̈1.⁠", new string[] { "1'̈1" });
        // <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\u0001", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\u0001", new string[] { "1" });
        // <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\r", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\r", new string[] { "1" });
        // FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\n", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\n", new string[] { "1" });
        // TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\v", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\v", new string[] { "1" });
        // VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,〱", new string[] { "1", "〱" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈〱", new string[] { "1", "〱" });
        // LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,A", new string[] { "1", "A" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈A", new string[] { "1", "A" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,:", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈:", new string[] { "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,,", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈,", new string[] { "1" });
        // FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,.", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈.", new string[] { "1" });
        // ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,0", new string[] { "1,0" });
        // COMBINING DIAERESIS (Extend_FE) × [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈0", new string[] { "1,̈0" });
        // LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,_", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈_", new string[] { "1" });
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,🇦", new string[] { "1" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "1,̈🇦", new string[] { "1" });
        // HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,א", new string[] { "1", "א" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈א", new string[] { "1", "א" });
        // QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,\"", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈\"", new string[] { "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,'", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈'", new string[] { "1" });
        // WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,⌚", new string[] { "1", "⌚" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈⌚", new string[] { "1", "⌚" });
        // SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1, ", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈ ", new string[] { "1" });
        // HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,­", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈­", new string[] { "1" });
        // COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̀", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈̀", new string[] { "1" });
        // WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,‍", new string[] { "1" });
        // [4.0] COMBINING DIAERESIS (Extend_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈‍", new string[] { "1" });
        // [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a⁠", new string[] { "1", "a⁠" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a⁠", new string[] { "1", "a⁠" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a:", new string[] { "1", "a" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a:", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a'", new string[] { "1", "a" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a'", new string[] { "1", "a" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a'⁠", new string[] { "1", "a" });
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a'⁠", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,a,", new string[] { "1", "a" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈a,", new string[] { "1", "a" });
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1:", new string[] { "1,1" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1:", new string[] { "1,̈1" });
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1'", new string[] { "1,1" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1'", new string[] { "1,̈1" });
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1,", new string[] { "1,1" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1,", new string[] { "1,̈1" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,1.⁠", new string[] { "1,1" });
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,̈1.⁠", new string[] { "1,̈1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\u0001", new string[] { "1" });
        // <START OF HEADING> (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\u0001", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\r", new string[] { "1" });
        // <CARRIAGE RETURN (CR)> (CR) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\r", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\n", new string[] { "1" });
        // <LINE FEED (LF)> (LF) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\n", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [3.2] <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\v", new string[] { "1" });
        // <LINE TABULATION> (Newline) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\v", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠〱", new string[] { "1", "〱" });
        // VERTICAL KANA REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈〱", new string[] { "1", "〱" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠A", new string[] { "1", "A" });
        // LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈A", new string[] { "1", "A" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠:", new string[] { "1" });
        // COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈:", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠,", new string[] { "1" });
        // COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈,", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠.", new string[] { "1" });
        // FULL STOP (MidNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈.", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) × [11.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠0", new string[] { "1.⁠0" });
        // DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈0", new string[] { "1.⁠̈0" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠_", new string[] { "1" });
        // LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈_", new string[] { "1" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠🇦", new string[] { "1" });
        // REGIONAL INDICATOR SYMBOL LETTER A (RI) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈🇦", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠א", new string[] { "1", "א" });
        // HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈א", new string[] { "1", "א" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠\"", new string[] { "1" });
        // QUOTATION MARK (Double_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈\"", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠'", new string[] { "1" });
        // APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈'", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠⌚", new string[] { "1", "⌚" });
        // WATCH (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈⌚", new string[] { "1", "⌚" });
        // × [4.0] WORD JOINER (Format_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠ ", new string[] { "1" });
        // SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈ ", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) × [4.0] SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠­", new string[] { "1" });
        // SOFT HYPHEN (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈­", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) × [4.0] COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̀", new string[] { "1" });
        // COMBINING GRAVE ACCENT (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈̀", new string[] { "1" });
        // × [4.0] WORD JOINER (Format_FE) × [4.0] ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠‍", new string[] { "1" });
        // ZERO WIDTH JOINER (ZWJ_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈‍", new string[] { "1" });
        // WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a⁠", new string[] { "1", "a⁠" });
        // [999.0] LATIN SMALL LETTER A (ALetter) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a⁠", new string[] { "1", "a⁠" });
        // [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a:", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a:", new string[] { "1", "a" });
        // [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a'", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a'", new string[] { "1", "a" });
        // [999.0] APOSTROPHE (Single_Quote) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a'⁠", new string[] { "1", "a" });
        // JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a'⁠", new string[] { "1", "a" });
        // [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠a,", new string[] { "1", "a" });
        // [999.0] LATIN SMALL LETTER A (ALetter) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈a,", new string[] { "1", "a" });
        // (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1:", new string[] { "1.⁠1" });
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COLON (MidLetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1:", new string[] { "1.⁠̈1" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1'", new string[] { "1.⁠1" });
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] APOSTROPHE (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1'", new string[] { "1.⁠̈1" });
        // (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1,", new string[] { "1.⁠1" });
        // [11.0] DIGIT ONE (Numeric) ÷ [999.0] COMMA (MidNum) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1,", new string[] { "1.⁠̈1" });
        // STOP (MidNumLet) × [4.0] WORD JOINER (Format_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠1.⁠", new string[] { "1.⁠1" });
        // ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.⁠̈1.⁠", new string[] { "1.⁠̈1" });
        // COMBINING DIAERESIS (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "\r\na\n̈", new string[] { "a" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ä", new string[] { "ä" });
        // [999.0] ARABIC LETTER NOON (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, " ‍ن", new string[] { "ن" });
        // (ZWJ_FE) ÷ [999.0] SPACE (WSegSpace) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ن‍ ", new string[] { "ن‍" });
        // LETTER A (ALetter) × [5.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "AAA", new string[] { "AAA" });
        // × [7.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A:A", new string[] { "A:A" });
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A::A", new string[] { "A", "A" });
        // (Single_Quote) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א'", new string[] { "א'" });
        // (Double_Quote) × [7.3] HEBREW LETTER ALEF (Hebrew_Letter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "א\"א", new string[] { "א\"א" });
        // (Numeric) × [8.0] DIGIT ZERO (Numeric) × [10.0] LATIN CAPITAL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A00A", new string[] { "A00A" });
        // DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0,0", new string[] { "0,0" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ZERO (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "0,,0", new string[] { "0", "0" });
        // REPEAT MARK (Katakana) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "〱〱", new string[] { "〱〱" });
        // × [13.2] VERTICAL KANA REPEAT MARK (Katakana) × [13.1] LOW LINE (ExtendNumLet) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "A_0_〱_", new string[] { "A_0_〱_" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "A__A", new string[] { "A__A" });
        // [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🇦🇧🇨b", new string[] { "🇦🇧", "b" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "a🇦🇧🇨b", new string[] { "a", "🇦🇧", "b" });
        // [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a🇦🇧‍🇨b", new string[] { "a", "🇦🇧‍", "b" });
        // [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a🇦‍🇧🇨b", new string[] { "a", "🇦‍🇧", "b" });
        // LETTER D (RI) ÷ [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a🇦🇧🇨🇩b", new string[] { "a", "🇦🇧", "🇨🇩", "b" });
        // TYPE-6 (Extend_FE) ÷ [999.0] BABY (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "👶🏿👶", new string[] { "👶🏿", "👶" });
        // (ZWJ_FE) × [3.3] OCTAGONAL SIGN (ExtPict) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🛑‍🛑", new string[] { "🛑‍🛑" });
        // (ZWJ_FE) × [3.3] UPPER BLADE SCISSORS (Other) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "✁‍✁", new string[] { "✁‍✁" });
        // (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "👶🏿̈‍👶🏿", new string[] { "👶🏿̈‍👶🏿" });
        // TYPE-6 (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "🛑🏿", new string[] { "🛑🏿" });
        // (ExtPict) × [4.0] EMOJI MODIFIER FITZPATRICK TYPE-6 (Extend_FE) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "‍🛑🏿", new string[] { "‍🛑🏿" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍🛑", new string[] { "‍🛑" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "‍🛑", new string[] { "‍🛑" });
        // [0.3]
        AssertAnalyzesTo(analyzer, "🛑🛑", new string[] { "🛑", "🛑" });
        // DIAERESIS (Extend_FE) × [5.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "ä‍̈b", new string[] { "ä‍̈b" });
        // (WSegSpace) × [3.4] SPACE (WSegSpace) ÷ [999.0] LATIN SMALL LETTER B (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a  b", new string[] { "a", "b" });
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1::1", new string[] { "1", "1" });
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1::1", new string[] { "1_1", "1" });
        // COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a::1", new string[] { "1_a", "1" });
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1::a", new string[] { "1", "a" });
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1::a", new string[] { "1_1", "a" });
        // COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a::a", new string[] { "1_a", "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:.1", new string[] { "1", "1" });
        // (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:.1", new string[] { "1_1", "1" });
        // FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:.1", new string[] { "1_a", "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:.a", new string[] { "1", "a" });
        // (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:.a", new string[] { "1_1", "a" });
        // FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:.a", new string[] { "1_a", "a" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:,1", new string[] { "1", "1" });
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:,1", new string[] { "1_1", "1" });
        // COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:,1", new string[] { "1_a", "1" });
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1:,a", new string[] { "1", "a" });
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1:,a", new string[] { "1_1", "a" });
        // COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a:,a", new string[] { "1_a", "a" });
        // ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.:1", new string[] { "1", "1" });
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.:1", new string[] { "1_1", "1" });
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.:1", new string[] { "1_a", "1" });
        // ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.:a", new string[] { "1", "a" });
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.:a", new string[] { "1_1", "a" });
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.:a", new string[] { "1_a", "a" });
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1..1", new string[] { "1", "1" });
        // STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1..1", new string[] { "1_1", "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a..1", new string[] { "1_a", "1" });
        // ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1..a", new string[] { "1", "a" });
        // STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1..a", new string[] { "1_1", "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a..a", new string[] { "1_a", "a" });
        // ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.,1", new string[] { "1", "1" });
        // (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.,1", new string[] { "1_1", "1" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.,1", new string[] { "1_a", "1" });
        // ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1.,a", new string[] { "1", "a" });
        // (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1.,a", new string[] { "1_1", "a" });
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a.,a", new string[] { "1_a", "a" });
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,:1", new string[] { "1", "1" });
        // (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,:1", new string[] { "1_1", "1" });
        // COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,:1", new string[] { "1_a", "1" });
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,:a", new string[] { "1", "a" });
        // (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,:a", new string[] { "1_1", "a" });
        // COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,:a", new string[] { "1_a", "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,.1", new string[] { "1", "1" });
        // (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,.1", new string[] { "1_1", "1" });
        // FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,.1", new string[] { "1_a", "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,.a", new string[] { "1", "a" });
        // (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,.a", new string[] { "1_1", "a" });
        // FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,.a", new string[] { "1_a", "a" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,,1", new string[] { "1", "1" });
        // ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,,1", new string[] { "1_1", "1" });
        // COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,,1", new string[] { "1_a", "1" });
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1,,a", new string[] { "1", "a" });
        // ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_1,,a", new string[] { "1_1", "a" });
        // COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "1_a,,a", new string[] { "1_a", "a" });
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a::1", new string[] { "a", "1" });
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1::1", new string[] { "a_1", "1" });
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a::1", new string[] { "a_a", "1" });
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a::a", new string[] { "a", "a" });
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1::a", new string[] { "a_1", "a" });
        // (MidLetter) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a::a", new string[] { "a_a", "a" });
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:.1", new string[] { "a", "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:.1", new string[] { "a_1", "1" });
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:.1", new string[] { "a_a", "1" });
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:.a", new string[] { "a", "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:.a", new string[] { "a_1", "a" });
        // (MidLetter) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:.a", new string[] { "a_a", "a" });
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:,1", new string[] { "a", "1" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:,1", new string[] { "a_1", "1" });
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:,1", new string[] { "a_a", "1" });
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a:,a", new string[] { "a", "a" });
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1:,a", new string[] { "a_1", "a" });
        // (MidLetter) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a:,a", new string[] { "a_a", "a" });
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.:1", new string[] { "a", "1" });
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.:1", new string[] { "a_1", "1" });
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.:1", new string[] { "a_a", "1" });
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.:a", new string[] { "a", "a" });
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.:a", new string[] { "a_1", "a" });
        // (MidNumLet) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.:a", new string[] { "a_a", "a" });
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a..1", new string[] { "a", "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1..1", new string[] { "a_1", "1" });
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a..1", new string[] { "a_a", "1" });
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a..a", new string[] { "a", "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1..a", new string[] { "a_1", "a" });
        // (MidNumLet) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a..a", new string[] { "a_a", "a" });
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.,1", new string[] { "a", "1" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.,1", new string[] { "a_1", "1" });
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.,1", new string[] { "a_a", "1" });
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a.,a", new string[] { "a", "a" });
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1.,a", new string[] { "a_1", "a" });
        // (MidNumLet) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a.,a", new string[] { "a_a", "a" });
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,:1", new string[] { "a", "1" });
        // [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,:1", new string[] { "a_1", "1" });
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,:1", new string[] { "a_a", "1" });
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,:a", new string[] { "a", "a" });
        // [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,:a", new string[] { "a_1", "a" });
        // (MidNum) ÷ [999.0] COLON (MidLetter) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,:a", new string[] { "a_a", "a" });
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,.1", new string[] { "a", "1" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,.1", new string[] { "a_1", "1" });
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,.1", new string[] { "a_a", "1" });
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,.a", new string[] { "a", "a" });
        // [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,.a", new string[] { "a_1", "a" });
        // (MidNum) ÷ [999.0] FULL STOP (MidNumLet) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,.a", new string[] { "a_a", "a" });
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,,1", new string[] { "a", "1" });
        // [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,,1", new string[] { "a_1", "1" });
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] DIGIT ONE (Numeric) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,,1", new string[] { "a_a", "1" });
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a,,a", new string[] { "a", "a" });
        // [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_1,,a", new string[] { "a_1", "a" });
        // (MidNum) ÷ [999.0] COMMA (MidNum) ÷ [999.0] LATIN SMALL LETTER A (ALetter) ÷ [0.3]
        AssertAnalyzesTo(analyzer, "a_a,,a", new string[] { "a_a", "a" });
    }
}