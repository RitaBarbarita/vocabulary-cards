namespace Vocab
{
    // Item of a combo box whose stored value differs from the label shown.
    public sealed class Choice
    {
        public string Value { get; set; }
        public string Label { get; set; }

        public override string ToString()
        {
            return Label ?? "";
        }
    }
}
