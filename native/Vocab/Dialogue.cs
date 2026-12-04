using System.Collections.Generic;

namespace Vocab
{
    public class Dialogue
    {
        public List<Line> lines { get; set; }

        // Old format: one line per speaker. Read for compatibility, converted by Card.Normalize.
        public string a { get; set; }
        public string b { get; set; }

        public Dialogue()
        {
            lines = new List<Line>();
        }
    }
}
