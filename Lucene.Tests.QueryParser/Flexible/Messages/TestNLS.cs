using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Flexible.Messages;

public class TestNLS : LuceneTestCase
{
    public virtual void TestMessageLoading()
    {
        Message invalidSyntax = new MessageImpl(MessagesTestBundle.Q0001E_INVALID_SYNTAX, "XXX");
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.GetDefault().GetLanguage().Equals("ja"))
            AssertEquals("Syntax Error: XXX", invalidSyntax.GetLocalizedMessage(Locale.ENGLISH));
    }

    public virtual void TestMessageLoading_ja()
    {
        Message invalidSyntax = new MessageImpl(MessagesTestBundle.Q0001E_INVALID_SYNTAX, "XXX");
        AssertEquals("構文エラー: XXX", invalidSyntax.GetLocalizedMessage(Locale.JAPANESE));
    }

    public virtual void TestNLSLoading()
    {
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0004E_INVALID_SYNTAX_ESCAPE_UNICODE_TRUNCATION, Locale.ENGLISH);
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.GetDefault().GetLanguage().Equals("ja"))
            AssertEquals("Truncated unicode escape sequence.", message);
        message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0001E_INVALID_SYNTAX, Locale.ENGLISH, "XXX");
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.GetDefault().GetLanguage().Equals("ja"))
            AssertEquals("Syntax Error: XXX", message);
    }

    public virtual void TestNLSLoading_ja()
    {
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0004E_INVALID_SYNTAX_ESCAPE_UNICODE_TRUNCATION, Locale.JAPANESE);
        AssertEquals("切り捨てられたユニコード・エスケープ・シーケンス。", message);
        message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0001E_INVALID_SYNTAX, Locale.JAPANESE, "XXX");
        AssertEquals("構文エラー: XXX", message);
    }

    public virtual void TestNLSLoading_xx_XX()
    {
        Locale locale = new Locale.Builder().SetLanguageTag("xx-XX").Build();
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0004E_INVALID_SYNTAX_ESCAPE_UNICODE_TRUNCATION, locale);
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.GetDefault().GetLanguage().Equals("ja"))
            AssertEquals("Truncated unicode escape sequence.", message);
        message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0001E_INVALID_SYNTAX, locale, "XXX");
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.GetDefault().GetLanguage().Equals("ja"))
            AssertEquals("Syntax Error: XXX", message);
    }

    public virtual void TestMissingMessage()
    {
        Locale locale = Locale.ENGLISH;
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0005E_MESSAGE_NOT_IN_BUNDLE, locale);
        AssertEquals("Message with key:Q0005E_MESSAGE_NOT_IN_BUNDLE and locale: " + locale.ToLanguageTag() + " not found.", message);
    }
}
