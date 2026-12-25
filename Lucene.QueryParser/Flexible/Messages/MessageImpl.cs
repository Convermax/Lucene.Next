using System.Globalization;
using System.Text;

namespace Lucene.QueryParsers.Flexible.Messages;

/// <summary>
/// Default implementation of Message interface. For Native Language Support (NLS), system of
/// software internationalization.
/// </summary>
public class MessageImpl : IMessage
{
    private readonly string key;
    private readonly object[] arguments = Array.Empty<object>();

    public MessageImpl(string key)
    {
        this.key = key;
    }

    public MessageImpl(string key, params object[] args) : this(key)
    {
        this.arguments = args;
    }

    public virtual object[] Arguments => this.arguments;

    public virtual string Key => this.key;

    public virtual string LocalizedMessage => GetLocalizedMessage(CultureInfo.CurrentCulture);

    public virtual string GetLocalizedMessage(CultureInfo locale)
    {
        return NLS.GetLocalizedMessage(Key, locale, Arguments);
    }

    public override string ToString()
    {
        object[] args = Arguments;
        StringBuilder sb = new StringBuilder(Key);
        if (args != null)
        {
            for (int i = 0; i < args.Length; i++)
            {
                sb.Append(i == 0 ? " " : ", ").Append(args[i]);
            }
        }

        return sb.ToString();
    }
}
