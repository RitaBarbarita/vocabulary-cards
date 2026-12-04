using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Vocab
{
	public static class BugFixTests
	{
		private static readonly List<string> checks = new List<string>();

		private static void Check(bool ok, string message)
		{
			if (!ok)
			{
				throw new Exception(message);
			}
			checks.Add(message);
		}

		private static T Find<T>(DependencyObject root, string name) where T : FrameworkElement
		{
			return UIRegressionTests.Find<T>(root).Single((T e) => e.Name == name);
		}

		private static void Dialog<T>(Action open, Action<T> inspect) where T : Window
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
			open();
			UIRegressionTests.Pump();
			if (failure != null)
			{
				throw failure;
			}
		}

		private static void MakeImage(string path)
		{
			DrawingVisual drawingVisual = new DrawingVisual();
			using (DrawingContext drawingContext = drawingVisual.RenderOpen())
			{
				drawingContext.DrawRectangle(Brushes.Teal, null, new Rect(0.0, 0.0, 1600.0, 900.0));
				drawingContext.DrawRectangle(Brushes.Gold, null, new Rect(150.0, 150.0, 600.0, 600.0));
				drawingContext.DrawRectangle(Brushes.Crimson, null, new Rect(850.0, 150.0, 600.0, 600.0));
			}
			RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap(1600, 900, 96.0, 96.0, PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
			pngBitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
			using (FileStream stream = File.Create(path))
			{
				pngBitmapEncoder.Save(stream);
			}
		}

		public static int Run(string output)
		{
			Directory.CreateDirectory(output);
			MainWindow main = null;
			try
			{
				Store store = new Store(Path.Combine(output, "data-" + Guid.NewGuid().ToString("N")));
				Card card = new Card
				{
					english = "for / since / ago",
					russian = "for — в течение; since — с; ago — назад",
					example = "I've known her since 2020. Я знаю её с 2020 года.\nIt costs 120. It was 3.5 yesterday.\r\n1. First numbered example.\r2. Second numbered example.",
					exampleTr = "Перевод примера остаётся читаемым.",
					explanation = "FOR → период: for five years\nSINCE → начальная точка: since 2021\nAGO → назад от настоящего: five years ago",
					level = "A2",
					status = "known",
					register = "Neutral",
					sections = new List<string> { "Grammar" },
					topics = new List<string> { "Time" }
				};
				StackPanel stackPanel = CardView.Examples(card);
				string[] source = (from t in UIRegressionTests.Find<TextBlock>(stackPanel)
					select t.Text).ToArray();
				Check(source.Contains("I've known her since 2020. Я знаю её с 2020 года."), "A sentence ending with 2020 stays intact");
				Check(source.Contains("It costs 120. It was 3.5 yesterday.") && !source.Contains("2"), "Integers and decimals do not create spurious example rows");
				Check(stackPanel.Children.OfType<DottedDivider>().Count() == 3 && source.Contains("2. Second numbered example."), "CRLF, LF and CR separate examples and preserve numbering");
				string text = Path.Combine(output, "attachment.png");
				MakeImage(text);
				Attachment attachment = new Attachment();
				attachment.id = "fixture";
				attachment.name = "Example image.png";
				attachment.type = "image/png";
				attachment.size = new FileInfo(text).Length;
				Attachment attachment2 = attachment;
				File.Copy(text, store.ImagePath(attachment2.id));
				card.attachments.Add(attachment2);
				FrameworkElement frameworkElement = CardView.Content(store, card, export: true);
				string path = Path.Combine(output, "Fixed-card.png");
				Retro.SavePng(frameworkElement, path, 600, 2);
				Check((from t in UIRegressionTests.Find<TextBlock>(frameworkElement)
					where t.Text == card.russian || t.Text == card.exampleTr
					select t).All((TextBlock t) => t.Foreground == Brushes.Black), "Card and example translations use black in PNG");
				WrapPanel tags = Find<WrapPanel>(frameworkElement, "CardTags");
				Point[] array = (from FrameworkElement t in tags.Children
					select t.TranslatePoint(default(Point), tags)).ToArray();
				Check(array.Length == 2 && Math.Abs(array[0].Y - array[1].Y) < 1.0 && array[1].X > array[0].X, "Section and topic tags share a horizontal row in the actual PNG layout");
				FrameworkElement details = CardView.Content(store, card);
				details.Measure(new Size(600.0, double.PositiveInfinity));
				details.Arrange(new Rect(details.DesiredSize));
				details.UpdateLayout();
				Check(!UIRegressionTests.Find<Image>(frameworkElement).Any((Image i) => i.Source is BitmapSource && ((BitmapSource)i.Source).PixelWidth > 100)
					&& UIRegressionTests.Find<Image>(details).Count() > UIRegressionTests.Find<Image>(frameworkElement).Count()
					&& UIRegressionTests.Find<TextBlock>(details).Any((TextBlock t) => t.Text == "Attached images")
					&& !UIRegressionTests.Find<TextBlock>(frameworkElement).Any((TextBlock t) => t.Text == "Attached images"), "Attached images stay in the details window but are left out of the PNG");
				FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(new BitmapImage(new Uri(Path.GetFullPath(path))), PixelFormats.Bgra32, null, 0.0);
				byte[] array2 = new byte[formatConvertedBitmap.PixelWidth * formatConvertedBitmap.PixelHeight * 4];
				formatConvertedBitmap.CopyPixels(array2, formatConvertedBitmap.PixelWidth * 4, 0);
				int num = 0;
				int num2 = 0;
				int num3 = 0;
				for (int num4 = 0; num4 < array2.Length; num4 += 4)
				{
					if (array2[num4] == 128 && array2[num4 + 1] == 128 && array2[num4 + 2] == 0)
					{
						num++;
					}
					if (array2[num4] == 0 && array2[num4 + 1] == 215 && array2[num4 + 2] == byte.MaxValue)
					{
						num2++;
					}
					if (array2[num4] == 60 && array2[num4 + 1] == 20 && array2[num4 + 2] == 220)
					{
						num3++;
					}
				}
				Check(num == 0 && num2 == 0 && num3 == 0 && formatConvertedBitmap.PixelHeight < 1600, "Saved PNG has no attachment pixels and stays short (" + formatConvertedBitmap.PixelHeight + " px)");
				card.attachments.Add(new Attachment
				{
					id = "missing",
					name = "Missing image.png"
				});
				File.WriteAllText(store.ImagePath("broken"), "not an image");
				card.attachments.Add(new Attachment
				{
					id = "broken",
					name = "Damaged image.png"
				});
				Retro.SavePng(CardView.Content(store, card, export: true), Path.Combine(output, "Unavailable-images.png"), 600, 2);
				Check(ok: true, "Missing or damaged attachments do not prevent PNG export");
				card.attachments.RemoveRange(1, 2);
				for (int num5 = 0; num5 < 130; num5++)
				{
					store.Data.cards.Add(new Card
					{
						english = "Word " + num5.ToString("D3"),
						russian = "Translation",
						example = "An example sentence.",
						level = "B1"
					});
				}
				store.Data.cards.Add(card);
				store.Save();
				main = new MainWindow(store, SelfTests.Language("ru"));
				NativeTests.ShowOffscreen(main);
				UIRegressionTests.Pump();
				main.ShowMoreCards();
				ScrollViewer scrollViewer = Find<ScrollViewer>(main, "CardScroll");
				scrollViewer.ScrollToEnd();
				UIRegressionTests.Pump();
				double verticalOffset = scrollViewer.VerticalOffset;
				Check(verticalOffset > 1000.0, "Regression starts deep in a list with 96 loaded cards");
				Card edited = store.Data.cards[80];
				Dialog<DetailWindow>(delegate
				{
					main.Detail(edited);
				}, delegate
				{
				});
				Check(object.ReferenceEquals(scrollViewer, Find<ScrollViewer>(main, "CardScroll")) && Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0, "Closing card details preserves the list and its position");
				Dialog<EditorWindow>(delegate
				{
					main.Edit(edited);
				}, delegate
				{
				});
				Check(object.ReferenceEquals(scrollViewer, Find<ScrollViewer>(main, "CardScroll")) && Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0, "Cancelling editing preserves the list and its position");
				Dialog(delegate
				{
					main.Edit(edited);
				}, delegate(EditorWindow w)
				{
					w.TextFields["russian"].Text = "Updated translation";
					w.Save();
				});
				scrollViewer = Find<ScrollViewer>(main, "CardScroll");
				Check(Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0 && Find<CenteredCardsPanel>(main, "CardItems").Children.Count == 96, "Saving edits preserves the scroll offset and previously loaded cards");
				Check(new Store(store.Root).Data.cards[80].russian == "Updated translation", "Edits remain saved after reopening the database");
				Dialog(delegate
				{
					main.Detail(edited);
				}, delegate(DetailWindow w)
				{
					Button editButton = UIRegressionTests.Find<Button>(w).Single((Button b) => UIRegressionTests.Find<TextBlock>(b).Any((TextBlock t) => t.Text == "Edit"));
					Dialog(delegate
					{
						editButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					}, delegate(EditorWindow e)
					{
						e.TextFields["russian"].Text = "Edited from details";
						e.Save();
					});
				});
				scrollViewer = Find<ScrollViewer>(main, "CardScroll");
				Check(Math.Abs(scrollViewer.VerticalOffset - verticalOffset) < 1.0 && Find<CenteredCardsPanel>(main, "CardItems").Children.Count == 96, "Details to editor to Save returns to the same place");
				Dialog(delegate
				{
					main.Detail(card);
				}, delegate(DetailWindow w)
				{
					Check(UIRegressionTests.Find<TextBlock>(w).Single((TextBlock t) => t.Text == card.russian).Foreground == Brushes.Black, "Opened card translation is black");
					Button open = Find<Button>(w, "OpenAttachedImage");
					Dialog(delegate
					{
						open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					}, delegate(ImageViewerWindow viewer)
					{
						Image image = Find<Image>(viewer, "FullSizeImage");
						BitmapSource bitmapSource = (BitmapSource)image.Source;
						Check(bitmapSource.PixelWidth == 1600 && bitmapSource.PixelHeight == 900 && image.Width == 1600.0 && image.Height == 900.0, "One image click opens the original resolution at 100 percent");
						viewer.SetFit(value: true);
						viewer.UpdateLayout();
						Check(image.Width < 1600.0 && Math.Abs(image.Width / image.Height - 1.7777777777777777) < 0.001, "Fit to window retains the image proportions");
						viewer.SetFit(value: false);
						viewer.UpdateLayout();
						Check(image.Width == 1600.0 && image.Height == 900.0, "100 percent restores original dimensions");
					});
				});
				main.Switch("table");
				UIRegressionTests.Pump();
				edited = store.Data.cards.Single((Card c) => c.id == edited.id);
				DataGrid dataGrid = UIRegressionTests.Find<DataGrid>(main).Single();
				dataGrid.Items.SortDescriptions.Add(new SortDescription("english", ListSortDirection.Descending));
				dataGrid.SelectedItem = edited;
				dataGrid.UpdateLayout();
				ScrollViewer scrollViewer2 = UIRegressionTests.Find<ScrollViewer>(dataGrid).First();
				scrollViewer2.ScrollToVerticalOffset(60.0);
				scrollViewer2.ScrollToHorizontalOffset(200.0);
				UIRegressionTests.Pump();
				double verticalOffset2 = scrollViewer2.VerticalOffset;
				double horizontalOffset = scrollViewer2.HorizontalOffset;
				Dialog(delegate
				{
					main.Edit(edited);
				}, delegate(EditorWindow w)
				{
					w.TextFields["russian"].Text = "Table edit";
					w.Save();
				});
				dataGrid = UIRegressionTests.Find<DataGrid>(main).Single();
				scrollViewer2 = UIRegressionTests.Find<ScrollViewer>(dataGrid).First();
				Check(Math.Abs(scrollViewer2.VerticalOffset - verticalOffset2) < 1.0 && Math.Abs(scrollViewer2.HorizontalOffset - horizontalOffset) < 1.0, "Table editing preserves both scroll directions");
				Check(dataGrid.SelectedItem is Card && ((Card)dataGrid.SelectedItem).id == edited.id && dataGrid.Items.SortDescriptions.Single().Direction == ListSortDirection.Descending, "Table editing preserves selection and sorting");
				main.Close();
				main = null;
				Check(AppInfo.Name == "Vocabulary Database" && AppInfo.ExecutableName == "VocabularyDatabase.exe" && AppInfo.RegistryPath.EndsWith("\\EnglishVocabDB"), "Edition without AI keeps its name, executable and installer registration");
				Check(AppInfo.DataDirectory.EndsWith("English Vocab DB") && !typeof(Card).Assembly.GetTypes().Any(t => t.Name == "AI" || t.Name == "LocalApp" || t.Name == "PrepareWindow" || t.Name == "AIPreferences"), "Existing cards stay where they were; no AI engine, assistant or setup classes");
				File.WriteAllText(Path.Combine(output, "bug-fix-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				return 0;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(output, "bug-fix-error.txt"), ex.ToString());
				File.WriteAllText(Path.Combine(output, "bug-fix-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					error = ex.Message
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
