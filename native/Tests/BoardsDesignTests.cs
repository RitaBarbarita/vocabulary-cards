using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Vocab
{
	public static class BoardsDesignTests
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
			return UIRegressionTests.Find<T>(root).Single((T c) => c.Name == name);
		}

		private static Button NamedButton(DependencyObject root, string text)
		{
			return UIRegressionTests.Find<Button>(root).Single((Button b) => UIRegressionTests.Find<TextBlock>(b).Any((TextBlock t) => t.Text == text));
		}

		private static void Dialog<T>(Action show, Action<T> interact) where T : Window
		{
			Exception failure = null;
			Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, (Action)delegate
			{
				T obj = Application.Current.Windows.OfType<T>().Single();
				obj.ShowInTaskbar = false;
				double left;
				double top = (left = -32000.0);
				obj.Top = top;
				obj.Left = left;
				try
				{
					obj.UpdateLayout();
					interact(obj);
				}
				catch (Exception ex)
				{
					failure = ex;
				}
				finally
				{
					obj.Close();
				}
			});
			show();
			UIRegressionTests.Pump();
			if (failure != null)
			{
				throw failure;
			}
		}

		private static void Select(RichTextBox box, string value)
		{
			TextPointer textPointer = box.Document.ContentStart;
			while (textPointer != null && textPointer.CompareTo(box.Document.ContentEnd) < 0)
			{
				if (textPointer.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
				{
					int num = textPointer.GetTextInRun(LogicalDirection.Forward).IndexOf(value, StringComparison.Ordinal);
					if (num >= 0)
					{
						box.Focus();
						box.Selection.Select(textPointer.GetPositionAtOffset(num), textPointer.GetPositionAtOffset(num + value.Length));
						return;
					}
				}
				textPointer = textPointer.GetNextContextPosition(LogicalDirection.Forward);
			}
			throw new Exception("Could not select editor text: " + value);
		}

		private static void Format(DependencyObject root, string tip)
		{
			UIRegressionTests.Find<Button>(root).Single((Button b) => Convert.ToString(b.ToolTip) == tip).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
		}

		private static void Drag(Thumb thumb, double x, double y, bool cancel)
		{
			thumb.RaiseEvent(new DragStartedEventArgs(0.0, 0.0)
			{
				RoutedEvent = Thumb.DragStartedEvent
			});
			thumb.RaiseEvent(new DragDeltaEventArgs(x, y)
			{
				RoutedEvent = Thumb.DragDeltaEvent
			});
			thumb.RaiseEvent(new DragCompletedEventArgs(x, y, cancel)
			{
				RoutedEvent = Thumb.DragCompletedEvent
			});
			UIRegressionTests.Pump();
		}

		public static int Run(string output)
		{
			Directory.CreateDirectory(output);
			MainWindow mainWindow = null;
			try
			{
				Store store = new Store(Path.Combine(output, "data"));
				store.Data.cards.Add(new Card
				{
					english = "coffee",
					russian = "кофе"
				});
				store.Save();
				BoardBlock sample = new BoardBlock
				{
					kind = "text",
					title = "Coffee break",
					text = "I'd like a coffee, please."
				};
				BoardBlock richResult = null;
				Dialog(delegate
				{
					new BoardBlockEditor(sample).ShowDialog();
				}, delegate(BoardBlockEditor editor)
				{
					Select(editor.RichField, "I'd like");
					Format(editor, "Bold (Ctrl+B)");
					Select(editor.RichField, "coffee");
					Format(editor, "Italic (Ctrl+I)");
					Format(editor, "Underline (Ctrl+U)");
					Check(editor.Apply(), "Rich-text editor applies the block without typed markup");
					richResult = editor.Result;
					Check(richResult.runs.Any((BoardRun r) => r.bold && r.text.Contains("I'd like")), "Bold toolbar formats the selected words");
					Check(richResult.runs.Any((BoardRun r) => r.italic && r.underline && r.text.Contains("coffee")), "Italic and underline can be combined on selected words");
					Check(richResult.text == sample.text, "Formatting leaves the original plain text intact");
				});
				BoardBlock dialogueResult = null;
				Dialog(delegate
				{
					BoardBlock boardBlock3 = new BoardBlock();
					boardBlock3.kind = "dialogue";
					boardBlock3.title = "At the counter";
					new BoardBlockEditor(boardBlock3).ShowDialog();
				}, delegate(BoardBlockEditor editor)
				{
					Check(editor.Turns.Count == 2, "A new dialogue starts with two separate speaker fields");
					editor.Turns[0].Document.Blocks.Clear();
					editor.Turns[0].Document.Blocks.Add(new Paragraph(new Run("I'd like a coffee, please.")));
					editor.Turns[1].Document.Blocks.Clear();
					editor.Turns[1].Document.Blocks.Add(new Paragraph(new Run("Anything else?")));
					editor.Turns[0].Focus();
					Select(editor.Turns[0], "coffee");
					Format(editor, "Bold (Ctrl+B)");
					Find<Button>(editor, "AddBoardDialogueLine").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					Check(editor.Turns.Count == 3, "Add line appends a speaker field without asking for A/B syntax");
					editor.Turns[2].Document.Blocks.Clear();
					editor.Turns[2].Document.Blocks.Add(new Paragraph(new Run("The bill, please.")));
					NativeTests.Screenshot(editor, Path.Combine(output, "Dialogue-editor.png"));
					Check(editor.Apply(), "Structured dialogue applies successfully");
					dialogueResult = editor.Result;
					Check(string.Join("", dialogueResult.lines.Select((Line l) => l.speaker)) == "ABA", "Dialogue speakers are assigned automatically");
					Check(dialogueResult.lineRuns[0].Any((BoardRun r) => r.bold && r.text.Contains("coffee")), "Dialogue formatting is retained in its saved model");
				});
				Dialog(delegate
				{
					BoardBlock boardBlock3 = new BoardBlock();
					boardBlock3.kind = "cloze";
					boardBlock3.title = "Fill in the blanks";
					new BoardBlockEditor(boardBlock3).ShowDialog();
				}, delegate(BoardBlockEditor editor)
				{
					editor.GapRows[0].Sentence.Text = "Could I have the bill, please?";
					editor.GapRows[0].Missing.Text = "bill";
					Check(editor.Apply() && editor.Result.text == "Could I have the [[bill]], please?", "Gap editor creates exercises from ordinary sentence and missing-word fields");
				});
				BoardBlock quiz = null;
				Dialog(delegate
				{
					BoardBlock boardBlock3 = new BoardBlock();
					boardBlock3.kind = "choice";
					boardBlock3.title = "At the cafe";
					new BoardBlockEditor(boardBlock3).ShowDialog();
				}, delegate(BoardBlockEditor editor)
				{
					Check(editor.QuestionRows.Count == 1 && editor.QuestionRows[0].Options.Count == 3, "A new multiple-choice question starts with three ready answer fields");
					BoardChoiceRow boardChoiceRow = editor.QuestionRows[0];
					boardChoiceRow.Question.Text = "Choose a polite request";
					boardChoiceRow.Options[0].Text.Text = "Could I have a coffee?";
					boardChoiceRow.Options[1].Text.Text = "Coffee yesterday.";
					boardChoiceRow.Options[0].Correct.IsChecked = true;
					Find<Button>(editor, "AddBoardQuestion").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					Check(editor.QuestionRows.Count == 2 && editor.QuestionRows[1].Options.Count == 3 && Find<Button>(editor, "AddBoardQuestion").IsVisible, "Add question adds a complete question with ready answer fields");
					BoardChoiceRow boardChoiceRow2 = editor.QuestionRows[1];
					boardChoiceRow2.Question.Text = "Choose the bill";
					boardChoiceRow2.Options[0].Text.Text = "coffee";
					boardChoiceRow2.Options[1].Text.Text = "the bill";
					boardChoiceRow2.Options[1].Correct.IsChecked = true;
					Check(boardChoiceRow.Options[0].Correct.IsChecked == true, "Correct answers in separate questions have independent radio groups");
					NativeTests.Screenshot(editor, Path.Combine(output, "Multiple-choice-editor.png"));
					Check(editor.Apply() && editor.Result.questions.Count == 2 && editor.Result.questions.All((BoardQuestion q) => q.options.Count == 2), "Multiple questions save while unused blank answer fields are omitted");
					quiz = editor.Result;
				});
				Dialog(delegate
				{
					new BoardBlockEditor(quiz).ShowDialog();
				}, delegate(BoardBlockEditor editor)
				{
					Check(editor.QuestionRows.Count == 2 && editor.QuestionRows[1].Options[1].Correct.IsChecked == true, "Reopening restores every question and its correct answer");
					editor.QuestionRows[1].Options[1].Text.Text = "coffee";
					Check(!editor.Apply(), "Duplicate answers in a later question keep the editor open");
				});
				StudyBoard studyBoard = new StudyBoard();
				studyBoard.title = "Quiz";
				studyBoard.blocks = new List<BoardBlock> { quiz };
				StudyBoard board = studyBoard;
				BoardRepository boardRepository = new BoardRepository(Path.Combine(output, "quiz"));
				boardRepository.Save(board);
				Check(new BoardRepository(Path.Combine(output, "quiz")).Book.boards.Single().blocks.Single().questions[1].answer == "the bill", "All questions survive a disk round trip");
				RetroWindow retroWindow = new RetroWindow("Quiz test", 640.0, 650.0);
				retroWindow.Body = BoardsPanel.PracticeBlock(quiz);
				NativeTests.ShowOffscreen(retroWindow);
				RadioButton[] array = UIRegressionTests.Find<RadioButton>(retroWindow).ToArray();
				array[0].IsChecked = true;
				array[3].IsChecked = true;
				Find<Button>(retroWindow, "CheckBoardAnswers").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Check(Find<TextBlock>(retroWindow, "BoardExerciseResult").Text == "2 / 2 correct", "Practice checks all questions independently");
				retroWindow.Close();
				FrameworkElement root = BoardExport.Build(board);
				Check(UIRegressionTests.Find<TextBlock>(root).Any((TextBlock t) => new TextRange(t.ContentStart, t.ContentEnd).Text.Contains("Choose the bill")), "Export includes questions beyond the first one");
				Dialog(delegate
				{
					new BoardWordPicker(store, new BoardBlock
					{
						kind = "words",
						title = "Words"
					}).ShowDialog();
				}, delegate(BoardWordPicker picker)
				{
					Check(!Find<Expander>(picker, "BoardWordSettings").IsExpanded && UIRegressionTests.Find<Button>(picker).Count((Button b) => b.IsVisible) <= 5, "Word picker starts with search, list and two primary actions");
					Find<TextBox>(picker, "BoardWordSearch").Text = "coffee";
					Find<ListBox>(picker, "BoardWordChoices").ItemsSource.Cast<BoardPickRow>().Single().Selected = true;
					Find<Expander>(picker, "BoardWordSettings").IsExpanded = true;
					picker.UpdateLayout();
					Find<ComboBox>(picker, "BoardWordDisplay").SelectedIndex = 1;
					Find<Button>(picker, "UseBoardWords").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					Check(picker.Result.words.Count == 1 && picker.Result.display == "words", "Optional display settings remain available without losing word selection");
				});
				byte[] tablePixels = new byte[1024];
				byte[] boardPixels = new byte[1024];
				new FormatConvertedBitmap(Retro.Bitmap("table"), PixelFormats.Bgra32, null, 0.0).CopyPixels(tablePixels, 64, 0);
				new FormatConvertedBitmap(Retro.Bitmap("boards"), PixelFormats.Bgra32, null, 0.0).CopyPixels(boardPixels, 64, 0);
				int accentPixel = 144;
				Check(Enumerable.Range(0, 4).All((int i) => tablePixels[accentPixel + i] == boardPixels[accentPixel + i]), "Boards and Table icons use exactly the same blue-gray accent");
				StudyBoard studyBoard2 = new StudyBoard();
				studyBoard2.title = "A little coffee break";
				studyBoard2.description = "Words and a conversation to practise.";
				studyBoard2.blocks = new List<BoardBlock>
				{
					new BoardBlock
					{
						kind = "words",
						title = "Useful words",
						span = 1,
						words = store.Data.cards.Select(BoardWord.From).ToList()
					},
					richResult,
					dialogueResult
				};
				StudyBoard studyBoard3 = studyBoard2;
				studyBoard3.blocks[1].span = 1;
				BoardRepository boardRepository2 = new BoardRepository(store.Root);
				boardRepository2.Save(studyBoard3);
				StudyBoard studyBoard4 = new BoardRepository(store.Root).Book.boards.Single();
				Check(studyBoard4.blocks[1].runs.Any((BoardRun r) => r.bold) && studyBoard4.blocks[2].lineRuns[0].Any((BoardRun r) => r.bold), "Text and dialogue formatting survive a disk round trip");
				string text = Path.Combine(output, "legacy");
				Directory.CreateDirectory(text);
				string text2 = "{\"version\":1,\"boards\":[{\"id\":\"legacy\",\"title\":\"My old board\",\"blocks\":[{\"id\":\"old-text\",\"kind\":\"text\",\"title\":\"Notes\",\"text\":\"Old content remains\",\"span\":1}]}]}";
				File.WriteAllText(Path.Combine(text, "boards.json"), text2);
				BoardRepository boardRepository3 = new BoardRepository(text);
				Check(boardRepository3.Book.version == 3 && boardRepository3.Book.boards[0].blocks[0].text == "Old content remains" && File.ReadAllText(Path.Combine(text, "boards.json")) == text2, "Version 1 boards migrate in memory without changing the original file");
				string text3 = Path.Combine(output, "legacy-two");
				Directory.CreateDirectory(text3);
				string text4 = text2.Replace("\"version\":1", "\"version\":2");
				File.WriteAllText(Path.Combine(text3, "boards.json"), text4);
				Check(new BoardRepository(text3).Book.boards[0].blocks[0].text == "Old content remains" && File.ReadAllText(Path.Combine(text3, "boards.json")) == text4, "Version 2 boards open without an implicit rewrite");
				BoardCanvas.Place(boardRepository3.Book.boards[0]);
				boardRepository3.Save(boardRepository3.Book.boards[0]);
				Check(new BoardRepository(text).Book.boards[0].blocks[0].width > 0.0, "Saving an older board persists the new geometry without losing content");
				MainWindow mainWindow2 = new MainWindow(store, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				});
				mainWindow2.Width = 1369.0;
				mainWindow2.Height = 818.0;
				mainWindow = mainWindow2;
				NativeTests.ShowOffscreen(mainWindow);
				mainWindow.UpdateLayout();
				UIRegressionTests.Pump();
				Button button = NamedButton(mainWindow, "Import Cards");
				Button button2 = NamedButton(mainWindow, "Export to Excel");
				Button button3 = NamedButton(mainWindow, "Add Card");
				Check(button.TranslatePoint(default(Point), mainWindow).X > 900.0 && button2.TranslatePoint(default(Point), mainWindow).X > button.TranslatePoint(default(Point), mainWindow).X && Math.Abs(mainWindow.ActualWidth - button3.TranslatePoint(new Point(button3.ActualWidth, 0.0), mainWindow).X) < 20.0, "Import, export and Add Card remain at the right edge of the main toolbar");
				mainWindow.Switch("boards");
				mainWindow.UpdateLayout();
				UIRegressionTests.Pump();
				BoardsPanel boardsPanel = Find<BoardsPanel>(mainWindow, "BoardsWorkspace");
				Check(!UIRegressionTests.Find<Button>(boardsPanel).Any((Button b) => UIRegressionTests.Find<TextBlock>(b).Any((TextBlock t) => new string[6] { "Up", "Down", "Half width", "Full width", "Duplicate", "Preview / export" }.Contains(t.Text))), "Board workspace removes the old per-block and service button rows");
				Check(UIRegressionTests.Find<Button>(boardsPanel).Count((Button b) => UIRegressionTests.Find<TextBlock>(b).Any((TextBlock t) => t.Text.Length > 0)) <= 4, "Only a small set of labelled board actions is visible");
				Check(UIRegressionTests.Find<TextBlock>(Find<Button>(boardsPanel, "ExportBoard")).Any((TextBlock t) => t.Text == "Save PNG"), "PNG export is a direct action without a format menu");
				BoardBlock boardBlock = boardsPanel.Draft.blocks[1];
				string id = boardBlock.id;
				double x = boardBlock.x;
				double y = boardBlock.y;
				BoardTile boardTile = UIRegressionTests.Find<BoardTile>(boardsPanel).Single((BoardTile t) => t.Block.id == id);
				Drag(Find<Thumb>(boardTile, "MoveBoardBlock"), 85.0, 40.0, cancel: false);
				Check(Math.Abs(boardBlock.x - x - 85.0) < 0.1 && Math.Abs(boardBlock.y - y - 40.0) < 0.1 && Math.Abs(Canvas.GetLeft(boardTile) - boardBlock.x) < 0.1, "Dragging a title bar moves the actual block and updates its model");
				boardsPanel.Undo();
				Check(Math.Abs(boardsPanel.Draft.blocks.Single((BoardBlock b) => b.id == id).x - x) < 0.1, "Undo restores a complete drag gesture");
				boardsPanel.Redo();
				mainWindow.UpdateLayout();
				UIRegressionTests.Pump();
				boardTile = UIRegressionTests.Find<BoardTile>(boardsPanel).Single((BoardTile t) => t.Block.id == id);
				boardBlock = boardTile.Block;
				double width = boardBlock.width;
				double height = boardBlock.height;
				Drag(Find<Thumb>(boardTile, "ResizeSE"), 100.0, 60.0, cancel: false);
				Check(Math.Abs(boardBlock.width - width - 100.0) < 0.1 && boardBlock.height >= height + 59.0 && Math.Abs(boardTile.ActualWidth - boardBlock.width) < 0.1, "Dragging the resize grip changes width and height on screen");
				double width2 = boardBlock.width;
				boardTile = UIRegressionTests.Find<BoardTile>(boardsPanel).Single((BoardTile t) => t.Block.id == id);
				Drag(Find<Thumb>(boardTile, "ResizeSE"), 70.0, 20.0, cancel: true);
				Check(Math.Abs(boardsPanel.Draft.blocks.Single((BoardBlock b) => b.id == id).width - width2) < 0.1, "Cancelling a resize restores the original block size");
				Check(boardsPanel.SaveBoard(), "Moved and resized blocks can be saved");
				BoardBlock boardBlock2 = new BoardRepository(store.Root).Book.boards[0].blocks.Single((BoardBlock b) => b.id == id);
				Check(Math.Abs(boardBlock2.x - x - 85.0) < 0.1 && Math.Abs(boardBlock2.width - width2) < 0.1, "Free positions and sizes survive reopening the board");
				FrameworkElement frameworkElement = BoardExport.Build(boardsPanel.Draft);
				Run[] source = UIRegressionTests.Find<TextBlock>(frameworkElement).SelectMany((TextBlock t) => t.Inlines.OfType<Run>()).ToArray();
				Check(source.Any((Run r) => r.Text.Contains("coffee") && r.FontStyle == FontStyles.Italic && r.TextDecorations.Any((TextDecoration d) => d.Location == TextDecorationLocation.Underline)), "The saved-image layout preserves italic and underlined words");
				BoardExport.Png(boardsPanel.Draft, Path.Combine(output, "Redesigned-board.png"));
				Check((double)new BitmapImage(new Uri(Path.GetFullPath(Path.Combine(output, "Redesigned-board.png")))).PixelWidth == frameworkElement.Width * 2.0, "Direct PNG export renders the actual board width at double resolution");
				FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(new BitmapImage(new Uri(Path.GetFullPath(Path.Combine(output, "Redesigned-board.png")))), PixelFormats.Bgra32, null, 0.0);
				byte[] array2 = new byte[formatConvertedBitmap.PixelWidth * formatConvertedBitmap.PixelHeight * 4];
				formatConvertedBitmap.CopyPixels(array2, formatConvertedBitmap.PixelWidth * 4, 0);
				int num = 0;
				int num2 = 0;
				for (int num3 = 0; num3 < array2.Length; num3 += 4)
				{
					if (array2[num3] == 192 && array2[num3 + 1] == 192 && array2[num3 + 2] == 192)
					{
						num++;
					}
					if (array2[num3] == 128 && array2[num3 + 1] == 0 && array2[num3 + 2] == 0)
					{
						num2++;
					}
				}
				Check(num > 10000 && num2 > 20000, "PNG contains the retro silver desktop and navy title bar");
				Check(UIRegressionTests.Find<BoardTile>(frameworkElement).Count() == 3 && UIRegressionTests.Find<Image>(frameworkElement).Count() >= 3, "PNG uses the same retro tile visuals and graphical icons as the editor");
				boardsPanel.Canvas.Select(id);
				mainWindow.UpdateLayout();
				UIRegressionTests.Pump();
				NativeTests.Screenshot(mainWindow, Path.Combine(output, "Redesigned-workspace.png"));
				Store store2 = new Store(Path.Combine(output, "large-collection"));
				for (int num4 = 0; num4 < 3000; num4++)
				{
					store2.Data.cards.Add(new Card
					{
						english = "Word " + num4,
						russian = "Перевод " + num4
					});
				}
				MainWindow mainWindow3 = new MainWindow(store2, new LanguageChoice
				{
					Code = "ru",
					Name = "Russian",
					Native = "Русский"
				});
				NativeTests.ShowOffscreen(mainWindow3);
				mainWindow3.UpdateLayout();
				UIRegressionTests.Pump();
				ScrollViewer objA = Find<ScrollViewer>(mainWindow3, "CardScroll");
				mainWindow3.Switch("table");
				mainWindow3.UpdateLayout();
				UIRegressionTests.Pump();
				DataGrid objA2 = UIRegressionTests.Find<DataGrid>(mainWindow3).Single();
				mainWindow3.Switch("flash");
				mainWindow3.UpdateLayout();
				FlashPanel flashPanel = UIRegressionTests.Find<FlashPanel>(mainWindow3).Single();
				List<long> list = new List<long>();
				for (int num5 = 0; num5 < 3; num5++)
				{
					string[] array3 = new string[3] { "cards", "table", "flash" };
					foreach (string which in array3)
					{
						Stopwatch stopwatch = Stopwatch.StartNew();
						mainWindow3.Switch(which);
						mainWindow3.UpdateLayout();
						UIRegressionTests.Pump();
						list.Add(stopwatch.ElapsedMilliseconds);
					}
				}
				Check(object.ReferenceEquals(flashPanel, UIRegressionTests.Find<FlashPanel>(mainWindow3).Single()), "Repeated switches reuse the existing flashcard session");
				mainWindow3.Switch("table");
				mainWindow3.UpdateLayout();
				Check(object.ReferenceEquals(objA2, UIRegressionTests.Find<DataGrid>(mainWindow3).Single()), "Repeated switches reuse the existing table");
				mainWindow3.Switch("cards");
				mainWindow3.UpdateLayout();
				Check(object.ReferenceEquals(objA, Find<ScrollViewer>(mainWindow3, "CardScroll")), "Repeated switches reuse the existing card list");
				Check(list.Max() < 250, "Warm navigation stays below 250 ms with 3000 cards");
				flashPanel.Start(shuffle: false);
				flashPanel.Answer("known");
				mainWindow3.Switch("cards");
				mainWindow3.UpdateLayout();
				Check(!object.ReferenceEquals(objA, Find<ScrollViewer>(mainWindow3, "CardScroll")) && UIRegressionTests.Find<TextBlock>(mainWindow3).Any((TextBlock t) => t.Text == "Known"), "Grading a flashcard refreshes the cached card status on return");
				mainWindow3.Switch("flash");
				mainWindow3.UpdateLayout();
				Check(object.ReferenceEquals(flashPanel, UIRegressionTests.Find<FlashPanel>(mainWindow3).Single()), "Updating a card status retains the active flashcard session");
				store2.Data.cards[0].english = "Freshly edited";
				mainWindow3.Refresh();
				mainWindow3.Switch("table");
				mainWindow3.UpdateLayout();
				Check(!object.ReferenceEquals(objA2, UIRegressionTests.Find<DataGrid>(mainWindow3).Single()) && ((Card)UIRegressionTests.Find<DataGrid>(mainWindow3).Single().Items[0]).english == "Freshly edited", "Refreshing after a card edit invalidates cached views and shows the changed data");
				File.WriteAllText(Path.Combine(output, "navigation-timings.json"), Json.Write(new
				{
					cards = 3000,
					milliseconds = list
				}));
				mainWindow3.Close();
				mainWindow.Close();
				mainWindow = null;
				File.WriteAllText(Path.Combine(output, "boards-design-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				return 0;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(output, "boards-design-error.txt"), ex.ToString());
				File.WriteAllText(Path.Combine(output, "boards-design-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					error = ex.Message
				}));
				return 1;
			}
			finally
			{
				if (mainWindow != null)
				{
					BoardsPanel boardsPanel2 = UIRegressionTests.Find<BoardsPanel>(mainWindow).FirstOrDefault();
					if (boardsPanel2 != null && boardsPanel2.IsDirty)
					{
						boardsPanel2.SaveBoard();
					}
					mainWindow.Close();
				}
			}
		}
	}
}
