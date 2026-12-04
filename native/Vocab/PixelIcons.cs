using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
    // Built-in pixel icons (16x16, drawn for this app) for block titles and board titles, in the style of
    // the app's own toolbar icons: a 1 px slate outline, warm paper and grey-blue fills, one soft accent.
    // Pixels: . transparent, # outline, w paper, l light grey-blue, m mid grey, o accent (can be recoloured),
    // + light accent, - dark accent.
    // The table below is generated: art/design.py draws the icons into art/icons.txt,
    // art/generate.py copies them here, art/preview.py shows them all.
    public static class PixelIcons
    {
        public static readonly int[] Sizes = { 16, 32, 48 };

        // Accent colours offered for recolouring: the soft tones of the interface (steel blue, sand, sage,
        // dusty rose, slate, lilac) and the pink and yellow of the app's folder icon.
        public static readonly string[] Palette =
        {
            "#8B9DAB", "#B9AA91", "#87998B", "#A1817F", "#56616B", "#B9A2C8", "#E9A9FA", "#E8D48A"
        };

        private sealed class Art
        {
            public string Name;
            public string Category;
            public string Color;
            public string[] Rows;
        }

        private static readonly Art[] All =
        {
            new Art
            {
                Name = "book", Category = "study", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "..###########...",
                    "..#+++++++++##..",
                    "..#+oooooooo##..",
                    "..#+o#####oo##..",
                    "..#+o#lll#oo##..",
                    "..#+o#####oo##..",
                    "..#+oooooooo##..",
                    "..#+oooooooo##..",
                    "..#+oooooooo##..",
                    "..#+oooooooo##..",
                    "..#+oooooooo##..",
                    "..############..",
                    "...#lllllllll#..",
                    "...###########..",
                    "................"
                }
            },
            new Art
            {
                Name = "pencil", Category = "study", Color = "#E8D48A", Rows = new[]
                {
                    "................",
                    "...........##...",
                    "..........#ll#..",
                    ".........#mlll#.",
                    "........#+mmll#.",
                    ".......#++omm#..",
                    "......#++oo-#...",
                    ".....#++oo-#....",
                    "....#++oo-#.....",
                    "....#woo-#......",
                    "...#www-#.......",
                    "...#ww##........",
                    "...###..........",
                    "..#.............",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "cap", Category = "study", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "................",
                    ".......##.......",
                    ".....##oo##.....",
                    "...##oo++oo##...",
                    ".##oooo++oooo##.",
                    "#oooooooooooooo#",
                    ".##oooooooooo##.",
                    "...##oooooo##.l.",
                    "...#-##oo##-#.l.",
                    "...#oo-##-oo#.l.",
                    "...#oooooooo#.l.",
                    "....#oooooo#.###",
                    ".....######..#l#",
                    ".............###",
                    "................"
                }
            },
            new Art
            {
                Name = "bulb", Category = "study", Color = "#E8D48A", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#oooooo#....",
                    "...#oo+ooooo#...",
                    "...#o+wooooo#...",
                    "..#oo+ooooooo#..",
                    "..#oooooooooo#..",
                    "..#oooooooooo#..",
                    "...#oooooooo#...",
                    "...#oooooooo#...",
                    "....##oooo##....",
                    ".....######.....",
                    ".....######.....",
                    ".....#mmmm#.....",
                    ".....######.....",
                    "......####......"
                }
            },
            new Art
            {
                Name = "magnifier", Category = "study", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "....#####.......",
                    "...#wwwww#......",
                    "..#w++wwww#.....",
                    ".#w++wwwwww#....",
                    ".#w+wwwwwww#....",
                    ".#wwwwwwwww#....",
                    ".#wwwwwwwww#....",
                    ".#wwwwwwwww#....",
                    "..#wwwwwww#.....",
                    "...#wwwww#.o#...",
                    "....#####.+oo#..",
                    "..........#+oo#.",
                    "...........#+oo#",
                    "............#+#.",
                    ".............#.."
                }
            },
            new Art
            {
                Name = "question", Category = "study", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#oooooo#....",
                    "...#+owwwwoo#...",
                    "..#+owwoowwoo#..",
                    ".#ooooooowwooo#.",
                    ".#oooooowwoooo#.",
                    ".#ooooowwooooo#.",
                    ".#ooooowwooooo#.",
                    ".#oooooooooooo#.",
                    ".#ooooowwooooo#.",
                    "..#oooowwoooo#..",
                    "...#oooooooo#...",
                    "....#oooooo#....",
                    ".....######.....",
                    "................"
                }
            },
            new Art
            {
                Name = "note", Category = "words", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "...##########...",
                    "...#wwwwwwww#...",
                    "...#wwwwwwww#...",
                    "...#wllllllw#...",
                    "...#wwwwwwww#...",
                    "...#wllllllw#...",
                    "...#wwwwwwww#...",
                    "...#wllllllw#...",
                    "...#wwwwwwww#...",
                    "...#wllllwww#...",
                    "...#wwwww####...",
                    "...#wwwww#++#...",
                    "...#wwwww#++#...",
                    "...##########...",
                    "................"
                }
            },
            new Art
            {
                Name = "speech", Category = "words", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "................",
                    ".##############.",
                    ".#wwwwwwwwwwwo#.",
                    ".#wllllllllllo#.",
                    ".#wwwwwwwwwwwo#.",
                    ".#wllllllllwwo#.",
                    ".#wwwwwwwwwwwo#.",
                    ".#wllllllwwwwo#.",
                    ".#wwwwwwwwwwwo#.",
                    ".###ww#########.",
                    "....#w#.........",
                    "....##..........",
                    "................",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "letter", Category = "words", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    ".##############.",
                    ".#wwwwwwwwwwww#.",
                    ".#wwwwwwwwwwww#.",
                    ".#www###wwwwww#.",
                    ".#ww#ooo#wwwww#.",
                    ".#ww#ooo#wwwww#.",
                    ".#ww#ooo#w###w#.",
                    ".#ww#####www#w#.",
                    ".#ww#www#w###w#.",
                    ".#ww#www#w#w#w#.",
                    ".#ww#www#w###w#.",
                    ".#wwwwwwwwwwww#.",
                    ".#llllllllllll#.",
                    ".##############.",
                    "................"
                }
            },
            new Art
            {
                Name = "globe", Category = "language", Color = "#87998B", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#woooll#....",
                    "...#woooolll#...",
                    "..#wooooolloo#..",
                    ".#looooolllooo#.",
                    ".#llooollllooo#.",
                    ".#llloollllooo#.",
                    ".#lllloolllooo#.",
                    ".#llllooollloo#.",
                    ".#lllllooolloo#.",
                    "..#lllloolllo#..",
                    "...#lllollll#...",
                    "....#llllll#....",
                    ".....######.....",
                    "................"
                }
            },
            new Art
            {
                Name = "chat", Category = "language", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "##########......",
                    "#wwwwwwww#......",
                    "#wllllllw#......",
                    "#wwwwwwww#......",
                    "#wllllwww#......",
                    "#wwwww##########",
                    "##w####oooooooo#",
                    "..##..#o++++++o#",
                    "......#oooooooo#",
                    "......#o++++ooo#",
                    "......#oooooooo#",
                    "......#######o##",
                    "............##..",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "flag", Category = "language", Color = "#A1817F", Rows = new[]
                {
                    "................",
                    "..#l#...........",
                    "..#l##########..",
                    "..#l#+++ooooo#..",
                    "..#l#+++ooooo#..",
                    "..#l#oooooooo#..",
                    "..#l#oooooooo#..",
                    "..#l#oooooooo#..",
                    "..#l##########..",
                    "..#l#...........",
                    "..#l#...........",
                    "..#l#...........",
                    "..#l#...........",
                    "..#l#...........",
                    "..#l#...........",
                    ".#####.........."
                }
            },
            new Art
            {
                Name = "monitor", Category = "computer", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    ".##############.",
                    ".#llllllllllll#.",
                    ".#l##########l#.",
                    ".#l#++oooooo#l#.",
                    ".#l#+ooooooo#l#.",
                    ".#l#oooooooo#l#.",
                    ".#l#oooooooo#l#.",
                    ".#l#oooooooo#l#.",
                    ".#l##########l#.",
                    ".#llllllllllll#.",
                    ".##############.",
                    "......#ll#......",
                    "....########....",
                    "....########....",
                    "................"
                }
            },
            new Art
            {
                Name = "window", Category = "computer", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "################",
                    "#oooooooooooooo#",
                    "#oooooooooowowo#",
                    "#oooooooooooooo#",
                    "################",
                    "#wwwwwwwwwwwwww#",
                    "#wlllllllwwwwww#",
                    "#wwwwwwwwwwwwww#",
                    "#wllllllllllwww#",
                    "#wwwwwwwwwwwwww#",
                    "#wlllllwwwwwwww#",
                    "#wwwwwwwwwwwwww#",
                    "#wwwwwwwwwwwwww#",
                    "################",
                    "................"
                }
            },
            new Art
            {
                Name = "terminal", Category = "computer", Color = "#56616B", Rows = new[]
                {
                    "................",
                    "################",
                    "#llllllllllllll#",
                    "#llllllllllllll#",
                    "################",
                    "#oooooooooooooo#",
                    "#oooooooooooooo#",
                    "#oowooooooooooo#",
                    "#ooowoooooooooo#",
                    "#oowoowwwwwoooo#",
                    "#oooooooooooooo#",
                    "#oooooooooooooo#",
                    "#oooooooooooooo#",
                    "#oooooooooooooo#",
                    "################",
                    "................"
                }
            },
            new Art
            {
                Name = "floppy", Category = "computer", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    ".#############..",
                    ".#oo#lllool#oo#.",
                    ".#oo#lllool#oo#.",
                    ".#oo#lllool#oo#.",
                    ".#oo#lllool#oo#.",
                    ".#oo########oo#.",
                    ".#oooooooooooo#.",
                    ".#oooooooooooo#.",
                    ".#o##########o#.",
                    ".#o#wwwwwwww#o#.",
                    ".#o#wllllllw#o#.",
                    ".#o#wwwwwwww#o#.",
                    ".#o#wwwwwwww#o#.",
                    ".##############.",
                    "................"
                }
            },
            new Art
            {
                Name = "lock", Category = "security", Color = "#B9AA91", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#llllll#....",
                    "....#l....l#....",
                    "....#l....l#....",
                    "....#l....l#....",
                    "....#l....l#....",
                    "..############..",
                    "..#++++++++++#..",
                    "..#oooooooooo#..",
                    "..#oooo##oooo#..",
                    "..#oooo##oooo#..",
                    "..#oooo#ooooo#..",
                    "..#oooooooooo#..",
                    "..############..",
                    "................"
                }
            },
            new Art
            {
                Name = "key", Category = "security", Color = "#B9AA91", Rows = new[]
                {
                    "................",
                    "................",
                    "................",
                    "................",
                    "..####..........",
                    ".#o+oo#.........",
                    "#o+oooo#########",
                    "#oo##ooo+++++++#",
                    "#oo##oooooooooo#",
                    "#oooooo####o##o#",
                    ".#oooo#...##.##.",
                    "..####....##.##.",
                    ".............##.",
                    "................",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "shield", Category = "security", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    "..############..",
                    "..#+++++ooooo#..",
                    "..#+++++ooooo#..",
                    "..#+++++ooooo#..",
                    "..#+++++ooooo#..",
                    "..#+++++ooooo#..",
                    "..#+++++ooooo#..",
                    "..#+++++ooooo#..",
                    "...#++++oooo#...",
                    "....#+++ooo#....",
                    ".....#++oo#.....",
                    "......#+o#......",
                    ".......##.......",
                    ".......##.......",
                    "................"
                }
            },
            new Art
            {
                Name = "eye", Category = "security", Color = "#87998B", Rows = new[]
                {
                    "................",
                    "................",
                    "................",
                    "................",
                    ".....######.....",
                    "...##w####w##...",
                    "..#ww#+ooo#ww#..",
                    "##www#o##o#www##",
                    "##www#o##o#www##",
                    "..#ww#oooo#ww#..",
                    "...##w####w##...",
                    ".....######.....",
                    "................",
                    "................",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "bug", Category = "security", Color = "#87998B", Rows = new[]
                {
                    "................",
                    ".....#....#.....",
                    "......#..#......",
                    ".....######.....",
                    ".....#llll#.....",
                    ".....#llll#.....",
                    "....########....",
                    ".####ooo#oo####.",
                    "...#oooo#ooo#...",
                    "...#oo+o#o+o#...",
                    ".###oooo#ooo###.",
                    "....#o+o#o+#....",
                    "....#ooo#oo#....",
                    ".##..######..##.",
                    "........#.......",
                    "................"
                }
            },
            new Art
            {
                Name = "clock", Category = "time", Color = "#8B9DAB", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#oowwoo#....",
                    "...#owwllwwo#...",
                    "..#owww#wwwwo#..",
                    ".#owwww#wwwwwo#.",
                    ".#owwww#wwwwwo#.",
                    ".#wlwww#wwwwlw#.",
                    ".#wlwww####wlw#.",
                    ".#owwwwwwwwwwo#.",
                    ".#owwwwwwwwwwo#.",
                    "..#owwwwwwwwo#..",
                    "...#owwllwwo#...",
                    "....#oowwoo#....",
                    ".....######.....",
                    "................"
                }
            },
            new Art
            {
                Name = "hourglass", Category = "time", Color = "#B9AA91", Rows = new[]
                {
                    "................",
                    "..############..",
                    "..############..",
                    "...#wwwwwwww#...",
                    "....#++++++#....",
                    ".....#++++#.....",
                    "......#ww#......",
                    ".......##.......",
                    ".......++.......",
                    "......#ww#......",
                    ".....#++++#.....",
                    "....#++++++#....",
                    "...#wwwwwwww#...",
                    "..############..",
                    "..############..",
                    "................"
                }
            },
            new Art
            {
                Name = "calendar", Category = "time", Color = "#A1817F", Rows = new[]
                {
                    "................",
                    "....#......#....",
                    ".##############.",
                    ".#oo#oooooo#oo#.",
                    ".#oooooooooooo#.",
                    ".#oooooooooooo#.",
                    ".##############.",
                    ".#wwwwwwwwwwww#.",
                    ".#wlwlwlwlwlww#.",
                    ".#wwwwwwwwwwww#.",
                    ".#wlwlwlwoolww#.",
                    ".#wwwwwwwwwwww#.",
                    ".#wlwlwlwlwlww#.",
                    ".#wwwwwwwwwwww#.",
                    ".##############.",
                    "................"
                }
            },
            new Art
            {
                Name = "house", Category = "places", Color = "#A1817F", Rows = new[]
                {
                    "................",
                    ".......##.......",
                    "......#oo#......",
                    ".....#oooo#.....",
                    "....#oooooo#....",
                    "...#oooooooo#...",
                    "..#oooooooooo#..",
                    ".##############.",
                    "..#wwwwwwwwww#..",
                    "..#w###ww###w#..",
                    "..#w#l#ww#o#w#..",
                    "..#w###ww#o#w#..",
                    "..#wwwwww#o#w#..",
                    "..#wwwwww#o#w#..",
                    "..############..",
                    "................"
                }
            },
            new Art
            {
                Name = "pin", Category = "places", Color = "#A1817F", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#oooooo#....",
                    "...#o+oooooo#...",
                    "...#+o####oo#...",
                    "...#oo#ww#oo#...",
                    "...#oo#ww#oo#...",
                    "...#oo####oo#...",
                    "...#oooooooo#...",
                    "....#oooooo#....",
                    "....#oooooo#....",
                    ".....#oooo#.....",
                    "......#oo#......",
                    ".......##.......",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "heart", Category = "emotions", Color = "#A1817F", Rows = new[]
                {
                    "................",
                    "................",
                    "..####....####..",
                    ".#oooo#..#oooo#.",
                    "#o++ooo##oooooo#",
                    "#o+oooooooooooo#",
                    "#oooooooooooooo#",
                    ".#oooooooooooo#.",
                    "..#oooooooooo#..",
                    "...#oooooooo#...",
                    "....#oooooo#....",
                    ".....#oooo#.....",
                    "......#oo#......",
                    ".......##.......",
                    "................",
                    "................"
                }
            },
            new Art
            {
                Name = "star", Category = "emotions", Color = "#B9AA91", Rows = new[]
                {
                    "................",
                    ".......##.......",
                    "......#oo#......",
                    "......#oo#......",
                    ".....#oooo#.....",
                    "######o++o######",
                    "#oooooo++oooooo#",
                    ".#oooooooooooo#.",
                    "..#oooooooooo#..",
                    "...#oooooooo#...",
                    "...#oooooooo#...",
                    "..#oooo##oooo#..",
                    "..#ooo#..#ooo#..",
                    ".#oo##....##oo#.",
                    ".###........###.",
                    "................"
                }
            },
            new Art
            {
                Name = "smile", Category = "emotions", Color = "#E8D48A", Rows = new[]
                {
                    "................",
                    ".....######.....",
                    "....#oooooo#....",
                    "...#+ooooooo#...",
                    "..#+ooooooooo#..",
                    ".#ooo#oooo#ooo#.",
                    ".#ooo#oooo#ooo#.",
                    ".#oooooooooooo#.",
                    ".#oooooooooooo#.",
                    ".#oo#oooooo#oo#.",
                    ".#ooo#oooo#ooo#.",
                    "..#ooo####ooo#..",
                    "...#oooooooo#...",
                    "....#oooooo#....",
                    ".....######.....",
                    "................"
                }
            }
        };

        private static readonly Dictionary<string, Art> byName = All.ToDictionary(a => a.Name);
        private static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();

        public static readonly string[] Categories = All.Select(a => a.Category).Distinct().ToArray();

        public static IEnumerable<string> InCategory(string category)
        {
            return All.Where(a => a.Category == category).Select(a => a.Name);
        }

        public static IEnumerable<string> Names
        {
            get { return All.Select(a => a.Name); }
        }

        public static bool Exists(string name)
        {
            return name != null && byName.ContainsKey(name);
        }

        public static bool ValidColor(string color)
        {
            Color parsed;
            return TryParse(color, out parsed);
        }

        public static string DefaultColor(string name)
        {
            return Exists(name) ? byName[name].Color : "#8B9DAB";
        }

        public static string CategoryName(string category)
        {
            switch (category)
            {
                case "study": return "Study";
                case "words": return "Words";
                case "language": return "Language";
                case "computer": return "Computer";
                case "security": return "Security";
                case "time": return "Time";
                case "places": return "Places";
                case "emotions": return "Emotions";
                default: return category;
            }
        }

        // color: "#RRGGBB" or "" for the icon's own colour. size: 16, 32 or 48 (other values give 16).
        public static BitmapSource Bitmap(string name, string color, int size)
        {
            if (!Exists(name))
                return null;
            var art = byName[name];
            Color main;
            if (!TryParse(color, out main))
                TryParse(art.Color, out main);
            int scale = Sizes.Contains(size) ? size / 16 : 1;
            string key = name + "|" + main + "|" + scale;
            BitmapSource cached;
            if (cache.TryGetValue(key, out cached))
                return cached;

            int side = 16 * scale;
            var pixels = new byte[side * side * 4];
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    Color? c = PixelColor(art.Rows[y][x], main);
                    if (c == null)
                        continue;
                    for (int dy = 0; dy < scale; dy++)
                    {
                        for (int dx = 0; dx < scale; dx++)
                        {
                            int at = ((y * scale + dy) * side + x * scale + dx) * 4;
                            pixels[at] = c.Value.B;
                            pixels[at + 1] = c.Value.G;
                            pixels[at + 2] = c.Value.R;
                            pixels[at + 3] = 255;
                        }
                    }
                }
            }
            var bitmap = BitmapSource.Create(side, side, 96, 96, PixelFormats.Bgra32, null, pixels, side * 4);
            bitmap.Freeze();
            cache[key] = bitmap;
            return bitmap;
        }

        public static Image Image(string name, string color, int size)
        {
            int shown = Sizes.Contains(size) ? size : 16;
            var image = new Image
            {
                Source = Bitmap(name, color, shown),
                Width = shown,
                Height = shown,
                Stretch = Stretch.None,
                SnapsToDevicePixels = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            return image;
        }

        private static readonly Color Slate = Color.FromRgb(0x56, 0x61, 0x6B);
        private static readonly Color Paper = Color.FromRgb(0xF4, 0xF3, 0xEF);

        private static Color? PixelColor(char code, Color main)
        {
            switch (code)
            {
                case '#': return Slate;
                case 'w': return Paper;
                case 'l': return Color.FromRgb(0xBA, 0xC1, 0xC6);
                case 'm': return Color.FromRgb(0x8B, 0x93, 0x99);
                case 'o': return main;
                case '+': return Mix(main, Paper, 0.5);
                case '-': return Mix(main, Slate, 0.35);
                default: return null;
            }
        }

        private static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static bool TryParse(string text, out Color color)
        {
            color = Colors.Black;
            if (text == null || text.Length != 7 || text[0] != '#')
                return false;
            int value;
            if (!int.TryParse(text.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out value))
                return false;
            color = Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
            return true;
        }

        public static Color Parse(string text, Color fallback)
        {
            Color color;
            return TryParse(text, out color) ? color : fallback;
        }
    }
}
