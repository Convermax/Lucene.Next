namespace System;
public class AccessControlContext
{
    private ProtectionDomain[] protectionDomains;

    public AccessControlContext(ProtectionDomain[] protectionDomains)
    {
        this.protectionDomains = protectionDomains;
    }
}