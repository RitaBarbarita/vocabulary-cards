using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
	public static class BoardsPngTests
	{
		private static readonly List<string> checks = new List<string>();

		private static void Check(bool condition, string message)
		{
			if (!condition)
			{
				throw new Exception(message);
			}
			checks.Add(message);
		}

		private static BoardTile Tile(DependencyObject root, string id)
		{
			return UIRegressionTests.Find<BoardTile>(root).Single((BoardTile t) => t.Block.id == id);
		}

		private static FrameworkElement Layout(StudyBoard board)
		{
			FrameworkElement frameworkElement = BoardExport.Build(board);
			frameworkElement.Measure(new Size(frameworkElement.Width, double.PositiveInfinity));
			frameworkElement.Arrange(new Rect(0.0, 0.0, frameworkElement.Width, frameworkElement.DesiredSize.Height));
			frameworkElement.UpdateLayout();
			return frameworkElement;
		}

		private static byte[] Pixels(FrameworkElement tile)
		{
			DrawingVisual drawingVisual = new DrawingVisual();
			using (DrawingContext drawingContext = drawingVisual.RenderOpen())
			{
				drawingContext.DrawRectangle(new VisualBrush(tile)
				{
					Stretch = Stretch.Fill
				}, null, new Rect(0.0, 0.0, tile.ActualWidth, tile.ActualHeight));
			}
			RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap((int)tile.ActualWidth, (int)tile.ActualHeight, 96.0, 96.0, PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] array = new byte[renderTargetBitmap.PixelWidth * renderTargetBitmap.PixelHeight * 4];
			renderTargetBitmap.CopyPixels(array, renderTargetBitmap.PixelWidth * 4, 0);
			return array;
		}

		public static StudyBoard Fixture()
		{
			BoardBlock boardBlock = new BoardBlock();
			boardBlock.kind = "words";
			boardBlock.title = "Words";
			boardBlock.display = "details";
			boardBlock.x = 9.0;
			boardBlock.y = 10.0;
			boardBlock.width = 430.0;
			boardBlock.height = 1000.0;
			BoardBlock boardBlock2 = boardBlock;
			string[] array = new string[6] { "turn out", "manage to", "put off", "be supposed to", "run out of", "figure out" };
			foreach (string word in array)
			{
				boardBlock2.words.Add(new BoardWord
				{
					word = word,
					translation = "Слово и перевод",
					explanation = string.Join(" ", Enumerable.Repeat("A useful expression for everyday conversations.", 3))
				});
			}
			BoardBlock boardBlock3 = new BoardBlock();
			boardBlock3.kind = "dialogue";
			boardBlock3.title = "Dialogue";
			boardBlock3.x = 451.0;
			boardBlock3.y = 11.0;
			boardBlock3.width = 327.0;
			boardBlock3.height = 200.0;
			boardBlock3.lines = new List<Line>
			{
				new Line
				{
					speaker = "A",
					text = "Are you supposed to finish the report today?"
				},
				new Line
				{
					speaker = "B",
					text = "Yes, but I ran out of time yesterday, so I put it off."
				},
				new Line
				{
					speaker = "A",
					text = "Can you figure out what's wrong?"
				}
			};
			BoardBlock item = boardBlock3;
			BoardBlock boardBlock4 = new BoardBlock();
			boardBlock4.kind = "text";
			boardBlock4.title = "A short story";
			boardBlock4.x = 448.0;
			boardBlock4.y = 224.0;
			boardBlock4.width = 328.0;
			boardBlock4.height = 540.0;
			boardBlock4.runs = new List<BoardRun>
			{
				new BoardRun
				{
					text = "I managed to finish the report.",
					bold = true
				},
				new BoardRun
				{
					text = "\n" + string.Join("\n", Enumerable.Repeat("I was supposed to work on it, but I put it off until Thursday.", 10)),
					italic = true,
					underline = true
				}
			};
			BoardBlock boardBlock5 = boardBlock4;
			boardBlock5.text = BoardRich.Plain(boardBlock5.runs);
			BoardBlock boardBlock6 = new BoardBlock();
			boardBlock6.kind = "cloze";
			boardBlock6.title = "Fill in the blanks";
			boardBlock6.x = 448.0;
			boardBlock6.y = 777.0;
			boardBlock6.width = 328.0;
			boardBlock6.height = 167.0;
			boardBlock6.text = "I can't [[figure out]] how this app works.\nWe [[ran out of]] coffee, so I went to the shop.";
			BoardBlock item2 = boardBlock6;
			StudyBoard studyBoard = new StudyBoard();
			studyBoard.title = "Разобраться и успеть";
			studyBoard.blocks = new List<BoardBlock> { item, boardBlock5, item2, boardBlock2 };
			return studyBoard;
		}

		public static int Run(string output)
		{
			Directory.CreateDirectory(output);
			RetroWindow retroWindow = null;
			try
			{
				StudyBoard studyBoard = Fixture();
				string text = Json.Write(studyBoard);
				Store store = new Store(Path.Combine(output, "data"));
				BoardsPanel panel = new BoardsPanel(store);
				BoardCanvas boardCanvas = new BoardCanvas(panel, studyBoard, practice: false, null);
				retroWindow = new RetroWindow("Board layout reference", 1200.0, 900.0, resize: true);
				retroWindow.Body = new ScrollViewer
				{
					Content = boardCanvas
				};
				NativeTests.ShowOffscreen(retroWindow);
				retroWindow.UpdateLayout();
				UIRegressionTests.Pump();
				FrameworkElement imageView = Layout(studyBoard);
				UIRegressionTests.Find<BoardCanvas>(imageView).Single();
				Check(studyBoard.blocks.All((BoardBlock b) => Canvas.GetLeft(Tile(imageView, b.id)) == b.x && Canvas.GetTop(Tile(imageView, b.id)) == b.y), "PNG preserves every block's exact editor coordinates");
				Check(studyBoard.blocks.All((BoardBlock b) => Tile(imageView, b.id).ActualWidth == b.width && Tile(imageView, b.id).ActualHeight == b.height), "PNG preserves exact block widths and heights without reflow");
				Check(Canvas.GetTop(Tile(imageView, studyBoard.blocks[0].id)) == 11.0 && Canvas.GetTop(Tile(imageView, studyBoard.blocks[1].id)) == 224.0, "Right-column blocks stay beside the tall left column instead of moving underneath");
				bool flag = true;
				bool flag2 = true;
				foreach (BoardBlock block in studyBoard.blocks)
				{
					BoardTile boardTile = Tile(boardCanvas, block.id);
					BoardTile boardTile2 = Tile(imageView, block.id);
					TextBlock[] array = UIRegressionTests.Find<TextBlock>(boardTile).ToArray();
					TextBlock[] array2 = UIRegressionTests.Find<TextBlock>(boardTile2).ToArray();
					flag &= array.Length == array2.Length;
					for (int num = 0; num < Math.Min(array.Length, array2.Length); num++)
					{
						Point point = array[num].TranslatePoint(default(Point), boardTile);
						Point point2 = array2[num].TranslatePoint(default(Point), boardTile2);
						flag &= Math.Abs(point.X - point2.X) < 0.01 && Math.Abs(point.Y - point2.Y) < 0.01 && Math.Abs(array[num].ActualHeight - array2[num].ActualHeight) < 0.01 && Math.Abs(array[num].ActualWidth - array2[num].ActualWidth) < 0.01 && array[num].FontFamily.Source == array2[num].FontFamily.Source && array[num].FontSize == array2[num].FontSize;
					}
					byte[] array3 = Pixels(boardTile);
					byte[] array4 = Pixels(boardTile2);
					int num2 = 0;
					for (int num3 = 0; num3 < array3.Length; num3 += 4)
					{
						if (Math.Abs(array3[num3] - array4[num3]) > 10 || Math.Abs(array3[num3 + 1] - array4[num3 + 1]) > 10 || Math.Abs(array3[num3 + 2] - array4[num3 + 2]) > 10)
						{
							num2++;
						}
					}
					flag2 &= (double)num2 < (double)(array3.Length / 4) * 0.01;
				}
				Check(flag, "PNG and live tiles have identical text positions, wrapping, fonts and line heights");
				Check(flag2, "Rasterized PNG tiles match the editor tiles with at least 99 percent of pixels");
				Check(Json.Write(studyBoard) == text, "Building the saved image leaves all board data and geometry unchanged");
				Check(!UIRegressionTests.Find<Thumb>(imageView).Any((Thumb t) => t.Name == "MoveBoardBlock" || t.Name.StartsWith("Resize")) && !UIRegressionTests.Find<Button>(imageView).Any((Button b) => Convert.ToString(b.ToolTip) == "Remove block"), "Saved images omit editing handles and delete controls");
				string text2 = Path.Combine(output, "Exact-layout.png");
				BoardExport.Png(studyBoard, text2);
				BitmapImage bitmapImage = new BitmapImage(new Uri(Path.GetFullPath(text2)));
				Check((double)bitmapImage.PixelWidth == imageView.Width * 2.0 && (double)bitmapImage.PixelHeight == Math.Ceiling(imageView.ActualHeight) * 2.0, "PNG covers the whole board at double resolution with no fixed page width");
				File.WriteAllText(Path.Combine(output, "geometry.json"), Json.Write(new
				{
					width = bitmapImage.PixelWidth,
					height = bitmapImage.PixelHeight,
					blocks = studyBoard.blocks.Select((BoardBlock b) => new { b.title, b.x, b.y, b.width, b.height })
				}));
				StudyBoard studyBoard2 = studyBoard.Copy();
				studyBoard2.blocks[2].x = 2300.0;
				studyBoard2.blocks[2].y = 1700.0;
				FrameworkElement frameworkElement = Layout(studyBoard2);
				Check(Tile(frameworkElement, studyBoard2.blocks[2].id).TranslatePoint(new Point(328.0, 167.0), frameworkElement).X < frameworkElement.ActualWidth && Tile(frameworkElement, studyBoard2.blocks[2].id).TranslatePoint(new Point(328.0, 167.0), frameworkElement).Y < frameworkElement.ActualHeight, "Blocks outside the visible viewport remain within the exported image");
				StudyBoard studyBoard3 = studyBoard.Copy();
				studyBoard3.blocks[1].x = 440.0;
				studyBoard3.blocks[1].y = 12.0;
				FrameworkElement root = Layout(studyBoard3);
				BoardCanvas boardCanvas2 = UIRegressionTests.Find<BoardCanvas>(root).Single();
				Check(Canvas.GetLeft(Tile(root, studyBoard3.blocks[1].id)) == 440.0 && Canvas.GetTop(Tile(root, studyBoard3.blocks[1].id)) == 12.0 && (from BoardTile t in boardCanvas2.Children.OfType<BoardTile>()
					select t.Block.id).SequenceEqual(studyBoard3.blocks.Select((BoardBlock b) => b.id)), "Intentional overlaps and stacking order remain unchanged");
				StudyBoard studyBoard4 = new StudyBoard();
				studyBoard4.title = "Empty board";
				StudyBoard board = studyBoard4;
				BoardExport.Png(board, Path.Combine(output, "Empty-board.png"));
				Check(new FileInfo(Path.Combine(output, "Empty-board.png")).Length > 1000, "An empty board can be saved as a valid PNG");
				string text3 = Path.Combine(output, "Existing.png");
				File.WriteAllText(text3, "existing file");
				StudyBoard studyBoard5 = studyBoard.Copy();
				studyBoard5.blocks[0].x = 18000.0;
				bool flag3 = false;
				try
				{
					BoardExport.Png(studyBoard5, text3);
				}
				catch (InvalidOperationException)
				{
					flag3 = true;
				}
				Check(flag3 && File.ReadAllText(text3) == "existing file" && !Directory.GetFiles(output, "*.tmp-*").Any(), "Oversized export fails before replacing an existing image or leaving temporary files");
				Check(!typeof(BoardExport).Assembly.GetManifestResourceNames().Any((string n) => n.IndexOf("pdf", StringComparison.OrdinalIgnoreCase) >= 0), "The removed PDF icon is not shipped in the application");
				NativeTests.Screenshot(retroWindow, Path.Combine(output, "Editor-reference.png"));
				retroWindow.Close();
				retroWindow = null;
				File.WriteAllText(Path.Combine(output, "boards-png-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks
				}));
				return 0;
			}
			catch (Exception ex2)
			{
				File.WriteAllText(Path.Combine(output, "boards-png-error.txt"), ex2.ToString());
				File.WriteAllText(Path.Combine(output, "boards-png-results.json"), Json.Write(new
				{
					passed = checks.Count,
					checks = checks,
					error = ex2.Message
				}));
				return 1;
			}
			finally
			{
				retroWindow?.Close();
			}
		}
	}
}
