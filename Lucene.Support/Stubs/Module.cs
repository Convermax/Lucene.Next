namespace Lucene.Support;

public class Module
{
    public ModuleLayer GetLayer()
    {
        throw new NotImplementedException();
    }

    public bool IsNamed()
    {
        throw new NotImplementedException();
    }

    public Stream GetResourceAsStream(string name)
    {
        throw new NotImplementedException();
    }

    public bool CanRead(Module module)
    {
        throw new NotImplementedException();
    }

    public Module AddReads()
    {
        throw new NotImplementedException();
    }
}
