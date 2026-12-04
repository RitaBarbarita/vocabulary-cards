using System.Collections.Generic;

namespace Vocab
{
    public class UserSettings
    {
        public List<string> customSections { get; set; }
        public List<string> customTopics { get; set; }

        // Width of the list of boards (0 = default).
        public double boardListWidth { get; set; }

        public UserSettings()
        {
            customSections = new List<string>();
            customTopics = new List<string>();
        }
    }
}
