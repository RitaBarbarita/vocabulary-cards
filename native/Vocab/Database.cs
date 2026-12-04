using System.Collections.Generic;

namespace Vocab
{
    public class Database
    {
        public int version { get; set; }
        public List<Card> cards { get; set; }
        public UserSettings settings { get; set; }

        public Database()
        {
            version = 2;
            cards = new List<Card>();
            settings = new UserSettings();
        }
    }
}
