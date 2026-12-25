namespace Lucene.QueryParsers.Flexible.Messages;

public class MessagesTestBundle : NLS
{
    private static readonly string BundleName = typeof(MessagesTestBundle).GetName();
    private MessagesTestBundle()
    {
    }

    static MessagesTestBundle()
    {
        // register all string ids with NLS class and initialize static string
        // values
        NLS.InitializeMessages(BundleName, typeof(MessagesTestBundle));
    }

    // static string must match the strings in the property files.
    public static string Q0001eInvalidSyntax;
    public static string Q0004eInvalidSyntaxEscapeUnicodeTruncation;
    // this message is missing from the properties file
    public static string Q0005eMessageNotInBundle;
}
