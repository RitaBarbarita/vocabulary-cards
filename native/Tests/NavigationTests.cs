using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Vocab
{
	public static class NavigationTests
	{
		private static readonly List<string> checks = new List<string>();

		private static void Check(bool value, string message)
		{
			if (!value)
			{
				throw new Exception(message);
			}
			checks.Add(message);
		}

		private static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
		{
			if (root is T)
			{
				yield return (T)root;
			}
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				foreach (T item in All<T>(VisualTreeHelper.GetChild(root, i)))
				{
					yield return item;
				}
			}
		}

		private static bool Shown(MainWindow main, string mode)
		{
			switch (mode)
			{
			default:
				return UIRegressionTests.Find<ScrollViewer>(main).Any((ScrollViewer s) => s.Name == "CardScroll");
			case "boards":
				return UIRegressionTests.Find<BoardsPanel>(main).Any();
			case "flash":
				return UIRegressionTests.Find<FlashPanel>(main).Any();
			case "table":
				return UIRegressionTests.Find<DataGrid>(main).Any();
			}
		}

		public static int Run(string output, string first)
		{
			Directory.CreateDirectory(output);
			MainWindow mainWindow = null;
			MainWindow mainWindow2 = null;
			try
			{
				Store store = new Store(Path.Combine(output, "data"));
				for (int i = 0; i < 3000; i++)
				{
					store.Data.cards.Add(new Card
					{
						english = "Phrase " + i,
						russian = "Слово и перевод " + i,
						example = "I managed to finish it in time.\nAn example sentence.",
						explanation = "A useful phrase for everyday conversations.",
						sections = new List<string> { "Verbs" },
						topics = new List<string> { "Studies" }
					});
				}
				store.Save();
				BoardRepository boardRepository = new BoardRepository(store.Root);
				boardRepository.Save(BoardsPngTests.Fixture());
				byte[] first2 = File.ReadAllBytes(boardRepository.FileName);
				byte[] first3 = File.ReadAllBytes(store.FileName);
				Stopwatch stopwatch = Stopwatch.StartNew();
				mainWindow = new MainWindow(store, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				});
				NativeTests.ShowOffscreen(mainWindow);
				mainWindow.UpdateLayout();
				UIRegressionTests.Pump();
				stopwatch.Stop();
				Check(Shown(mainWindow, "cards") && !Shown(mainWindow, "table") && !Shown(mainWindow, "flash") && !Shown(mainWindow, "boards"), "The initial window displays only Cards after preparing navigation");
				Check(All<DataGrid>(mainWindow).Count() == 1 && All<FlashPanel>(mainWindow).Count() == 1 && All<BoardsPanel>(mainWindow).Count() == 1, "All navigation views are constructed before the first user click");
				List<object> list = new List<object>();
				Stopwatch stopwatch2 = Stopwatch.StartNew();
				Button button = UIRegressionTests.Find<Button>(mainWindow).Single((Button b) => UIRegressionTests.Find<TextBlock>(b).Any((TextBlock t) => t.Text == ((first == "table") ? "Table" : ((first == "flash") ? "Flashcards" : "Boards"))));
				button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				long elapsedMilliseconds = stopwatch2.ElapsedMilliseconds;
				mainWindow.UpdateLayout();
				UIRegressionTests.Pump();
				long elapsedMilliseconds2 = stopwatch2.ElapsedMilliseconds;
				list.Add(new
				{
					mode = first,
					handlerMs = elapsedMilliseconds,
					displayedMs = elapsedMilliseconds2,
					firstClick = true
				});
				Check(Shown(mainWindow, first), "The first navigation button opens its correct view");
				Check(elapsedMilliseconds2 < 100, "The first click displays its view within 100 ms on a fresh process with 3000 cards");
				Check(elapsedMilliseconds < 30, "The first click handler does not construct a new screen or block input");
				DataGrid dataGrid = All<DataGrid>(mainWindow).Single();
				FlashPanel objA = All<FlashPanel>(mainWindow).Single();
				BoardsPanel objA2 = All<BoardsPanel>(mainWindow).Single();
				ScrollViewer scrollViewer = All<ScrollViewer>(mainWindow).Single((ScrollViewer s) => s.Name == "CardScroll");
				mainWindow.Switch("cards");
				mainWindow.UpdateLayout();
				scrollViewer.ScrollToVerticalOffset(500.0);
				mainWindow.UpdateLayout();
				double verticalOffset = scrollViewer.VerticalOffset;
				double actualWidth = All<CenteredCardsPanel>(mainWindow).Single().ActualWidth;
				string[] array = new string[8] { "boards", "cards", "table", "flash", "cards", "boards", "table", "cards" };
				foreach (string text in array)
				{
					Stopwatch stopwatch3 = Stopwatch.StartNew();
					mainWindow.Switch(text);
					mainWindow.UpdateLayout();
					UIRegressionTests.Pump();
					list.Add(new
					{
						mode = text,
						handlerMs = 0L,
						displayedMs = stopwatch3.ElapsedMilliseconds,
						firstClick = false
					});
					Check(Shown(mainWindow, text), "Navigation displays only the requested " + text + " mode");
				}
				Check(object.ReferenceEquals(scrollViewer, All<ScrollViewer>(mainWindow).Single((ScrollViewer s) => s.Name == "CardScroll")) && object.ReferenceEquals(dataGrid, All<DataGrid>(mainWindow).Single()) && object.ReferenceEquals(objA, All<FlashPanel>(mainWindow).Single()) && object.ReferenceEquals(objA2, All<BoardsPanel>(mainWindow).Single()), "Switching modes retains the prepared visual trees instead of detaching them");
				Check(Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0 && Math.Abs(All<CenteredCardsPanel>(mainWindow).Single().ActualWidth - actualWidth) < 1.0, "Returning from Boards preserves card scroll and the vocabulary layout width");
				Check(first2.SequenceEqual(File.ReadAllBytes(boardRepository.FileName)) && first3.SequenceEqual(File.ReadAllBytes(store.FileName)), "Preparation and navigation leave stored cards and boards unchanged");
				Check(dataGrid.EnableColumnVirtualization && dataGrid.EnableRowVirtualization && All<DataGridRow>(dataGrid).Count() < 100, "Table preparation virtualizes rows and columns rather than rendering all 3000 cards");
				mainWindow.Close();
				mainWindow = null;
				Store store2 = new Store(Path.Combine(output, "invalid-boards"));
				string path = Path.Combine(store2.Root, "boards.json");
				File.WriteAllText(path, "{broken}");
				mainWindow2 = new MainWindow(store2, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				});
				NativeTests.ShowOffscreen(mainWindow2);
				UIRegressionTests.Pump();
				Check(Shown(mainWindow2, "cards") && mainWindow2.BoardPreparationError.Length > 0, "An unreadable board file does not prevent the vocabulary window from opening");
				bool flag = false;
				try
				{
					mainWindow2.Switch("boards");
				}
				catch
				{
					flag = true;
				}
				Check(flag && Shown(mainWindow2, "cards") && File.ReadAllText(path) == "{broken}", "A board preparation failure retains the current view and the original file");
				mainWindow2.Close();
				mainWindow2 = null;
				File.WriteAllText(Path.Combine(output, "navigation-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					first = first,
					startupMs = stopwatch.ElapsedMilliseconds,
					timings = list
				}));
				return 0;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(output, "navigation-error.txt"), ex.ToString());
				File.WriteAllText(Path.Combine(output, "navigation-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					error = ex.Message
				}));
				return 1;
			}
			finally
			{
				mainWindow?.Close();
				mainWindow2?.Close();
			}
		}
	}
}
