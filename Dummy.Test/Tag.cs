namespace J2N;

public class Tag : Attribute
{
    private readonly string value;

    public Tag(string value)
    {
        this.value = value;
    }

    public string Value() => value;
}
