namespace Vocab
{
    // A line in the word picker list.
    public sealed class BoardPickRow
    {
        public Card Card { get; set; }
        public bool Selected { get; set; }

        public string Label
        {
            get { return Card.english + (string.IsNullOrWhiteSpace(Card.russian) ? "" : "  -  " + Card.russian); }
        }
    }
}
