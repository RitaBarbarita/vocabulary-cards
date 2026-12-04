using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    // Editor row of a "Choose the right form" block: the sentence written correctly,
    // the right form(s) in it and the wrong forms to offer next to them.
    public sealed class BoardFormRow
    {
        public TextBox Sentence = new TextBox { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 42, Tag = "I look forward to seeing you." };
        public TextBox Right = new TextBox { MinWidth = 120, Tag = "seeing" };
        public TextBox Wrong = new TextBox { MinWidth = 120, Tag = "see / to see" };

        // The stored template ("I look forward to {{seeing|see}} you.") and its fields as first shown,
        // to keep the template as is when the row was not touched.
        public string Original = "";
        public string OriginalRight = "";
        public string OriginalWrong = "";
    }
}
