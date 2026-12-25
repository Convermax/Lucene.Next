using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Messages;

public class TestNLS : LuceneTestCase
{
    public virtual void TestMessageLoading()
    {
        IMessage invalidSyntax = new MessageImpl(MessagesTestBundle.Q0001eInvalidSyntax, "XXX");
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.Default.GetLanguage().Equals("ja"))
            AssertEquals("Syntax Error: XXX", invalidSyntax.GetLocalizedMessage(Locale.English));
    }

    public virtual void TestMessageLoading_ja()
    {
        IMessage invalidSyntax = new MessageImpl(MessagesTestBundle.Q0001eInvalidSyntax, "XXX");
        AssertEquals("構文エラー: XXX", invalidSyntax.GetLocalizedMessage(Locale.Japanese));
    }

    public virtual void TestNLSLoading()
    {
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0004eInvalidSyntaxEscapeUnicodeTruncation, Locale.English);
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.Default.GetLanguage().Equals("ja"))
            AssertEquals("Truncated unicode escape sequence.", message);
        message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0001eInvalidSyntax, Locale.English, "XXX");
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.Default.GetLanguage().Equals("ja"))
            AssertEquals("Syntax Error: XXX", message);
    }

    public virtual void TestNLSLoading_ja()
    {
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0004eInvalidSyntaxEscapeUnicodeTruncation, Locale.Japanese);
        AssertEquals("切り捨てられたユニコード・エスケープ・シーケンス。", message);
        message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0001eInvalidSyntax, Locale.Japanese, "XXX");
        AssertEquals("構文エラー: XXX", message);
    }

    public virtual void TestNLSLoading_xx_XX()
    {
        Locale locale = new Locale.Builder().SetLanguageTag("xx-XX").Build();
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0004eInvalidSyntaxEscapeUnicodeTruncation, locale);
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.Default.GetLanguage().Equals("ja"))
            AssertEquals("Truncated unicode escape sequence.", message);
        message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0001eInvalidSyntax, locale, "XXX");
        /*
         * if the default locale is ja, you get ja as a fallback:
         * see ResourceBundle.html#getBundle(java.lang.String, java.util.Locale, java.lang.ClassLoader)
         */
        if (!Locale.Default.GetLanguage().Equals("ja"))
            AssertEquals("Syntax Error: XXX", message);
    }

    public virtual void TestMissingMessage()
    {
        Locale locale = Locale.English;
        string message = NLS.GetLocalizedMessage(MessagesTestBundle.Q0005eMessageNotInBundle, locale);
        AssertEquals("Message with key:Q0005E_MESSAGE_NOT_IN_BUNDLE and locale: " + locale.ToLanguageTag() + " not found.", message);
    }
}
