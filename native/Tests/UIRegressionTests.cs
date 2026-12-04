using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Vocab
{
	public static class UIRegressionTests
	{
		private struct NativeRect
		{
			public int left;

			public int top;

			public int right;

			public int bottom;
		}

		private struct NativePoint
		{
			public int x;

			public int y;
		}

		private struct MonitorInfo
		{
			public int size;

			public NativeRect monitor;

			public NativeRect work;

			public uint flags;
		}

		private static List<string> checks = new List<string>();

		private static void Check(bool value, string message)
		{
			if (!value)
			{
				throw new Exception(message);
			}
			checks.Add(message);
		}

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

		[DllImport("user32.dll")]
		private static extern bool ClientToScreen(IntPtr window, ref NativePoint point);

		[DllImport("user32.dll")]
		private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

		public static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
		{
			if (root is FrameworkElement page && page.Name == "NavigationPage" && page.Visibility == Visibility.Hidden)
			{
				yield break;
			}
			if (root is T)
			{
				yield return (T)root;
			}
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				foreach (T item in Find<T>(VisualTreeHelper.GetChild(root, i)))
				{
					yield return item;
				}
			}
		}

		public static void Pump()
		{
			DispatcherFrame frame = new DispatcherFrame();
			Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, (Action)delegate
			{
				frame.Continue = false;
			});
			Dispatcher.PushFrame(frame);
		}

		public static int Run(string output)
		{
			Directory.CreateDirectory(output);
			try
			{
				Store store = new Store(Path.Combine(output, "ui-data-" + Guid.NewGuid().ToString("N")));
				LanguageChoice languageChoice = SelfTests.Language("en");
				EditorWindow editorWindow = new EditorWindow(store, languageChoice, null);
				NativeTests.ShowOffscreen(editorWindow);
				foreach (KeyValuePair<string, ComboBox> choice in editorWindow.Choices)
				{
					ComboBox box = choice.Value;
					box.BringIntoView();
					Pump();
					box.ApplyTemplate();
					Popup popup = (Popup)box.Template.FindName("PART_Popup", box);
					popup.Child.Opacity = 0.0;
					ToggleButton toggleButton = (ToggleButton)box.Template.FindName("DropDownToggle", box);
					Check(toggleButton.ClickMode == ClickMode.Press, choice.Key + " dropdown opens on press without capturing the following item click");
					typeof(ToggleButton).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(toggleButton, null);
					Pump();
					Check(box.IsDropDownOpen, choice.Key + " arrow opens the menu");
					popup.Child.UpdateLayout();
					ComboBoxItem[] source = (from index in Enumerable.Range(0, box.Items.Count)
						select box.ItemContainerGenerator.ContainerFromIndex(index) as ComboBoxItem).ToArray();
					Check(source.All((ComboBoxItem comboBoxItem2) => comboBoxItem2 != null && comboBoxItem2.ActualHeight > 0.0), choice.Key + " dropdown displays all options");
					Check(source.SelectMany((ComboBoxItem root) => Find<TextBlock>(root)).Any((TextBlock t) => !string.IsNullOrEmpty(t.Text)), choice.Key + " dropdown labels are visible");
					source.Last().RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
					{
						RoutedEvent = Mouse.MouseUpEvent
					});
					Check(Convert.ToString(box.SelectedValue) != "" && !box.IsDropDownOpen, choice.Key + " item click selects and closes the menu");
				}
				Check(editorWindow.Capture().level == "C1" && editorWindow.Capture().status == "known" && editorWindow.Capture().register == "Slang", "Native editor captures the chosen level, status and register");
				editorWindow.TextFields["english"].Text = "Choice persistence";
				editorWindow.Save();
				Card card = new Store(store.Root).Data.cards.Single();
				Check(card.level == "C1" && card.status == "known" && card.register == "Slang", "Selected metadata persists after Save");
				EditorWindow editorWindow2 = new EditorWindow(store, languageChoice, store.Data.cards[0]);
				NativeTests.ShowOffscreen(editorWindow2);
				foreach (KeyValuePair<string, ComboBox> choice2 in editorWindow2.Choices)
				{
					ComboBox box2 = choice2.Value;
					box2.BringIntoView();
					Pump();
					box2.ApplyTemplate();
					Popup popup2 = (Popup)box2.Template.FindName("PART_Popup", box2);
					popup2.Child.Opacity = 0.0;
					int i;
					for (i = 0; i < box2.Items.Count; i++)
					{
						ToggleButton obj = (ToggleButton)box2.Template.FindName("DropDownToggle", box2);
						typeof(ToggleButton).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(obj, null);
						Pump();
						ComboBoxItem comboBoxItem = (ComboBoxItem)box2.ItemContainerGenerator.ContainerFromIndex(i);
						comboBoxItem.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
						{
							RoutedEvent = Mouse.MouseUpEvent
						});
						Pump();
						Check(Convert.ToString(box2.SelectedValue) == ((Choice)box2.Items[i]).Value && !box2.IsDropDownOpen && Find<TextBlock>(box2).Any((TextBlock t) => t.Text == ((Choice)box2.Items[i]).Label), "Editing can select and display " + choice2.Key + " / " + ((Choice)box2.Items[i]).Label);
					}
				}
				ScrollViewer scrollViewer = Find<ScrollViewer>(editorWindow2).First((ScrollViewer s) => s.Content is StackPanel);
				scrollViewer.ScrollToEnd();
				Pump();
				NativeTests.Screenshot(editorWindow2, Path.Combine(output, "Metadata-and-tags.png"));
				editorWindow2.Close();
				StackPanel[] array = (from p in Find<StackPanel>(editorWindow)
					where p.Name == "SectionChoices" || p.Name == "TopicChoices"
					select p).ToArray();
				Check(array.Length == 2 && array.All((StackPanel p) => ((Border)((Border)p.Parent).Parent).Background == Brushes.White), "Section and topic checkboxes have white inset panels");
				for (int num = 0; num < 120; num++)
				{
					store.Data.cards.Add(new Card
					{
						english = "Card " + num,
						russian = "Translation",
						example = "An example sentence.",
						level = "B1"
					});
				}
				MainWindow mainWindow = new MainWindow(store, languageChoice);
				NativeTests.ShowOffscreen(mainWindow);
				Pump();
				ScrollViewer scrollViewer2 = Find<ScrollViewer>(mainWindow).Single((ScrollViewer s) => s.Name == "CardScroll");
				CenteredCardsPanel cards = Find<CenteredCardsPanel>(mainWindow).Single();
				mainWindow.Width = 2100.0;
				mainWindow.UpdateLayout();
				var source2 = (from FrameworkElement frameworkElement2 in cards.Children
					select new
					{
						element = frameworkElement2,
						p = frameworkElement2.TranslatePoint(default(Point), cards)
					} into anon
					group anon by Math.Round(anon.p.Y)).ToArray();
				Check(source2.All(row => Math.Abs(row.Min(p => p.p.X) - (cards.ActualWidth - row.Max(p => p.p.X + p.element.ActualWidth))) < 2.0), "Card rows center after resizing the native window");
				CenteredCardsPanel partial = new CenteredCardsPanel();
				for (int num2 = 0; num2 < 7; num2++)
				{
					partial.Children.Add(new Border
					{
						Width = 335.0,
						Height = 100.0,
						Margin = new Thickness(3.5, 0.0, 3.5, 7.0)
					});
				}
				partial.Measure(new Size(1100.0, double.PositiveInfinity));
				partial.Arrange(new Rect(0.0, 0.0, 1100.0, partial.DesiredSize.Height));
				var source3 = (from FrameworkElement frameworkElement2 in partial.Children
					select new
					{
						element = frameworkElement2,
						p = frameworkElement2.TranslatePoint(default(Point), partial)
					} into anon
					group anon by Math.Round(anon.p.Y)).ToArray();
				Check(source3.First().Count() == 3 && source3.Last().Count() == 1 && source3.All(row => Math.Abs(row.Min(p => p.p.X) - (partial.ActualWidth - row.Max(p => p.p.X + p.element.ActualWidth))) < 2.0), "An incomplete last row is centered as well as full rows");
				mainWindow.Width = 1500.0;
				mainWindow.UpdateLayout();
				scrollViewer2.ScrollToEnd();
				Pump();
				double verticalOffset = scrollViewer2.VerticalOffset;
				UIElement objA = cards.Children[0];
				Button button = Find<Button>(mainWindow).Single((Button b) => b.Name == "MoreCards");
				button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Pump();
				Check(cards.Children.Count == 96 && object.ReferenceEquals(objA, cards.Children[0]) && Math.Abs(scrollViewer2.VerticalOffset - verticalOffset) < 1.0, "Show more appends cards without replacing the list or changing the scroll position");
				Button button2 = Find<Button>(mainWindow).Single((Button b) => b.Name == "BackToTop");
				Check(button2.Visibility == Visibility.Visible, "Back to top appears after scrolling");
				NativeTests.Screenshot(mainWindow, Path.Combine(output, "Back-to-top.png"));
				button2.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Pump();
				Check(scrollViewer2.VerticalOffset == 0.0 && button2.Visibility == Visibility.Collapsed, "Back to top returns to the first cards and hides");
				NativeTests.Screenshot(mainWindow, Path.Combine(output, "Centered-cards.png"));
				Button[] array2 = (from b in Find<Button>(mainWindow)
					where b.Name.StartsWith("Caption")
					select b).ToArray();
				Check(array2.Length == 3 && array2.All((Button b) => ((Image)b.Content).Margin == new Thickness(0.0) && ((Image)b.Content).ActualWidth == 16.0 && ((Image)b.Content).ActualHeight == 16.0), "Close, minimize and maximize graphics fit their buttons without clipping");
				IntPtr handle = new WindowInteropHelper(mainWindow).Handle;
				GetWindowRect(handle, out var rect);
				NativePoint point = default(NativePoint);
				ClientToScreen(handle, ref point);
				Check(point.y - rect.top < 2, "There is no native white strip above the custom title bar");
				mainWindow.Opacity = 0.0;
				Button button3 = array2.Single((Button b) => b.Name == "CaptionMaximize");
				button3.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Pump();
				mainWindow.UpdateLayout();
				Check(mainWindow.WindowState == WindowState.Maximized, "Maximize button expands the native window");
				MonitorInfo info = new MonitorInfo
				{
					size = Marshal.SizeOf(typeof(MonitorInfo))
				};
				GetMonitorInfo(MonitorFromWindow(handle, 2u), ref info);
				FrameworkElement frameworkElement = (FrameworkElement)mainWindow.Content;
				Point point2 = frameworkElement.PointToScreen(default(Point));
				Point point3 = frameworkElement.PointToScreen(new Point(frameworkElement.ActualWidth, frameworkElement.ActualHeight));
				File.WriteAllText(Path.Combine(output, "maximized-bounds.json"), Json.Write(new
				{
					visual = new
					{
						left = point2.X,
						top = point2.Y,
						right = point3.X,
						bottom = point3.Y
					},
					work = info.work
				}));
				Check(point2.X >= (double)(info.work.left - 1) && point2.Y >= (double)(info.work.top - 1) && point3.X <= (double)(info.work.right + 1) && point3.Y <= (double)(info.work.bottom + 1), "Maximized content stays inside the monitor work area above the taskbar");
				NativeTests.Screenshot(mainWindow, Path.Combine(output, "Maximized-layout.png"));
				button3.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Pump();
				Check(mainWindow.WindowState == WindowState.Normal, "Maximize button restores the original window size");
				array2.Single((Button b) => b.Name == "CaptionMinimize").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Pump();
				Check(mainWindow.WindowState == WindowState.Minimized, "Minimize button minimizes the native window");
				SystemCommands.RestoreWindow(mainWindow);
				Pump();
				bool closed = false;
				mainWindow.Closed += delegate
				{
					closed = true;
				};
				array2.Single((Button b) => b.Name == "CaptionClose").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				Pump();
				Check(closed, "Close button closes the native window");
				Card card2 = new Card();
				card2.status = "new";
				WrapPanel wrapPanel = CardView.Tags(card2);
				Check(((Border)wrapPanel.Children[0]).Background == Brushes.Maroon, "New status uses the original dark red color");
				Card card3 = new Card();
				card3.example = "First example.\nSecond example.\nThird example.";
				card3.dialogs = new List<Dialogue>
				{
					new Dialogue
					{
						lines = new List<Line>
						{
							new Line
							{
								text = "A line"
							},
							new Line
							{
								speaker = "B",
								text = "B line"
							}
						}
					}
				};
				Card c = card3;
				StackPanel stackPanel = CardView.Examples(c);
				Check(stackPanel.Children.OfType<DottedDivider>().Count() == 3, "Faint dashed lines separate example rows and the dialogue");
				Retro.SavePng(CardView.Content(store, c, export: true), Path.Combine(output, "Separated-examples.png"), 600, 2);
				Check(Find<DottedDivider>(CardView.Content(store, c)).Count() == 3, "Details and PNG export share the same separators");
				File.WriteAllText(Path.Combine(output, "ui-regression-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				return 0;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(output, "ui-regression-error.txt"), ex.ToString());
				return 1;
			}
		}
	}
}
