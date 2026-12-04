public sealed class LanguageChoice
{
    public string Code;
    public string Name;
    public string Native;

    public override string ToString()
    {
        return Name == Native ? Name : Name + " — " + Native;
    }
}
