using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Util;
public class TestCharTokenizers : BaseTokenStreamTestCase
{
    /*
     * test to read surrogate pairs without loosing the pairing
     * if the surrogate pair is at the border of the internal IO buffer
     */
    public virtual void TestReadSupplementaryChars()
    {
        StringBuilder builder = new StringBuilder();
        // create random input
        int num = 1024 + Random().NextInt(1024);
        num *= RANDOM_MULTIPLIER;
        for (int i = 1; i < num; i++)
        {
            builder.Append("𐐜abc");
            if ((i % 10) == 0)
                builder.Append(" ");
        }

        // internal buffer size is 1024 make sure we have a surrogate pair right at the border
        builder.Insert(1023, "𐐜");
        Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        AssertTokenStreamContents(new LowerCaseFilter(tokenizer), builder.ToString().ToLowerCase(Locale.ROOT).SplitJava(" "));
    }

    /*
     * test to extend the buffer TermAttribute buffer internally. If the internal
     * alg that extends the size of the char array only extends by 1 char and the
     * next char to be filled in is a supplementary codepoint (using 2 chars) an
     * index out of bound exception is triggered.
     */
    public virtual void TestExtendCharBuffer()
    {
        for (int i = 0; i < 40; i++)
        {
            StringBuilder builder = new StringBuilder();
            for (int j = 0; j < 1 + i; j++)
            {
                builder.Append("a");
            }

            builder.Append("𐐜abc");
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
            AssertTokenStreamContents(new LowerCaseFilter(tokenizer), new string[] { builder.ToString().ToLowerCase(Locale.ROOT) });
        }
    }

    /*
     * tests the max word length of 255 - tokenizer will split at the 255 char no matter what happens
     */
    public virtual void TestMaxWordLength()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 255; i++)
        {
            builder.Append("A");
        }

        Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString() + builder.ToString()));
        AssertTokenStreamContents(new LowerCaseFilter(tokenizer), new string[] { builder.ToString().ToLowerCase(Locale.ROOT), builder.ToString().ToLowerCase(Locale.ROOT) });
    }

    /*
     * tests the max word length passed as parameter - tokenizer will split at the passed position char no matter what happens
     */
    public virtual void TestCustomMaxTokenLength()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 100; i++)
        {
            builder.Append("A");
        }

        Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory(), 100);
        // Tricky, passing two copies of the string to the reader....
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString() + builder.ToString()));
        AssertTokenStreamContents(new LowerCaseFilter(tokenizer), new string[] { builder.ToString().ToLowerCase(Locale.ROOT), builder.ToString().ToLowerCase(Locale.ROOT) });
        Exception e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new LetterTokenizer(NewAttributeFactory(), -1)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: -1", e.GetMessage());
        tokenizer = new LetterTokenizer(NewAttributeFactory(), 100);
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString() + builder.ToString()));
        AssertTokenStreamContents(tokenizer, new string[] { builder.ToString(), builder.ToString() });
        // Let's test that we can get a token longer than 255 through.
        builder.SetLength(0);
        for (int i = 0; i < 500; i++)
        {
            builder.Append("Z");
        }

        tokenizer = new LetterTokenizer(NewAttributeFactory(), 500);
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        AssertTokenStreamContents(tokenizer, new string[] { builder.ToString() });
        // Just to be sure what is happening here, token lengths of zero make no sense,
        // Let's try the edge cases, token > I/O buffer (4096)
        builder.SetLength(0);
        for (int i = 0; i < 600; i++)
        {
            // 600 * 8 = 4800 chars.
            builder.Append("aUrOkIjq");
        }

        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new LetterTokenizer(NewAttributeFactory(), 0)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 0", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new LetterTokenizer(NewAttributeFactory(), 10000000)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 10000000", e.GetMessage());
        tokenizer = new LetterTokenizer(NewAttributeFactory(), 4800);
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        AssertTokenStreamContents(new LowerCaseFilter(tokenizer), new string[] { builder.ToString().ToLowerCase(Locale.ROOT) });
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KeywordTokenizer(NewAttributeFactory(), 0)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 0", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KeywordTokenizer(NewAttributeFactory(), 10000000)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 10000000", e.GetMessage());
        tokenizer = new KeywordTokenizer(NewAttributeFactory(), 4800);
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        AssertTokenStreamContents(tokenizer, new string[] { builder.ToString() });
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new LetterTokenizer(NewAttributeFactory(), 0)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 0", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new LetterTokenizer(NewAttributeFactory(), 2000000)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 2000000", e.GetMessage());
        tokenizer = new LetterTokenizer(NewAttributeFactory(), 4800);
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        AssertTokenStreamContents(tokenizer, new string[] { builder.ToString() });
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new WhitespaceTokenizer(NewAttributeFactory(), 0)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 0", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new WhitespaceTokenizer(NewAttributeFactory(), 3000000)));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 3000000", e.GetMessage());
        tokenizer = new WhitespaceTokenizer(NewAttributeFactory(), 4800);
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString()));
        AssertTokenStreamContents(tokenizer, new string[] { builder.ToString() });
    }

    /*
     * tests the max word length of 255 with a surrogate pair at position 255
     */
    public virtual void TestMaxWordLengthWithSupplementary()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 254; i++)
        {
            builder.Append("A");
        }

        builder.Append("𐐜");
        Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader(builder.ToString() + builder.ToString()));
        AssertTokenStreamContents(new LowerCaseFilter(tokenizer), new string[] { builder.ToString().ToLowerCase(Locale.ROOT), builder.ToString().ToLowerCase(Locale.ROOT) });
    }

    public virtual void TestDefinitionUsingMethodReference1()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer Test");
        Tokenizer tokenizer = CharTokenizer.FromSeparatorCharPredicate(Character.IsWhiteSpace);
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "Test" });
    }

    public virtual void TestDefinitionUsingMethodReference2()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer(Test)");
        Tokenizer tokenizer = CharTokenizer.FromTokenCharPredicate(Character.IsLetter);
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "Test" });
    }

    public virtual void TestDefinitionUsingLambda()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer Test Foo");
        Tokenizer tokenizer = CharTokenizer.FromSeparatorCharPredicate(((c) => c == ' ' || Character.IsWhiteSpace(c)));
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "Test", "Foo" });
    }
}