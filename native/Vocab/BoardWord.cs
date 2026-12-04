namespace Vocab
{
    // A word on a board: a copy of the card's text at the time it was added (sourceId = card id).
    public sealed class BoardWord
    {
        public string sourceId { get; set; }
        public string word { get; set; }
        public string translation { get; set; }
        public string explanation { get; set; }

        public static BoardWord From(Card card)
        {
            return new BoardWord
            {
                sourceId = card.id,
                word = card.english,
                translation = card.russian,
                explanation = card.explanation
            };
        }
    }
}
