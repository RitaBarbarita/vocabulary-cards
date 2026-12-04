namespace Vocab
{
    // A piece of formatted text.
    public sealed class BoardRun
    {
        public string text { get; set; }
        public bool bold { get; set; }
        public bool italic { get; set; }
        public bool underline { get; set; }

        // 0 = none, 1..5 = one of the highlight colours (see Highlights).
        public int highlight { get; set; }

        // Id of the vocabulary card this piece of text is linked to; null or "" = not linked.
        // The text can be any form of the word ("tends", "put it off"): the link is by id, not by spelling.
        public string card { get; set; }

        public bool SameFormat(BoardRun other)
        {
            return bold == other.bold && italic == other.italic && underline == other.underline
                && highlight == other.highlight && (card ?? "") == (other.card ?? "");
        }

        public BoardRun With(string value)
        {
            return new BoardRun { text = value, bold = bold, italic = italic, underline = underline, highlight = highlight, card = card };
        }
    }
}
