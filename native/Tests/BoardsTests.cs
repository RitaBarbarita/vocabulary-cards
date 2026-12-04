using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Vocab
{
	public static class BoardsTests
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

		private static T Find<T>(DependencyObject root, string name) where T : FrameworkElement
		{
			return UIRegressionTests.Find<T>(root).Single((T x) => x.Name == name);
		}

		private static Button ClickButton(DependencyObject root, string text)
		{
			return UIRegressionTests.Find<Button>(root).Single((Button b) => UIRegressionTests.Find<TextBlock>(b).Any((TextBlock t) => t.Text == text));
		}

		private static void Dialog<T>(Action show, Action<T> inspect) where T : Window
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
					inspect(obj);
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

		public static StudyBoard Demo(Store store)
		{
			StudyBoard studyBoard = new StudyBoard();
			studyBoard.title = "At the cafe";
			studyBoard.description = "Words, a dialogue and a little practice. / Слова и практика по теме.";
			studyBoard.blocks = new List<BoardBlock>
			{
				new BoardBlock
				{
					kind = "words",
					title = "Words to use",
					span = 1,
					words = store.Data.cards.Select(BoardWord.From).ToList()
				},
				new BoardBlock
				{
					kind = "text",
					title = "A coffee break",
					span = 1,
					text = "I'd like a cup of coffee and a piece of cake. Could I have the bill, please?\n\nUse these expressions when ordering at a cafe."
				},
				new BoardBlock
				{
					kind = "dialogue",
					title = "At the counter",
					lines = new List<Line>
					{
						new Line
						{
							speaker = "A",
							text = "I'd like a cup of coffee, please."
						},
						new Line
						{
							speaker = "B",
							text = "Of course. Anything else?"
						},
						new Line
						{
							speaker = "A",
							text = "A piece of cake. And the bill, please."
						}
					}
				},
				new BoardBlock
				{
					kind = "cloze",
					title = "Complete the sentences",
					text = "I'd [[like]] a cup of coffee.\nCould I have the [[bill|check]], please?"
				},
				new BoardBlock
				{
					kind = "choice",
					title = "Choose a polite request",
					text = "Which sentence would you use to order coffee?",
					options = new List<string> { "I'd like a coffee, please.", "I coffee yesterday.", "She have a coffee." },
					answer = "I'd like a coffee, please."
				}
			};
			return studyBoard;
		}

		public static int Run(string output)
		{
			Directory.CreateDirectory(output);
			MainWindow main = null;
			try
			{
				Store store = new Store(Path.Combine(output, "data-" + Guid.NewGuid().ToString("N")));
				store.Data.cards.Add(new Card
				{
					english = "I'd like",
					russian = "Я бы хотел(а)",
					explanation = "A polite request.",
					sections = new List<string> { "Phrases & Expressions" },
					topics = new List<string> { "Food" }
				});
				store.Data.cards.Add(new Card
				{
					english = "a piece of cake",
					russian = "кусочек торта",
					topics = new List<string> { "Food" }
				});
				store.Data.cards.Add(new Card
				{
					english = "the bill",
					russian = "счёт",
					topics = new List<string> { "Food" }
				});
				store.Save();
				byte[] first = File.ReadAllBytes(store.FileName);
				BoardRepository boardRepository = new BoardRepository(store.Root);
				Check(boardRepository.Book.boards.Count == 0 && !File.Exists(boardRepository.FileName), "Existing vocabulary opens with no board migration or implicit board writes");
				StudyBoard studyBoard = Demo(store);
				boardRepository.Save(studyBoard);
				BoardRepository boardRepository2 = new BoardRepository(store.Root);
				Check(boardRepository2.Book.boards.Single().blocks.Count == 5 && boardRepository2.Book.boards[0].blocks[0].words[0].translation == "Я бы хотел(а)", "All five block types and Unicode word snapshots survive restart");
				Check(first.SequenceEqual(File.ReadAllBytes(store.FileName)), "Saving boards leaves the vocabulary file byte-for-byte unchanged");
				byte[] first2 = File.ReadAllBytes(boardRepository.FileName);
				store.Save();
				Check(first2.SequenceEqual(File.ReadAllBytes(boardRepository.FileName)), "Saving the shared vocabulary does not remove or rewrite boards");
				store.Data.cards[0].english = "Changed source";
				store.Save();
				Check(new BoardRepository(store.Root).Book.boards[0].blocks[0].words[0].word == "I'd like", "Existing boards retain word snapshots when source cards change");
				store.Data.cards[0].english = "I'd like";
				store.Save();
				StudyBoard studyBoard2 = studyBoard.Copy();
				studyBoard2.title = "Cafe revision";
				boardRepository.Save(studyBoard2);
				Check(File.Exists(boardRepository.FileName + ".previous") && Json.Read<BoardBook>(File.ReadAllText(boardRepository.FileName + ".previous")).boards[0].title == "At the cafe", "Board saves retain the previous revision");
				string title = boardRepository.Book.boards[0].title;
				using (new FileStream(boardRepository.FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
				{
					bool flag = false;
					try
					{
						studyBoard2.title = "Must not overwrite";
						boardRepository.Save(studyBoard2);
					}
					catch (IOException)
					{
						flag = true;
					}
					Check(flag && boardRepository.Book.boards[0].title == title, "A failed save preserves the board repository in memory");
				}
				Check(new BoardRepository(store.Root).Book.boards[0].title == "Cafe revision", "A failed save preserves the last saved board on disk");
				string text = Path.Combine(output, "invalid");
				Directory.CreateDirectory(text);
				File.WriteAllText(Path.Combine(text, "boards.json"), "{broken}");
				bool flag2 = false;
				try
				{
					new BoardRepository(text);
				}
				catch
				{
					flag2 = true;
				}
				Check(flag2 && File.ReadAllText(Path.Combine(text, "boards.json")) == "{broken}", "A damaged boards file is reported without replacing it");
				Check(BoardExercises.Visible("since [[2020]]", answers: false) == "since ________" && BoardExercises.Visible("[[bill|check]]", answers: true) == "bill", "Cloze exports hide answers and support answer keys");
				Check(BoardExercises.Correct("  CHECK  ", "bill|check") && !BoardExercises.Correct("", "bill"), "Exercise checking accepts alternatives and ignores case and extra spaces");
				BoardBlock boardBlock = new BoardBlock();
				boardBlock.kind = "cloze";
				boardBlock.text = "No hidden answer";
				BoardBlock block = boardBlock;
				flag2 = false;
				try
				{
					BoardExercises.Validate(block);
				}
				catch (InvalidDataException)
				{
					flag2 = true;
				}
				Check(flag2, "Cloze exercises require a marked answer");
				BoardBlock boardBlock2 = new BoardBlock();
				boardBlock2.kind = "choice";
				boardBlock2.text = "Question";
				boardBlock2.options = new List<string> { "same", "same" };
				boardBlock2.answer = "same";
				block = boardBlock2;
				flag2 = false;
				try
				{
					BoardExercises.Validate(block);
				}
				catch (InvalidDataException)
				{
					flag2 = true;
				}
				Check(flag2, "Multiple choice rejects duplicate options");
				string[] array = new string[2] { "boards", "exercise" };
				foreach (string text2 in array)
				{
					Check(Retro.Bitmap(text2) != null && Retro.Bitmap(text2).PixelWidth == 16, "Original 16-pixel " + text2 + " icon is embedded in the application");
				}
				main = new MainWindow(store, SelfTests.Language("ru"));
				NativeTests.ShowOffscreen(main);
				UIRegressionTests.Pump();
				Button button = ClickButton(main, "Flashcards");
				Button button2 = ClickButton(main, "Boards");
				Check(object.ReferenceEquals(button.Parent, button2.Parent) && ((Panel)button.Parent).Children.IndexOf(button2) == ((Panel)button.Parent).Children.IndexOf(button) + 1, "Boards navigation is immediately after Flashcards");
				button2.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				UIRegressionTests.Pump();
				BoardsPanel panel = Find<BoardsPanel>(main, "BoardsWorkspace");
				Check(panel.Draft != null && panel.Draft.blocks.Count == 5, "Saved boards appear in the integrated main-window workspace");
				Check(!UIRegressionTests.Find<ScrollViewer>(main).Any((ScrollViewer s) => s.Name == "CardScroll"), "Board workspace replaces the vocabulary list instead of overlaying it");
				string id = panel.Draft.blocks[0].id;
				panel.MoveBlock(id, 1);
				Check(panel.Draft.blocks[1].id == id && panel.IsDirty, "Moving a block changes its order and marks the board unsaved");
				panel.Undo();
				Check(panel.Draft.blocks[0].id == id, "Undo restores block order");
				panel.SetSpan(id, 2);
				Check(panel.Draft.blocks[0].span == 2, "Block width can be changed without changing its content");
				panel.Undo();
				panel.RemoveBlock(panel.Draft.blocks.Last().id);
				Check(panel.Draft.blocks.Count == 4, "Removing a block updates the board");
				panel.Undo();
				panel.Redo();
				Check(panel.Draft.blocks.Count == 4, "Redo reapplies a block removal");
				panel.Undo();
				Dialog(delegate
				{
					BoardWordPicker boardWordPicker = new BoardWordPicker(store, panel.Draft.blocks[0]);
					boardWordPicker.Owner = main;
					boardWordPicker.ShowDialog();
				}, delegate(BoardWordPicker picker)
				{
					ListBox listBox = Find<ListBox>(picker, "BoardWordChoices");
					BoardPickRow boardPickRow = listBox.ItemsSource.Cast<BoardPickRow>().First();
					boardPickRow.Selected = true;
					Find<TextBox>(picker, "BoardWordSearch").Text = "bill";
					UIRegressionTests.Pump();
					Check(listBox.Items.Count == 1 && listBox.ItemsSource.Cast<BoardPickRow>().Single().Card.english == "the bill", "Word picker filters the collection");
					Find<TextBox>(picker, "BoardWordSearch").Text = "";
					UIRegressionTests.Pump();
					Check(listBox.ItemsSource.Cast<BoardPickRow>().First().Selected, "Selections survive word-picker search changes");
					Find<Button>(picker, "UseBoardWords").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					Check(picker.Result.words.Count == 3, "Word picker applies selected vocabulary as board snapshots");
				});
				BoardBlock editBlock = new BoardBlock
				{
					kind = "cloze",
					title = "New exercise"
				};
				Dialog(delegate
				{
					BoardBlockEditor boardBlockEditor = new BoardBlockEditor(editBlock);
					boardBlockEditor.Owner = main;
					boardBlockEditor.ShowDialog();
				}, delegate(BoardBlockEditor editorWindow)
				{
					editorWindow.GapRows[0].Sentence.Text = "Nothing hidden";
					editorWindow.GapRows[0].Missing.Text = "";
					Check(!editorWindow.Apply() && editorWindow.Result == null, "The block editor keeps invalid exercises open for correction");
					editorWindow.GapRows[0].Sentence.Text = "Known since 2020.";
					editorWindow.GapRows[0].Missing.Text = "2020";
					Check(editorWindow.Apply() && editorWindow.Result.text.Contains("[[2020]]"), "The block editor applies a corrected exercise");
				});
				panel.SetPractice(value: true);
				UIRegressionTests.Pump();
				TextBox[] array2 = (from b in UIRegressionTests.Find<TextBox>(panel)
					where b.Name == "BoardBlankAnswer"
					select b).ToArray();
				Check(array2.Length == 2, "Practise mode provides inputs for every hidden word");
				array2[0].Text = "like";
				array2[1].Text = "check";
				Button[] array3 = (from b in UIRegressionTests.Find<Button>(panel)
					where b.Name == "CheckBoardAnswers"
					select b).ToArray();
				array3[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Check(UIRegressionTests.Find<TextBlock>(panel).Any((TextBlock t) => t.Name == "BoardExerciseResult" && t.Text == "2 / 2 correct"), "Cloze answers are checked in the running board UI");
				RadioButton[] array4 = UIRegressionTests.Find<RadioButton>(panel).ToArray();
				array4[1].IsChecked = true;
				array3[1].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Check(UIRegressionTests.Find<TextBlock>(panel).Any((TextBlock t) => t.Name == "BoardExerciseResult" && t.Text == "0 / 1 correct"), "Multiple choice identifies an incorrect answer");
				array4[0].IsChecked = true;
				array3[1].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Check(UIRegressionTests.Find<TextBlock>(panel).Any((TextBlock t) => t.Name == "BoardExerciseResult" && t.Text == "1 / 1 correct"), "Multiple choice accepts the correct answer");
				Check(!panel.IsDirty, "Practising does not change the saved board");
				panel.SetPractice(value: false);
				panel.NewBoard();
				Find<TextBox>(panel, "BoardTitle").Text = "Unsaved test";
				Dialog(delegate
				{
					main.Switch("cards");
				}, delegate(BoardLeaveWindow leave)
				{
					ClickButton(leave, "Cancel").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				});
				Check(UIRegressionTests.Find<BoardsPanel>(main).Any() && panel.IsDirty, "Cancelling the unsaved-changes prompt keeps the board open");
				Dialog(delegate
				{
					main.Switch("cards");
				}, delegate(BoardLeaveWindow leave)
				{
					ClickButton(leave, "Save").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				});
				Check(new BoardRepository(store.Root).Book.boards.Any((StudyBoard b) => b.title == "Unsaved test") && UIRegressionTests.Find<ScrollViewer>(main).Any((ScrollViewer s) => s.Name == "CardScroll"), "Saving on navigation persists the board before returning to vocabulary");
				main.Switch("boards");
				panel.NewBoard();
				Find<TextBox>(panel, "BoardTitle").Text = "Discard me";
				Dialog(delegate
				{
					main.Switch("cards");
				}, delegate(BoardLeaveWindow leave)
				{
					ClickButton(leave, "Discard changes").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				});
				Check(!new BoardRepository(store.Root).Book.boards.Any((StudyBoard b) => b.title == "Discard me"), "Discarding an unsaved board leaves no stored draft");
				main.Switch("boards");
				panel.OpenBoard(studyBoard.id);
				panel.DuplicateBoard();
				string id2 = panel.Draft.id;
				Check(id2 != studyBoard.id && panel.Draft.blocks.Count == 5, "Duplicating a board creates a new independent board");
				Check(panel.SaveBoard() && new BoardRepository(store.Root).Book.boards.Count == 3, "A duplicated board survives restart independently of the original");
				panel.Repository.Delete(id2);
				Check(new BoardRepository(store.Root).Book.boards.Count == 2 && store.Data.cards.Count == 3, "Deleting a board keeps vocabulary cards and the other boards");
				Check(panel.OpenBoard(studyBoard.id) && panel.Draft.id == studyBoard.id, "An original board can be reopened after deleting its duplicate");
				Find<TextBox>(panel, "BoardTitle").Text = "At the cafe";
				panel.SaveBoard();
				main.Width = 1280.0;
				main.Height = 820.0;
				main.UpdateLayout();
				UIRegressionTests.Pump();
				NativeTests.Screenshot(main, Path.Combine(output, "Boards-editor.png"));
				panel.SetPractice(value: true);
				main.UpdateLayout();
				UIRegressionTests.Pump();
				NativeTests.Screenshot(main, Path.Combine(output, "Boards-practice.png"));
				panel.SetPractice(value: false);
				main.Width = 680.0;
				main.Height = 540.0;
				main.UpdateLayout();
				UIRegressionTests.Pump();
				Check(Find<TextBox>(panel, "BoardTitle").ActualWidth > 100.0 && Find<BoardsPanel>(main, "BoardsWorkspace").ActualWidth > 600.0, "Boards use the available width in a small native window");
				NativeTests.Screenshot(main, Path.Combine(output, "Boards-small-window.png"));
				main.Width = 1280.0;
				main.Height = 820.0;
				main.UpdateLayout();
				StudyBoard studyBoard3 = new StudyBoard();
				studyBoard3.blocks = new List<BoardBlock>
				{
					new BoardBlock
					{
						kind = "text",
						title = "Half block",
						text = "Retain half width",
						span = 1
					}
				};
				StudyBoard source = studyBoard3;
				BoardCanvas root = BoardCanvas.Snapshot(source);
				Check(UIRegressionTests.Find<BoardTile>(root).Single().Width == 430.0, "A single half-width block keeps its width in PNG output");
				BoardExport.Png(studyBoard, Path.Combine(output, "Cafe-board.png"));
				FrameworkElement frameworkElement = BoardExport.Build(studyBoard);
				Check((double)new BitmapImage(new Uri(Path.GetFullPath(Path.Combine(output, "Cafe-board.png")))).PixelWidth == frameworkElement.Width * 2.0, "Whole-board PNG width follows the actual board instead of an A4 page");
				StudyBoard studyBoard4 = new StudyBoard();
				studyBoard4.title = "Long board";
				studyBoard4.blocks = new List<BoardBlock>
				{
					new BoardBlock
					{
						kind = "text",
						title = "Long text",
						text = string.Join("\n", from num in Enumerable.Range(1, 145)
							select "Line " + num.ToString("D3") + ": The complete text remains in the image.")
					}
				};
				StudyBoard board = studyBoard4;
				BoardExport.Png(board, Path.Combine(output, "Long-board.png"));
				BitmapImage bitmapImage = new BitmapImage(new Uri(Path.GetFullPath(Path.Combine(output, "Long-board.png"))));
				Check(bitmapImage.PixelHeight > 5200, "A long board is saved as a single full-height PNG");
				Button button3 = Find<Button>(panel, "ExportBoard");
				Check(UIRegressionTests.Find<TextBlock>(button3).Any((TextBlock t) => t.Text == "Save PNG") && button3.ContextMenu == null, "The board has a single direct Save PNG action");
				Check(typeof(BoardExport).GetMethod("Pdf") == null && typeof(BoardExport).Assembly.GetType("Vocab.BoardExportWindow") == null && typeof(BoardExport).Assembly.GetType("Vocab.BoardPrint") == null, "PDF generation and print preview are removed from the application");
				panel.NewBoard();
				Find<TextBox>(panel, "BoardTitle").Text = "Close protection";
				Dialog(delegate
				{
					main.Close();
				}, delegate(BoardLeaveWindow leave)
				{
					ClickButton(leave, "Cancel").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				});
				Check(main.IsVisible && panel.IsDirty, "Cancelling application close keeps an unsaved board intact");
				Dialog(delegate
				{
					main.Close();
				}, delegate(BoardLeaveWindow leave)
				{
					ClickButton(leave, "Discard changes").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				});
				Check(!new BoardRepository(store.Root).Book.boards.Any((StudyBoard b) => b.title == "Close protection"), "Discarding on application close does not create a saved board");
				main = null;
				Check(new BoardRepository(store.Root).Book.boards.Count == 2 && new Store(store.Root).Data.cards.Count == 3, "Boards and vocabulary survive closing and reopening the application");
				File.WriteAllText(Path.Combine(output, "boards-test-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				return 0;
			}
			catch (Exception ex4)
			{
				File.WriteAllText(Path.Combine(output, "boards-test-error.txt"), ex4.ToString());
				File.WriteAllText(Path.Combine(output, "boards-test-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					error = ex4.Message
				}));
				return 1;
			}
			finally
			{
				if (main != null)
				{
					BoardsPanel boardsPanel = UIRegressionTests.Find<BoardsPanel>(main).FirstOrDefault();
					if (boardsPanel != null && boardsPanel.IsDirty)
					{
						boardsPanel.SaveBoard();
					}
					main.Close();
				}
			}
		}
	}
}
