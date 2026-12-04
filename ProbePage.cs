using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using WImage = Microsoft.UI.Xaml.Controls.Image;

namespace ButtonImageRepro;

public sealed record SubjectResult(string Name, string PlatformView, bool SourceIsDecodedBitmap, int PixelHeight, double RasterizationScale, double NaturalDip, double ActualWidth, double ActualHeight, bool MaxHeightIsFinite, string MaxHeight, bool IsScaledUp);

public class ProbePage : ContentPage
{
	const int PictureSizeInPixels = 32;
	const double ToleranceInDip = 0.5;

	// 32 px is small enough that any stretch to the Button's width is obvious.
	static readonly byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAEcklEQVR4nBXOEaClAAAAsIcfwzAMwzAMwzAMwzAMwzAMwzAMwzAMw+xuwXy/32//90dASERMQkpGTkFJRU1DS0fPwMjEzMLKxs7BycXNw8vv9ydAQEhETEJKRk5BSUVNQ0tHz8DIxMzCysbOwcnFzcP79wUCAQJCImISUjJyCkoqahpaOnoGRiZmFlY2dg5OLm4e3uALhAIEhETEJKRk5BSUVNQ0tHT0DIxMzCysbOwcnFzcPLzhF4gECAiJiElIycgpKKmoaWjp6BkYmZhZWNnYOTi5uHl4oy8QCxAQEhGTkJKRU1BSUdPQ0tEzMDIxs7CysXNwcnHz8MZfIBEgICQiJiElI6egpKKmoaWjZ2BkYmZhZWPn4OTi5uFNvkAqQEBIRExCSkZOQUlFTUNLR8/AyMTMwsrGzsHJxc3Dm36BTICAkIiYhJSMnIKSipqGlo6egZGJmYWVjZ2Dk4ubhzf7ArkAASERMQkpGTkFJRU1DS0dPQMjEzMLKxs7BycXNw9v/gUKAQJCImISUjJyCkoqahpaOnoGRiZmFlY2dg5OLm4e3uILlAIEhETEJKRk5BSUVNQ0tHT0DIxMzCysbOwcnFzcPLzlF6gECAiJiElIycgpKKmoaWjp6BkYmZhZWNnYOTi5uHl4qy9QCxAQEhGTkJKRU1BSUdPQ0tEzMDIxs7CysXNwcnHz8NZfoBEgICQiJiElI6egpKKmoaWjZ2BkYmZhZWPn4OTi5uFtvkArQEBIRExCSkZOQUlFTUNLR8/AyMTMwsrGzsHJxc3D236BToCAkIiYhJSMnIKSipqGlo6egZGJmYWVjZ2Dk4ubh7f7Ar0AASERMQkpGTkFJRU1DS0dPQMjEzMLKxs7BycXNw9v/wUGAQJCImISUjJyCkoqahpaOnoGRiZmFlY2dg5OLm4e3uELjAIEhETEJKRk5BSUVNQ0tHT0DIxMzCysbOwcnFzcPLzjF5gECAiJiElIycgpKKmoaWjp6BkYmZhZWNnYOTi5uHl4py8wCxAQEhGTkJKRU1BSUdPQ0tEzMDIxs7CysXNwcnHz8M5fYBEgICQiJiElI6egpKKmoaWjZ2BkYmZhZWPn4OTi5uFdvsAqQEBIRExCSkZOQUlFTUNLR8/AyMTMwsrGzsHJxc3Du36BTYCAkIiYhJSMnIKSipqGlo6egZGJmYWVjZ2Dk4ubh3f7ArsAASERMQkpGTkFJRU1DS0dPQMjEzMLKxs7BycXNw/v/gUOAQJCImISUjJyCkoqahpaOnoGRiZmFlY2dg5OLm4e3uMLnAIEhETEJKRk5BSUVNQ0tHT0DIxMzCysbOwcnFzcPLznF7gECAiJiElIycgpKKmoaWjp6BkYmZhZWNnYOTi5uHl4ry9wCxAQEhGTkJKRU1BSUdPQ0tEzMDIxs7CysXNwcnHz8N5f4BEgICQiJiElI6egpKKmoaWjZ2BkYmZhZWPn4OTi5uF9vsArQEBIRExCSkZOQUlFTUNLR8/AyMTMwsrGzsHJxc3Dy3+7ifyX4J8Q9AAAAABJRU5ErkJggg==");

	static readonly string leg = Environment.GetEnvironmentVariable("REPRO_LEG") ?? "";
	// Full path: StorageFile rejects forward slashes, and the file source would silently fall back to a packaged resource.
	static readonly string outputDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("REPRO_OUT_DIR") ?? Path.Combine(AppContext.BaseDirectory, "results"));
	static readonly string pngPath = Path.Combine(outputDirectory, "picture.png");

	// button-packaged is the control: same Button, but its source is a bitmap WinUI decodes itself, so ImageOpened caps it.
	// The Image rows show the path fixed in dotnet/maui#39343.
	static readonly string[] subjectNames = leg == "control"
		? ["button-packaged", "image-stream", "image-file"]
		: ["button-stream", "button-file", "button-packaged", "image-stream"];

	readonly Dictionary<string, View> views = [];

	public ProbePage()
	{
		var layout = new VerticalStackLayout { WidthRequest = 300, Spacing = 10 };
		Content = layout;

		Loaded += async (_, _) =>
		{
			Directory.CreateDirectory(outputDirectory);
			File.WriteAllText(Path.Combine(outputDirectory, "started.txt"), DateTime.UtcNow.ToString("O"));
			File.WriteAllBytes(pngPath, png);

			var results = new List<SubjectResult>();
			var error = "";
			try
			{
				foreach (var name in subjectNames)
				{
					var view = CreateView(name);
					views[name] = view;
					layout.Add(view);
				}

				foreach (var name in subjectNames)
				{
					results.Add(await ProbeAsync(name, views[name]));
				}
			}
			catch (Exception exception)
			{
				error = exception.ToString();
			}

			WriteResults(results, error);
			Environment.Exit(0);
		};
	}

	static View CreateView(string name) => name switch
	{
		"button-stream" => new Button { Text = "Stream", ImageSource = StreamSource() },
		"button-file" => new Button { Text = "File", ImageSource = ImageSource.FromFile(pngPath) },
		"button-packaged" => new Button { Text = "Packaged", ImageSource = ImageSource.FromFile("packaged_square.png") },
		"image-stream" => new Image { Source = StreamSource(), Aspect = Aspect.AspectFit, HorizontalOptions = LayoutOptions.Center },
		"image-file" => new Image { Source = ImageSource.FromFile(pngPath), Aspect = Aspect.AspectFit, HorizontalOptions = LayoutOptions.Center },
		_ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
	};

	static ImageSource StreamSource() => ImageSource.FromStream(() => new MemoryStream(png));

	static async Task<SubjectResult> ProbeAsync(string name, View view)
	{
		var image = await WaitForDecodedImageAsync(view);
		if (image is null)
		{
			return new SubjectResult(name, view.Handler?.PlatformView?.GetType().FullName ?? "none", false, 0, 0, 0, 0, 0, false, "", false);
		}

		if (leg == "fix" && view is Button)
		{
			// User-code workaround: what ButtonExtensions.UpdateImageSource does in ImageOpened, applied right away.
			image.MaxHeight = ((BitmapSource)image.Source).PixelHeight / image.XamlRoot.RasterizationScale;
		}

		image.UpdateLayout();
		await Task.Delay(500);
		return Measure(name, view, image);
	}

	static SubjectResult Measure(string name, View view, WImage image)
	{
		var scale = image.XamlRoot.RasterizationScale;
		var bitmap = image.Source as BitmapSource;
		var naturalDip = PictureSizeInPixels / scale;
		return new SubjectResult(
			name,
			view.Handler!.PlatformView!.GetType().FullName ?? "",
			bitmap is { PixelHeight: > 0 },
			bitmap?.PixelHeight ?? 0,
			scale,
			naturalDip,
			image.ActualWidth,
			image.ActualHeight,
			double.IsFinite(image.MaxHeight),
			image.MaxHeight.ToString(System.Globalization.CultureInfo.InvariantCulture),
			image.ActualWidth > PictureSizeInPixels + ToleranceInDip);
	}

	// The Button's inner Image is not exposed by MAUI, so it is found in the WinUI visual tree.
	static async Task<WImage?> WaitForDecodedImageAsync(View view)
	{
		var deadline = DateTime.UtcNow.AddSeconds(20);
		while (DateTime.UtcNow < deadline)
		{
			var image = FindImage(view.Handler?.PlatformView as DependencyObject);
			if (image is { XamlRoot: not null, ActualWidth: > 0 } && image.Source is BitmapSource { PixelHeight: > 0 })
			{
				return image;
			}

			await Task.Delay(100);
		}

		return null;
	}

	static WImage? FindImage(DependencyObject? root)
	{
		if (root is WImage image)
		{
			return image;
		}

		if (root is null)
		{
			return null;
		}

		for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); index++)
		{
			if (FindImage(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, index)) is WImage found)
			{
				return found;
			}
		}

		return null;
	}

	static void WriteResults(List<SubjectResult> subjectResults, string error)
	{
		var json = JsonSerializer.Serialize(new { leg, error, subjects = subjectResults }, new JsonSerializerOptions { WriteIndented = true });
		File.WriteAllText(Path.Combine(outputDirectory, "results.json"), json);
		Console.WriteLine($"REPRO-RESULT leg={leg} subjects={subjectResults.Count} error={(error.Length > 0 ? "yes" : "no")}");
		Console.Out.Flush();
	}
}
