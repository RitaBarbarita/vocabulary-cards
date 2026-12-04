using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    // Editor row of a fill-in-the-blanks block: the full sentence and the word(s) to hide in it.
    public sealed class BoardGapRow
    {
        public TextBox Sentence = new TextBox { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 42 };
        public TextBox Missing = new TextBox { MinWidth = 120 };

        // The stored template ("I paid the [[bill|check]].") and its answers, to keep it as is when untouched.
        public string Original = "";
        public string OriginalAnswers = "";
    }
}
