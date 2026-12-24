namespace Lucene.Support;

public class AccessControlContext
{
    private ProtectionDomain[] protectionDomains;

    public AccessControlContext(ProtectionDomain[] protectionDomains)
    {
        this.protectionDomains = protectionDomains;
    }
}
