namespace Vocab
{
    public static class Defaults
    {
        public static readonly string[] Sections =
        {
            "Phrases & Expressions", "Verbs", "Phrasal Verbs", "Idioms", "Slang", "Adjectives", "Nouns", "Adverbs",
            "Prepositions", "Discourse Markers", "Collocations", "Grammar", "Questions", "Answers", "Errors & Traps",
            "Pronunciation", "Mini-Dialogues"
        };

        public static readonly string[] Topics =
        {
            "Studies", "Lesson with a Teacher", "Everyday Communication", "Politeness", "Requests & Commands",
            "Agreement & Refusal", "Opinion & Arguments", "Emotions", "Irritation", "Humor & Irony", "Relationships",
            "Describing People", "Appearance", "Health", "Food", "Home", "Shopping", "Money", "Work", "Travel",
            "Transport", "Time", "Cause & Result", "Secrets & Gossip", "Lies & Truth", "Conflict", "Compliments",
            "Small Talk", "Correspondence", "Books / Writing", "Arts", "Sci-Fi / Space / Science", "Texts & Articles",
            "Video / Subtitles"
        };

        public static readonly string[] Levels = { "", "A1", "A2", "B1", "B2", "C1" };
        public static readonly string[] Registers = { "", "Neutral", "Informal", "Formal", "Rude", "Slang" };
        public static readonly string[] Statuses = { "new", "learning", "known" };

        public static string Status(string code)
        {
            switch (code)
            {
                case "known": return "Known";
                case "learning": return "Learning";
                default: return "New";
            }
        }
    }
}
