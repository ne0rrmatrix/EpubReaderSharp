using Microsoft.Extensions.DependencyInjection;
using EpubReaderSharp.Handlers;

namespace EpubReaderSharp;

public static class EpubReaderServiceCollectionExtensions
{
	public static IServiceCollection AddEpubReaderSharp(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddSingleton<IEpubReaderDeviceHandler, EpubReaderDeviceHandler>();
		services.AddSingleton<IEpubBookArchiveLoader, EpubArchiveBookLoader>();
		services.AddTransient<IEpubReaderController, EpubReaderController>();
		services.AddTransient(sp => (EpubReaderController)sp.GetRequiredService<IEpubReaderController>());

		return services;
	}
}