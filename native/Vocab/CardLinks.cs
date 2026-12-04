using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vocab
{
    // A place in a text where a card's word seems to occur. Only a suggestion: nothing is linked
    // until the user accepts it, and a suggestion is never saved.
    public sealed class CardSuggestion
    {
        public int Start;
        public int Length;
        public string CardId;
        public string Word;      // the card's word or phrase, for the tooltip
        public string Fragment;  // the text as it is written ("puts it off")

        public string IgnoreKey
        {
            get { return CardLinks.IgnoreKey(CardId, Fragment); }
        }
    }

    // Linking pieces of board text to vocabulary cards, and finding likely places to link.
    public static class CardLinks
    {
        private static readonly Regex Word = new Regex("[\\p{L}\\p{N}](?:[\\p{L}\\p{N}'’-]*[\\p{L}\\p{N}])?");

        // Placeholders in dictionary phrases: "put sth off" also matches "put it off" and "put the meeting off".
        private static readonly HashSet<string> Placeholders = new HashSet<string>
        {
            "sb", "sth", "smb", "smth", "sbd", "someone", "somebody", "something", "one's", "oneself", "smbd"
        };

        // Very common short words that would light up every sentence.
        private static readonly HashSet<string> TooCommon = new HashSet<string>
        {
            "the", "and", "for", "but", "you", "are", "was", "not", "all", "can", "has", "had", "her", "his",
            "its", "our", "she", "him", "who", "how", "why", "too", "any", "may", "own", "out", "off"
        };

        private static readonly Dictionary<string, string[]> Irregular = BuildIrregular();

        public static string IgnoreKey(string cardId, string fragment)
        {
            return cardId + "|" + (fragment ?? "").Trim().ToLowerInvariant();
        }

        // ---- suggestions ----

        private sealed class Pattern
        {
            public string CardId;
            public string Word;
            public List<HashSet<string>> Parts;  // null part = placeholder (any 1-3 words)
        }

        private static List<Pattern> patterns;
        private static Dictionary<string, List<Pattern>> byFirstWord;
        private static object patternsFor;
        private static int patternsRevision = -1;
        private static int patternsCount = -1;

        // Patterns are rebuilt only when the cards change, and indexed by every form of their first word,
        // so a text is checked word by word instead of card by card (fast with thousands of cards).
        private static Dictionary<string, List<Pattern>> PatternsOf(IList<Card> cards, int revision)
        {
            if (patterns != null && ReferenceEquals(patternsFor, cards) && patternsRevision == revision && patternsCount == cards.Count)
                return byFirstWord;
            var result = new List<Pattern>();
            foreach (var card in cards)
            {
                foreach (string alternative in Alternatives(card.english))
                {
                    var tokens = Word.Matches(alternative).Cast<Match>().Select(m => m.Value.ToLowerInvariant().Replace('’', '\'')).ToList();
                    if (tokens.Count > 0 && tokens[0] == "to" && tokens.Count > 1)
                        tokens.RemoveAt(0);
                    if (tokens.Count == 0 || tokens.Count > 6 || Placeholders.Contains(tokens[0]))
                        continue;
                    if (tokens.Count == 1 && (tokens[0].Length < 3 || TooCommon.Contains(tokens[0])))
                        continue;
                    var parts = new List<HashSet<string>>();
                    for (int i = 0; i < tokens.Count; i++)
                    {
                        if (Placeholders.Contains(tokens[i]))
                            parts.Add(null);
                        else if (i == 0)
                            parts.Add(Forms(tokens[i]));
                        else
                            parts.Add(new HashSet<string> { tokens[i], tokens[i] + "s", tokens[i] + "es" });
                    }
                    result.Add(new Pattern { CardId = card.id, Word = card.english, Parts = parts });
                }
            }
            var index = new Dictionary<string, List<Pattern>>();
            foreach (var pattern in result)
            {
                foreach (string form in pattern.Parts[0])
                {
                    List<Pattern> list;
                    if (!index.TryGetValue(form, out list))
                        index[form] = list = new List<Pattern>();
                    list.Add(pattern);
                }
            }
            patterns = result;
            byFirstWord = index;
            patternsFor = cards;
            patternsRevision = revision;
            patternsCount = cards.Count;
            return byFirstWord;
        }

        // "In \ On \ At", "colour / color", "tend (to)" -> separate alternatives without the brackets.
        private static IEnumerable<string> Alternatives(string english)
        {
            string text = Regex.Replace(english ?? "", "\\([^)]*\\)", " ");
            return text.Split(new[] { '/', '\\', ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(a => a.Trim())
                .Where(a => a.Length > 0);
        }

        // Places in text where a card's word or phrase occurs. Already linked pieces and suggestions
        // the user turned down are left out; overlapping finds keep the longest phrase.
        public static List<CardSuggestion> Suggest(string text, List<BoardRun> runs, IList<Card> cards, int revision, ICollection<string> ignored)
        {
            var found = new List<CardSuggestion>();
            if (string.IsNullOrWhiteSpace(text) || cards == null || cards.Count == 0)
                return found;

            var linked = LinkedRanges(runs);
            var words = Word.Matches(text).Cast<Match>().ToList();
            var lower = words.Select(w => w.Value.ToLowerInvariant().Replace('’', '\'')).ToList();
            var index = PatternsOf(cards, revision);

            // Every match first; then the longest phrases win where matches overlap ("put off" over "put").
            var candidates = new List<Tuple<int, int, Pattern>>();
            for (int i = 0; i < words.Count; i++)
            {
                List<Pattern> starting;
                if (!index.TryGetValue(lower[i], out starting))
                    continue;
                foreach (var pattern in starting)
                {
                    int end;
                    if (MatchAt(pattern.Parts, lower, i, out end))
                        candidates.Add(Tuple.Create(i, end, pattern));
                }
            }
            var taken = new bool[text.Length];
            foreach (var candidate in candidates.OrderByDescending(c => c.Item3.Parts.Count).ThenByDescending(c => c.Item2 - c.Item1).ThenBy(c => c.Item1))
            {
                int start = words[candidate.Item1].Index;
                int stop = words[candidate.Item2].Index + words[candidate.Item2].Length;
                bool overlaps = false;
                for (int k = start; k < stop && !overlaps; k++)
                    overlaps = taken[k];
                if (overlaps || linked.Any(r => start < r.Item2 && stop > r.Item1))
                    continue;
                var suggestion = new CardSuggestion
                {
                    Start = start,
                    Length = stop - start,
                    CardId = candidate.Item3.CardId,
                    Word = candidate.Item3.Word,
                    Fragment = text.Substring(start, stop - start)
                };
                if (ignored != null && ignored.Contains(suggestion.IgnoreKey))
                    continue;
                for (int k = start; k < stop; k++)
                    taken[k] = true;
                found.Add(suggestion);
            }
            return found.OrderBy(s => s.Start).ToList();
        }

        // Pattern parts are matched word by word. A placeholder takes 1-3 words; after the first word
        // (usually a verb) up to two other words may come in between: "put it off", "take the day off".
        private static bool MatchAt(List<HashSet<string>> parts, List<string> words, int start, out int end)
        {
            end = -1;
            if (parts[0] == null || !parts[0].Contains(words[start]))
                return false;
            return MatchRest(parts, 1, words, start, out end);
        }

        private static bool MatchRest(List<HashSet<string>> parts, int part, List<string> words, int last, out int end)
        {
            end = last;
            if (part == parts.Count)
                return true;
            if (parts[part] == null)
            {
                for (int take = 1; take <= 3 && last + take < words.Count; take++)
                {
                    if (part + 1 == parts.Count)
                    {
                        end = last + take;
                        return true;
                    }
                    if (MatchRest(parts, part + 1, words, last + take, out end))
                        return true;
                }
                return false;
            }
            int maxGap = part == 1 && parts.Count <= 3 ? 2 : 0;
            for (int gap = 0; gap <= maxGap; gap++)
            {
                int at = last + 1 + gap;
                if (at >= words.Count)
                    break;
                if (parts[part].Contains(words[at]) && MatchRest(parts, part + 1, words, at, out end))
                    return true;
            }
            return false;
        }

        private static List<Tuple<int, int>> LinkedRanges(List<BoardRun> runs)
        {
            var ranges = new List<Tuple<int, int>>();
            if (runs == null)
                return ranges;
            int at = 0;
            foreach (var run in runs)
            {
                int length = (run.text ?? "").Length;
                if (!string.IsNullOrEmpty(run.card))
                    ranges.Add(Tuple.Create(at, at + length));
                at += length;
            }
            return ranges;
        }

        // Forms of an English word: tend -> tends, tended, tending; try -> tries, tried; go -> went, gone.
        public static HashSet<string> Forms(string word)
        {
            var forms = new HashSet<string> { word };
            string[] irregular;
            if (Irregular.TryGetValue(word, out irregular))
                forms.UnionWith(irregular);
            if (word.Length < 3)
                return forms;

            char last = word[word.Length - 1];
            bool vowelBefore = word.Length >= 2 && "aeiou".IndexOf(word[word.Length - 2]) >= 0;
            if (last == 'y' && !vowelBefore)
            {
                string stem = word.Substring(0, word.Length - 1);
                forms.UnionWith(new[] { stem + "ies", stem + "ied", word + "ing" });
            }
            else if (last == 'e')
            {
                string stem = word.Substring(0, word.Length - 1);
                forms.UnionWith(new[] { word + "s", word + "d", stem + "ing" });
            }
            else if (word.EndsWith("s") || word.EndsWith("x") || word.EndsWith("z") || word.EndsWith("ch") || word.EndsWith("sh"))
            {
                forms.UnionWith(new[] { word + "es", word + "ed", word + "ing" });
            }
            else
            {
                forms.UnionWith(new[] { word + "s", word + "ed", word + "ing" });
                // stop -> stopped, stopping (short words ending consonant-vowel-consonant)
                bool doubles = word.Length <= 4 && "aeiou".IndexOf(last) < 0 && "wxy".IndexOf(last) < 0
                    && "aeiou".IndexOf(word[word.Length - 2]) >= 0 && "aeiou".IndexOf(word[word.Length - 3]) < 0;
                if (doubles)
                    forms.UnionWith(new[] { word + last + "ed", word + last + "ing" });
            }
            return forms;
        }

        private static Dictionary<string, string[]> BuildIrregular()
        {
            string table =
                "be:am,is,are,was,were,been,being;have:has,had,having;do:does,did,done,doing;go:goes,went,gone,going;" +
                "get:gets,got,gotten,getting;make:makes,made,making;take:takes,took,taken,taking;put:puts,putting;" +
                "come:comes,came,coming;give:gives,gave,given,giving;see:sees,saw,seen,seeing;know:knows,knew,known,knowing;" +
                "think:thinks,thought,thinking;tell:tells,told,telling;find:finds,found,finding;leave:leaves,left,leaving;" +
                "feel:feels,felt,feeling;bring:brings,brought,bringing;begin:begins,began,begun,beginning;keep:keeps,kept,keeping;" +
                "hold:holds,held,holding;write:writes,wrote,written,writing;stand:stands,stood,standing;run:runs,ran,running;" +
                "set:sets,setting;fall:falls,fell,fallen,falling;break:breaks,broke,broken,breaking;speak:speaks,spoke,spoken,speaking;" +
                "choose:chooses,chose,chosen,choosing;catch:catches,caught,catching;buy:buys,bought,buying;pay:pays,paid,paying;" +
                "meet:meets,met,meeting;lead:leads,led,leading;send:sends,sent,sending;build:builds,built,building;" +
                "spend:spends,spent,spending;cut:cuts,cutting;let:lets,letting;lose:loses,lost,losing;sell:sells,sold,selling;" +
                "teach:teaches,taught,teaching;understand:understands,understood,understanding;win:wins,won,winning;" +
                "wear:wears,wore,worn,wearing;rise:rises,rose,risen,rising;drive:drives,drove,driven,driving;eat:eats,ate,eaten,eating;" +
                "drink:drinks,drank,drunk,drinking;throw:throws,threw,thrown,throwing;grow:grows,grew,grown,growing;" +
                "draw:draws,drew,drawn,drawing;fly:flies,flew,flown,flying;forget:forgets,forgot,forgotten,forgetting;" +
                "hide:hides,hid,hidden,hiding;ride:rides,rode,ridden,riding;shake:shakes,shook,shaken,shaking;" +
                "steal:steals,stole,stolen,stealing;wake:wakes,woke,woken,waking;lay:lays,laid,laying;lie:lies,lay,lain,lying;" +
                "mean:means,meant,meaning;read:reads,reading;seek:seeks,sought,seeking;sit:sits,sat,sitting;sleep:sleeps,slept,sleeping;" +
                "stick:sticks,stuck,sticking;strike:strikes,struck,striking;swear:swears,swore,sworn,swearing;tear:tears,tore,torn,tearing;" +
                "show:shows,showed,shown,showing;hear:hears,heard,hearing;say:says,said,saying;become:becomes,became,becoming;" +
                "fight:fights,fought,fighting;hang:hangs,hung,hanging;light:lights,lit,lighting;deal:deals,dealt,dealing;" +
                "bear:bears,bore,borne,bearing";
            var result = new Dictionary<string, string[]>();
            foreach (string entry in table.Split(';'))
            {
                var parts = entry.Split(':');
                if (parts.Length == 2 && !parts[0].Contains(" "))
                    result[parts[0]] = parts[1].Split(',');
            }
            return result;
        }

        // ---- changing runs ----

        // Links text[start, start+length) to a card: runs are split at the edges, formatting is kept.
        public static List<BoardRun> Link(List<BoardRun> runs, string plain, int start, int length, string cardId)
        {
            return SetCard(runs, plain, start, length, cardId);
        }

        // Removes the link from the run(s) covering text[start, start+length).
        public static List<BoardRun> Unlink(List<BoardRun> runs, string plain, int start, int length)
        {
            return SetCard(runs, plain, start, length, null);
        }

        private static List<BoardRun> SetCard(List<BoardRun> runs, string plain, int start, int length, string cardId)
        {
            var source = BoardRich.Effective(runs, plain);
            var result = new List<BoardRun>();
            int at = 0;
            int stop = start + length;
            foreach (var run in source)
            {
                string text = run.text ?? "";
                int runStart = at, runEnd = at + text.Length;
                at = runEnd;
                if (runEnd <= start || runStart >= stop)
                {
                    result.Add(run.With(text));
                    continue;
                }
                int a = Math.Max(start, runStart) - runStart;
                int b = Math.Min(stop, runEnd) - runStart;
                if (a > 0)
                    result.Add(run.With(text.Substring(0, a)));
                var middle = run.With(text.Substring(a, b - a));
                middle.card = cardId;
                result.Add(middle);
                if (b < text.Length)
                    result.Add(run.With(text.Substring(b)));
            }
            return BoardRich.Merge(result);
        }

        // Card links whose card no longer exists become plain text (the text itself stays).
        public static List<BoardRun> DropMissing(List<BoardRun> runs, Func<string, bool> exists)
        {
            if (runs == null)
                return null;
            var result = runs.Select(r => r.With(r.text)).ToList();
            foreach (var run in result)
            {
                if (!string.IsNullOrEmpty(run.card) && !exists(run.card))
                    run.card = null;
            }
            return BoardRich.Merge(result);
        }

        // Where a run starts in the plain text.
        public static int OffsetOf(List<BoardRun> runs, BoardRun target)
        {
            int at = 0;
            foreach (var run in runs)
            {
                if (ReferenceEquals(run, target))
                    return at;
                at += (run.text ?? "").Length;
            }
            return -1;
        }
    }
}
