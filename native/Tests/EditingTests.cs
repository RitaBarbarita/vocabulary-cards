using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Vocab
{
	public static class EditingTests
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

		private static T Find<T>(DependencyObject root, string name) where T : FrameworkElement
		{
			return UIRegressionTests.Find<T>(root).Single((T t) => t.Name == name);
		}

		private static EditorWindow Drive(Action open, Action<EditorWindow> interact, out long ready, out long total)
		{
			Exception failure = null;
			EditorWindow chosen = null;
			long readyMs = 0L;
			Stopwatch clock = new Stopwatch();
			DispatcherTimer timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(5.0)
			};
			timer.Tick += delegate
			{
				EditorWindow editor = Application.Current.Windows.OfType<EditorWindow>().FirstOrDefault((EditorWindow w) => w.IsLoaded && w.IsVisible);
				if (editor != null)
				{
					chosen = editor;
					timer.Stop();
					Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, (Action)delegate
					{
						try
						{
							editor.UpdateLayout();
							readyMs = clock.ElapsedMilliseconds;
							interact(editor);
						}
						catch (Exception ex)
						{
							failure = ex;
						}
						finally
						{
							if (editor.IsVisible)
							{
								editor.Close();
							}
						}
					});
				}
			};
			timer.Start();
			clock.Start();
			try
			{
				open();
				UIRegressionTests.Pump();
			}
			finally
			{
				timer.Stop();
			}
			ready = readyMs;
			total = clock.ElapsedMilliseconds;
			if (failure != null)
			{
				throw failure;
			}
			return chosen;
		}

		private static Action Pencil(MainWindow main, string id)
		{
			return delegate
			{
				UIRegressionTests.Find<Border>(main).Single((Border b) => Convert.ToString(b.Tag) == id).FindPencil()
					.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
			};
		}

		private static Button FindPencil(this Border tile)
		{
			return UIRegressionTests.Find<Button>(tile).Single((Button b) => Convert.ToString(b.ToolTip) == "Edit");
		}

		public static int Run(string output, int pages)
		{
			Directory.CreateDirectory(output);
			MainWindow main = null;
			try
			{
				Store store = new Store(Path.Combine(output, "data"));
				for (int i = 0; i < 3000; i++)
				{
					store.Data.cards.Add(new Card
					{
						english = "Phrase " + i,
						russian = "Перевод " + i,
						example = "I managed to finish it in time.\nA second example sentence.",
						explanation = string.Join(" ", Enumerable.Repeat("An expression used in everyday conversation.", 5)),
						sections = new List<string> { "Verbs" },
						topics = new List<string> { "Studies" }
					});
				}
				store.Save();
				EditorWindow editorWindow = new EditorWindow(store, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				}, store.Data.cards[0]);
				Check(editorWindow.TextFields.Count == 7, "The editor opens without an AI section");
				editorWindow.Close();
				main = new MainWindow(store, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				});
				NativeTests.ShowOffscreen(main);
				UIRegressionTests.Pump();
				EditorWindow editorWindow2 = Application.Current.Windows.OfType<EditorWindow>().Single((EditorWindow w) => w.Owner == main);
				Check(!editorWindow2.IsVisible, "The prepared editor remains hidden until requested");
				for (int num = 1; num < pages; num++)
				{
					main.ShowMoreCards();
				}
				main.UpdateLayout();
				CenteredCardsPanel centeredCardsPanel = Find<CenteredCardsPanel>(main, "CardItems");
				ScrollViewer scrollViewer = Find<ScrollViewer>(main, "CardScroll");
				scrollViewer.ScrollToEnd();
				main.UpdateLayout();
				UIRegressionTests.Pump();
				Check(centeredCardsPanel.Children.Count == pages * 48 && scrollViewer.VerticalOffset > 1000.0, "The regression edits a card at the bottom of the loaded list");
				Border[] beforeTiles = centeredCardsPanel.Children.Cast<Border>().ToArray();
				double verticalOffset = scrollViewer.VerticalOffset;
				string id = store.Data.cards[pages * 48 - 1].id;
				long ready;
				long total;
				EditorWindow objA = Drive(Pencil(main, id), delegate(EditorWindow editor)
				{
					Check(editor.Title == "Edit Card" && editor.Draft.id == id && editor.TextFields["english"].Text == "Phrase " + (pages * 48 - 1), "The pencil opens the correct bottom card with the Edit Card caption");
				}, out ready, out total);
				Check(object.ReferenceEquals(objA, editorWindow2) && ready < 150, "The first pencil click uses the prepared editor and opens within 150 ms");
				Check(object.ReferenceEquals(scrollViewer, Find<ScrollViewer>(main, "CardScroll")) && Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0 && beforeTiles.SequenceEqual(centeredCardsPanel.Children.Cast<Border>()), "Cancelling preserves the same list, tiles and exact scroll position");
				long saveMs = 0L;
				long ready2;
				long total2;
				EditorWindow objA2 = Drive(Pencil(main, id), delegate(EditorWindow editor)
				{
					editor.TextFields["russian"].Text = "Новый перевод после редактирования";
					Stopwatch stopwatch = Stopwatch.StartNew();
					editor.Save();
					saveMs = stopwatch.ElapsedMilliseconds;
				}, out ready2, out total2);
				main.UpdateLayout();
				UIRegressionTests.Pump();
				Border[] array = centeredCardsPanel.Children.Cast<Border>().ToArray();
				Check(object.ReferenceEquals(objA2, editorWindow2) && object.ReferenceEquals(scrollViewer, Find<ScrollViewer>(main, "CardScroll")) && object.ReferenceEquals(centeredCardsPanel, Find<CenteredCardsPanel>(main, "CardItems")), "Saving reuses the editor, card list and scrolling container");
				Check(array.Length == beforeTiles.Length && array.Where((Border tile, int num2) => !object.ReferenceEquals(tile, beforeTiles[num2])).Count() == 1, "Saving replaces exactly the edited tile instead of rebuilding every loaded card");
				Check(Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0 && array.All((Border t) => Math.Abs(t.ActualWidth - 335.0) < 0.01), "Saving settles at the same scroll position with stable card widths");
				Check(UIRegressionTests.Find<TextBlock>(array.Last()).Any((TextBlock t) => t.Text == "Новый перевод после редактирования") && new Store(store.Root).Data.cards.Single((Card c) => c.id == id).russian == "Новый перевод после редактирования", "The updated translation is visible and persists on disk");
				long saveAndRestoreMs = total2;
				Check(total2 < 650, "Edit, save and stable list restoration complete within 650 ms with 3000 stored cards");
				main.Switch("table");
				main.UpdateLayout();
				Check(UIRegressionTests.Find<DataGrid>(main).Single().Items.Cast<Card>().Single((Card c) => c.id == id).russian == "Новый перевод после редактирования", "The cached table displays the saved card when opened");
				main.Switch("cards");
				main.UpdateLayout();
				Card next = store.Data.cards[0];
				Drive(Pencil(main, next.id), delegate(EditorWindow editor)
				{
					Check(editor.Draft.id == next.id && editor.TextFields["russian"].Text == next.russian && !editor.Saved, "Reusing the editor loads the next card without carrying over saved state");
					editor.Draft.dialogs.Add(new Dialogue
					{
						lines = new List<Line>
						{
							new Line
							{
								text = "Unsaved dialogue"
							}
						}
					});
					editor.Draft.attachments.Add(new Attachment
					{
						id = Guid.NewGuid().ToString("N"),
						name = "unsaved.png"
					});
				}, out ready2, out total2);
				Drive(delegate
				{
					main.Edit(null);
				}, delegate(EditorWindow editor)
				{
					Check(editor.Title == "Add Card" && editor.TextFields["english"].Text == "" && editor.Draft.dialogs.Count == 0 && editor.Draft.attachments.Count == 0, "A new card starts with empty fields, dialogues and attachments in the reused editor");
					editor.TextFields["english"].Text = "Unique added card";
					editor.Save();
				}, out ready2, out total2);
				Check(store.Data.cards.Count == 3001 && Convert.ToString(((Border)centeredCardsPanel.Children[0]).Tag) == store.Data.cards[0].id, "Adding a card updates the existing list and keeps the loaded-card limit");
				TextBox textBox = UIRegressionTests.Find<TextBox>(main).Single((TextBox t) => Convert.ToString(t.Tag) == "Search…");
				textBox.Text = "Unique added card";
				main.UpdateLayout();
				UIRegressionTests.Pump();
				string id2 = store.Data.cards[0].id;
				Drive(Pencil(main, id2), delegate(EditorWindow editor)
				{
					editor.TextFields["english"].Text = "Renamed added card";
					editor.Save();
				}, out ready2, out total2);
				Check(Find<CenteredCardsPanel>(main, "CardItems").Children.Count == 0 && UIRegressionTests.Find<TextBlock>(main).Any((TextBlock t) => t.Text == "No cards match the current filter." && t.IsVisible), "Editing a card out of the active search displays the empty-filter state correctly");
				Database data = store.Data;
				Card card = store.Data.cards[0];
				byte[] first = File.ReadAllBytes(store.FileName);
				string[] first2 = store.Data.settings.customSections.ToArray();
				EditorWindow editorWindow3 = new EditorWindow(store, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				}, card);
				editorWindow3.TextFields["english"].Text = "Must roll back";
				editorWindow3.Draft.sections.Add("Unsaved custom section");
				bool flag = false;
				using (new FileStream(store.FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
				{
					try
					{
						editorWindow3.Save();
					}
					catch (IOException)
					{
						flag = true;
					}
				}
				Check(flag && !editorWindow3.Saved && object.ReferenceEquals(data, store.Data) && object.ReferenceEquals(card, store.Data.cards[0]) && first.SequenceEqual(File.ReadAllBytes(store.FileName)) && first2.SequenceEqual(store.Data.settings.customSections), "A failed save restores only the changed card and tag lists without replacing the database or losing data");
				editorWindow3.Close();
				main.Close();
				main = null;
				Check(!Application.Current.Windows.OfType<EditorWindow>().Any(), "Closing the main window disposes the prepared editor");
				File.WriteAllText(Path.Combine(output, "editing-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					storedCards = 3000,
					loadedCards = pages * 48,
					firstOpenMs = ready,
					saveMs = saveMs,
					saveAndRestoreMs = saveAndRestoreMs
				}));
				return 0;
			}
			catch (Exception ex2)
			{
				File.WriteAllText(Path.Combine(output, "editing-error.txt"), ex2.ToString());
				File.WriteAllText(Path.Combine(output, "editing-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					error = ex2.Message
				}));
				return 1;
			}
			finally
			{
				if (main != null)
				{
					main.Close();
				}
			}
		}
	}
}
