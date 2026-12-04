using System.Collections.Generic;

namespace Vocab
{
    public sealed class BoardQuestion
    {
        public string text { get; set; }
        public List<string> options { get; set; }
        public string answer { get; set; }

        public BoardQuestion()
        {
            text = "";
            answer = "";
            options = new List<string>();
        }
    }
}
