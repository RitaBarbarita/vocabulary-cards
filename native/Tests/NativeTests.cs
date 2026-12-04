using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Vocab
{
	public static class NativeTests
	{
		private static readonly List<string> checks = new List<string>();

		private static void Check(bool ok, string name)
		{
			if (!ok)
			{
				throw new Exception(name);
			}
			checks.Add(name);
		}

		public static int Run(string root)
		{
			root = Path.GetFullPath(root);
			Directory.CreateDirectory(root);
			string text = Path.Combine(root, "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
			Directory.CreateDirectory(text);
			try
			{
				Store store = new Store(Path.Combine(text, "data"));
				Card c = new Card
				{
					english = "get along with",
					russian = "ладить с кем-либо",
					explanation = "Поддерживать хорошие отношения с человеком. Выражение описывает то, насколько легко люди общаются и понимают друг друга.",
					example = "1. I get along with my neighbours.\n2. Do you get along with your new classmates?\n3. We have always got along well.",
					synonyms = "be on good terms with; have a good relationship with",
					antonyms = "clash with; be at odds with",
					grammar = "get along with + person\nI get along well with my colleagues.",
					level = "B1",
					status = "learning",
					favorite = true,
					sections = new List<string> { "Phrasal Verbs" },
					topics = new List<string> { "Relationships" },
					dialogs = new List<Dialogue>
					{
						new Dialogue
						{
							lines = new List<Line>
							{
								new Line
								{
									speaker = "A",
									text = "Do you get along with your new colleagues?"
								},
								new Line
								{
									speaker = "B",
									text = "Yes, we get along really well. They are very friendly."
								}
							}
						}
					}
				};
				store.Data.cards.Add(c);
				store.Data.settings.customTopics.Add("My Topic");
				store.Save();
				Store store2 = new Store(store.Root);
				Check(store2.Data.cards[0].antonyms == c.antonyms && store2.Data.cards[0].favorite && store2.Data.cards[0].createdAt == c.createdAt, "Cards, antonyms, metadata and dialogues survive disk reload");
				Check(store2.Topics().Contains("My Topic"), "Custom categories survive disk reload");
				var shape = JsonShape.Problems();
				Check(shape.Count == 0, "Stored types read back on .NET (no case-twin or read-only properties)" + (shape.Count == 0 ? "" : ": " + string.Join("; ", shape)));
				store.Save();
				Check(File.Exists(store.FileName + ".previous"), "Atomic saves keep a previous database revision");
				Check(store.Filter("odds", "B1", "learning", favorite: true, "Phrasal Verbs", "Relationships").Count == 1, "Combined search/category/status/favorite filters include antonyms");
				Check(store.Filter("", "A1", "", favorite: false, "", "").Count == 0, "Filters exclude nonmatching levels");
				List<List<string>> list = Tables.Parse("English\tTranslation\tAntonyms / Opposite\n\"calm\"\t\"спокойный\"\t\"agitated; restless\"\ncalm\tduplicate\t");
				Tables.Import(list, Tables.Map(list[0]), skip: true, store, out var skipped);
				Check(skipped == 1 && store.Data.cards.Count == 2, "Table import maps legacy headers and skips duplicates within the batch");
				Check(store.Data.cards[0].antonyms == "agitated; restless", "Import saves antonyms");
				List<List<string>> list2 = Tables.Parse("Word or Phrase,Explanation\n\"hello, friend\",\"line one\nline two\"");
				Check(list2[1][0] == "hello, friend" && list2[1][1].Contains('\n'), "CSV parsing preserves quoted delimiters and multiline cells");
				string file = Path.Combine(text, "Vocabulary.xlsx");
				Tables.WriteXlsx(file, Tables.Export(store.Data.cards));
				List<List<string>> list3 = Tables.ReadXlsx(file);
				Check(list3.Count == 3 && list3[0][3] == "Antonyms / Opposite" && list3[1][0] == "calm", "Excel export and import round-trip with adjacent antonyms");
				Check(list3[2][4] == c.example, "Excel round-trip preserves multiline examples");
				LanguageChoice languageChoice = SelfTests.Language("de");
				EditorWindow editorWindow = new EditorWindow(store, languageChoice, c);
				ShowOffscreen(editorWindow);
				editorWindow.TextFields["antonyms"].Text = "manual opposite";
				editorWindow.TextFields["grammar"].Text = "Manual grammar";
				editorWindow.Capture();
				Check(editorWindow.Draft.antonyms == "manual opposite" && editorWindow.Draft.id == c.id, "Native editor captures fields while preserving card identity");
				editorWindow.ApplyField("topics", new List<string> { "My Topic" });
				Check(editorWindow.Capture().topics.Contains("My Topic"), "AI category application uses native checkboxes");
				editorWindow.Save();
				Check(new Store(store.Root).Data.cards.First((Card x) => x.id == c.id).antonyms == "manual opposite", "Native editor Save persists edits");
				EditorWindow editorWindow2 = new EditorWindow(store, languageChoice, null);
				ShowOffscreen(editorWindow2);
				Check(editorWindow2.TextFields["antonyms"].Text == "" && editorWindow2.Draft.dialogs.Count == 0, "New native cards do not inherit earlier antonyms or dialogues");
				Screenshot(editorWindow2, Path.Combine(root, "Native-editor.png"));
				editorWindow2.Close();
				int count = store.Data.cards.Count;
				string text2 = Path.Combine(text, "image.png");
				using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Icons.book.png"))
				{
					using (FileStream destination = File.Create(text2))
					{
						stream.CopyTo(destination);
					}
				}
				EditorWindow editorWindow4 = new EditorWindow(store, languageChoice, null);
				ShowOffscreen(editorWindow4);
				editorWindow4.TextFields["english"].Text = "Image card";
				editorWindow4.QueueImages(new string[1] { text2 });
				string id = editorWindow4.Draft.attachments.Single().id;
				Check(!File.Exists(store.ImagePath(id)), "New attachment files are deferred until Save");
				editorWindow4.Save();
				BitmapSource savedPicture = ImageIntake.ReadFile(store.ImagePath(id));
				Check(savedPicture.PixelWidth == 16 && savedPicture.PixelHeight == 16 && new Store(store.Root).Data.cards[0].attachments.Count == 1, "Attachment Save stores the picture as PNG (small pictures keep their size) with its metadata");
				EditorWindow editorWindow5 = new EditorWindow(store, languageChoice, null);
				ShowOffscreen(editorWindow5);
				editorWindow5.QueueImages(new string[1] { text2 });
				string id2 = editorWindow5.Draft.attachments.Single().id;
				editorWindow5.Close();
				Check(!File.Exists(store.ImagePath(id2)) && store.Data.cards.Count == count + 1, "Cancel discards a new card and its pending attachments");
				EditorWindow editorWindow6 = new EditorWindow(store, languageChoice, store.Data.cards[0]);
				ShowOffscreen(editorWindow6);
				editorWindow6.TextFields["english"].Text = "Should not save";
				string english = store.Data.cards[0].english;
				bool flag = false;
				using (File.Open(store.FileName, FileMode.Open, FileAccess.Read, FileShare.None))
				{
					try
					{
						editorWindow6.Save();
					}
					catch (IOException)
					{
						flag = true;
					}
				}
				Check(flag && !editorWindow6.Saved && store.Data.cards[0].english == english && new Store(store.Root).Data.cards[0].english == english, "A failed save preserves the previous database in memory and on disk");
				editorWindow6.Close();
				MainWindow mainWindow = new MainWindow(store, languageChoice);
				ShowOffscreen(mainWindow);
				Screenshot(mainWindow, Path.Combine(root, "Native-interface.png"));
				mainWindow.Switch("table");
				Screenshot(mainWindow, Path.Combine(root, "Native-table.png"));
				mainWindow.Switch("flash");
				Screenshot(mainWindow, Path.Combine(root, "Native-flashcards.png"));
				mainWindow.Width = 680.0;
				mainWindow.Height = 500.0;
				Screenshot(mainWindow, Path.Combine(root, "Native-small-window.png"));
				mainWindow.Close();
				Check(ok: true, "Native cards, table and flashcard screens render without a browser, including a small window");
				FlashPanel flashPanel = new FlashPanel(store);
				flashPanel.Start(shuffle: false);
				flashPanel.Flip();
				flashPanel.Answer("known");
				Check(new Store(store.Root).Data.cards[0].status == "known", "Flashcard answers persist learning status");
				Retro.SavePng(CardView.Content(store, c, export: true), Path.Combine(root, "Native-card.png"), 600, 2);
				Card card = c.Copy();
				card.explanation = string.Join("\n", Enumerable.Repeat("Long text remains visible.", 350));
				string text3 = Path.Combine(text, "Long-card.png");
				Retro.SavePng(CardView.Content(store, card, export: true), text3, 600, 2);
				BitmapImage bitmapImage = new BitmapImage(new Uri(text3));
				Check(bitmapImage.PixelHeight > 8000 && bitmapImage.PixelWidth == 1200, "Native PNG export preserves very long cards at the original 1200-pixel width");
				string text4 = Path.Combine(text, "invalid");
				Directory.CreateDirectory(text4);
				string path = Path.Combine(text4, "vocabulary.json");
				File.WriteAllText(path, "{broken}");
				bool flag2 = false;
				try
				{
					new Store(text4);
				}
				catch
				{
					flag2 = true;
				}
				Check(flag2 && File.ReadAllText(path) == "{broken}", "An invalid database is reported without replacing its contents");
				string text5 = Path.Combine(text, "excel-biff8.xls");
				using (Stream stream2 = Assembly.GetExecutingAssembly().GetManifestResourceStream("Fixtures.Excel"))
				{
					using (FileStream destination2 = File.Create(text5))
					{
						stream2.CopyTo(destination2);
					}
				}
				List<List<string>> list4 = Tables.ReadFile(text5);
				Check(list4.Count == 2 && list4[1][0] == "你好" && list4[1][1] == "привет" && list4[1][3] == "再见", "Legacy Excel .xls imports Unicode cells");
				Check(list4[1][2] == string.Concat(Enumerable.Repeat("長い説明 ", 2000)) && list4[1][4] == "12.5", "Legacy Excel handles SST continuations and numeric cells");
				File.WriteAllText(Path.Combine(root, "native-test-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				File.WriteAllText(Path.Combine(root, "last-run.txt"), text);
				return 0;
			}
			catch (Exception ex3)
			{
				File.WriteAllText(Path.Combine(root, "native-test-error.txt"), ex3.ToString());
				return 1;
			}
		}

		public static void ShowOffscreen(Window w)
		{
			w.ShowInTaskbar = false;
			w.WindowStartupLocation = WindowStartupLocation.Manual;
			double left = (w.Top = -32000.0);
			w.Left = left;
			w.Show();
			w.UpdateLayout();
		}

		public static int MigrationTest(string configFile)
		{
			Dictionary<string, string> config = Json.Read<Dictionary<string, string>>(File.ReadAllText(configFile));
			try
			{
				Store store = new Store(config["data"]);
				Task.Run(async () => await Migration.Import(config["profile"], config["html"], store, CancellationToken.None, isolatedTest: true)).GetAwaiter().GetResult();
				Store store2 = new Store(store.Root);
				Card card = store2.Data.cards.Single();
				Check(card.id == "migration-one" && card.english == "你好" && card.favorite && card.status == "known" && card.createdAt == 123, "Migration preserves Unicode cards and metadata");
				Check(card.antonyms == "再见" && card.dialogs.Single().lines.Count == 2, "Migration preserves antonyms and normalises legacy dialogues");
				Check(store2.Topics().Contains("My Topic") && store2.Sections().Contains("My Section"), "Migration preserves custom categories");
				Check(File.ReadAllBytes(store.ImagePath("test-image")).SequenceEqual(File.ReadAllBytes(config["expectedImage"])), "Migration preserves exact image bytes");
				File.WriteAllText(Path.Combine(store.Root, "migration-test-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				return 0;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(config["data"], "migration-error.txt"), ex.ToString());
				return 1;
			}
		}


		public static void Screenshot(Window w, string file)
		{
			w.UpdateLayout();
			FrameworkElement visual = (FrameworkElement)w.Content;
			RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth), (int)Math.Ceiling(w.ActualHeight), 96.0, 96.0, PixelFormats.Pbgra32);
			renderTargetBitmap.Render(visual);
			PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
			pngBitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
			using (FileStream stream = File.Create(file))
			{
				pngBitmapEncoder.Save(stream);
			}
		}
	}
}
