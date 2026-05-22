using Microsoft.Extensions.Logging;
using EpubReaderSharp;
using EpubReaderSharp.Sample.Services;
using EpubReaderSharp.Sample.ViewModels;

namespace EpubReaderSharp.Sample;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddEpubReaderSharp();
		builder.Services.AddSingleton<ISampleBookCatalogService, SampleBookCatalogService>();
		builder.Services.AddSingleton<ISampleFontCatalogService, SampleFontCatalogService>();
		builder.Services.AddSingleton<AppShell>();
		builder.Services.AddSingleton<MainPageViewModel>();
		builder.Services.AddSingleton<MainPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
