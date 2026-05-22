namespace EpubReaderSharp.Handlers;

public sealed partial class EpubReaderDeviceHandler : IEpubReaderDeviceHandler
{
	readonly ReaderPresentationMode presentationMode = GetPresentationModeCore();
	readonly Action<Grid, WebView, EpubReaderRenderState, EpubReaderSettings> applyLayoutAction = ApplyLayoutCore;

	public WebView CreateWebView()
	{
		var webView = new WebView
		{
			BackgroundColor = Colors.Transparent
		};

		ConfigureWebView(webView);
		return webView;
	}

	public ReaderPresentationMode GetPresentationMode()
	{
		return presentationMode;
	}

	public void ApplyLayout(Grid layoutRoot, WebView webView, EpubReaderRenderState renderState, EpubReaderSettings settings)
	{
		ArgumentNullException.ThrowIfNull(layoutRoot);
		ArgumentNullException.ThrowIfNull(webView);
		ArgumentNullException.ThrowIfNull(renderState);
		ArgumentNullException.ThrowIfNull(settings);

		layoutRoot.BackgroundColor = Color.FromArgb(settings.Theme.BackgroundColor);
		applyLayoutAction(layoutRoot, webView, renderState, settings);
	}

	static partial void ConfigureWebView(WebView webView);

	private static partial ReaderPresentationMode GetPresentationModeCore();

	static partial void ApplyLayoutCore(Grid layoutRoot, WebView webView, EpubReaderRenderState renderState, EpubReaderSettings settings);
}