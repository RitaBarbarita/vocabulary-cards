using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
	public static class Showcase
	{
		public static int Run(string folder)
		{
			RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
			folder = Path.GetFullPath(folder);
			Directory.CreateDirectory(folder);
			try
			{
				Store store = new Store(Path.Combine(folder, "demo-" + Guid.NewGuid().ToString("N")));
				Card card = new Card();
				card.english = "take it with a grain of salt";
				card.russian = "tomarlo con reservas";
				card.explanation = "No creer algo por completo; mantener una actitud un poco escéptica. Se usa cuando la información puede ser exagerada o poco fiable.";
				card.grammar = "take + something + with a grain of salt\nBritish English: take it with a pinch of salt.";
				card.example = "1. Take that rumour with a grain of salt.\n2. I take online reviews with a grain of salt.\n3. You should take his advice with a grain of salt.";
				card.exampleTr = "Toma ese rumor con reservas.";
				card.synonyms = "be sceptical; doubt; question";
				card.antonyms = "believe completely; take at face value";
				card.level = "B2";
				card.register = "Neutral";
				card.status = "learning";
				card.favorite = true;
				card.sections = new List<string> { "Idioms" };
				card.topics = new List<string> { "Lies & Truth" };
				card.dialogs = new List<Dialogue>
				{
					new Dialogue
					{
						lines = new List<Line>
						{
							new Line
							{
								speaker = "A",
								text = "Did you hear that the café is closing?"
							},
							new Line
							{
								speaker = "B",
								text = "I'd take that with a grain of salt. It was busy yesterday."
							}
						}
					}
				};
				Card card2 = card;
				store.Data.cards.Add(card2);
				Add(store, "a breath of fresh air", "un soplo de aire fresco", "Her new ideas are a breath of fresh air.", "B2", "new", "Idioms", "Work");
				Add(store, "get the hang of it", "cogerle el truco", "You'll get the hang of it with a little practice.", "B1", "known", "Phrases & Expressions", "Studies");
				Add(store, "make yourself at home", "siéntete como en casa", "Come in and make yourself at home.", "A2", "known", "Phrases & Expressions", "Politeness");
				Add(store, "look forward to", "tener ganas de", "I'm looking forward to our weekend trip.", "B1", "learning", "Phrasal Verbs", "Travel");
				Add(store, "on the same page", "estar de acuerdo", "Let's make sure we're on the same page.", "B2", "new", "Idioms", "Work");
				Add(store, "better late than never", "más vale tarde que nunca", "You're here at last! Better late than never.", "B1", "known", "Phrases & Expressions", "Everyday Communication");
				Add(store, "break the ice", "romper el hielo", "A friendly question can help break the ice.", "B1", "learning", "Idioms", "Relationships");
				Add(store, "a piece of cake", "pan comido", "The exam was a piece of cake.", "A2", "new", "Idioms", "Studies");
				store.Save();
				LanguageChoice languageChoice = SelfTests.Language("es");
				MainWindow mainWindow = new MainWindow(store, languageChoice);
				mainWindow.Width = 1280.0;
				mainWindow.Height = 790.0;
				MainWindow mainWindow2 = mainWindow;
				NativeTests.ShowOffscreen(mainWindow2);
				Capture(mainWindow2, folder, "01-cards.png", "A little order for every new word.", "Cards, favorites and filters — in a familiar Windows interface.");
				mainWindow2.Switch("table");
				Capture(mainWindow2, folder, "04-table.png", "The whole collection, at a glance.", "Sort your vocabulary and bring it in or out with Excel.");
				mainWindow2.Switch("flash");
				mainWindow2.UpdateLayout();
				FlashPanel flashPanel = Find<FlashPanel>((DependencyObject)mainWindow2.Content);
				flashPanel.Start(shuffle: false);
				flashPanel.Flip();
				Capture(mainWindow2, folder, "05-flashcards.png", "Make the words stick.", "Reveal the answer, check your progress and keep practising.");
				mainWindow2.Close();
				DetailWindow detailWindow = new DetailWindow(store, card2);
				detailWindow.Width = 780.0;
				detailWindow.Height = 690.0;
				DetailWindow detailWindow2 = detailWindow;
				NativeTests.ShowOffscreen(detailWindow2);
				Capture(detailWindow2, folder, "02-details.png", "More than a translation.", "Examples, grammar, dialogues and word connections, together.");
				detailWindow2.Close();
				EditorWindow editorWindow = new EditorWindow(store, languageChoice, card2);
				editorWindow.Width = 800.0;
				editorWindow.Height = 815.0;
				EditorWindow editorWindow2 = editorWindow;
				NativeTests.ShowOffscreen(editorWindow2);
				Capture(editorWindow2, folder, "03-editor.png", "Room for your own understanding.", EditorNote);
				editorWindow2.Close();
				File.WriteAllText(Path.Combine(folder, "screenshots.json"), Json.Write(new
				{
					version = AppInfo.Version,
					contact = "systemfolder.dev@gmail.com",
					images = 5,
					data = "Synthetic demonstration cards"
				}));
				return 0;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(folder, "screenshots-error.txt"), ex.ToString());
				return 1;
			}
		}

		private static void Add(Store store, string word, string translation, string example, string level, string status, string section, string topic)
		{
			store.Data.cards.Add(new Card
			{
				english = word,
				russian = translation,
				example = example,
				level = level,
				status = status,
				register = "Neutral",
				favorite = (word == "look forward to"),
				sections = new List<string> { section },
				topics = new List<string> { topic }
			});
		}

		private static T Find<T>(DependencyObject root) where T : DependencyObject
		{
			if (root is T)
			{
				return (T)root;
			}
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				T val = Find<T>(VisualTreeHelper.GetChild(root, i));
				if (val != null)
				{
					return val;
				}
			}
			return null;
		}

		// Returns the width of the text, so the next piece can follow it.
		private static double Text(DrawingContext drawing, string value, double size, Brush color, double x, double y, bool bold = false)
		{
			Typeface typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
			var text = new FormattedText(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, color, 1.5);
			drawing.DrawText(text, new Point(x, y));
			return text.WidthIncludingTrailingWhitespace;
		}

		private const string EditorNote = "Examples, grammar and dialogues, written your way.";
		private const string Footer = "WINDOWS  ·  FLASHCARDS  ·  BOARDS  ·  YOUR DATA STAYS WITH YOU";

		private static void Capture(Window window, string folder, string name, string heading, string note)
		{
			window.UpdateLayout();
			FrameworkElement visual = (FrameworkElement)window.Content;
			RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * 1.5), (int)Math.Ceiling(window.ActualHeight * 1.5), 144.0, 144.0, PixelFormats.Pbgra32);
			renderTargetBitmap.Render(visual);
			DrawingVisual drawingVisual = new DrawingVisual();
			using (DrawingContext drawingContext = drawingVisual.RenderOpen())
			{
				drawingContext.DrawRectangle(new SolidColorBrush(Color.FromRgb(0, 112, 112)), null, new Rect(0.0, 0.0, 1440.0, 1080.0));
				drawingContext.DrawImage(Retro.Bitmap("app"), new Rect(110.0, 43.0, 32.0, 32.0));
				double titleWidth = Text(drawingContext, AppInfo.Name, 29.0, Brushes.White, 156.0, 36.0, bold: true);
				Text(drawingContext, AppInfo.Version, 12.0, new SolidColorBrush(Color.FromRgb(197, 226, 226)), 156.0 + titleWidth + 10.0, 51.0);
				Text(drawingContext, heading, 18.0, Brushes.White, 110.0, 87.0);
				double num = (1440.0 - window.ActualWidth) / 2.0;
				double num2 = 138.0;
				drawingContext.DrawRectangle(new SolidColorBrush(Color.FromRgb(0, 75, 75)), null, new Rect(num + 9.0, num2 + 9.0, window.ActualWidth, window.ActualHeight));
				drawingContext.DrawImage(renderTargetBitmap, new Rect(num, num2, window.ActualWidth, window.ActualHeight));
				Text(drawingContext, note, 15.0, new SolidColorBrush(Color.FromRgb(217, 236, 236)), 110.0, 989.0);
				Text(drawingContext, Footer, 10.0, new SolidColorBrush(Color.FromRgb(170, 208, 208)), 110.0, 1024.0);
			}
			RenderTargetBitmap renderTargetBitmap2 = new RenderTargetBitmap(2160, 1620, 144.0, 144.0, PixelFormats.Pbgra32);
			renderTargetBitmap2.Render(drawingVisual);
			byte[] array = new byte[13996800];
			renderTargetBitmap2.CopyPixels(array, 8640, 0);
			int num3 = 0;
			for (int i = 54; i < 115; i++)
			{
				for (int j = 234; j < 515; j++)
				{
					int num4 = (i * 2160 + j) * 4;
					if (array[num4] > 220 && array[num4 + 1] > 220 && array[num4 + 2] > 220)
					{
						num3++;
					}
				}
			}
			if (num3 < 400)
			{
				throw new InvalidOperationException("Screenshot heading did not render: " + name);
			}
			PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
			pngBitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap2));
			using (FileStream stream = File.Create(Path.Combine(folder, name)))
			{
				pngBitmapEncoder.Save(stream);
			}
		}
	}
}
