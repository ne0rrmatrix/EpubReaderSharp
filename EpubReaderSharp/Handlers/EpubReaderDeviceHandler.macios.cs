namespace EpubReaderSharp.Handlers;

public sealed partial class EpubReaderDeviceHandler
{
	static partial void ConfigureWebView(WebView webView)
	{
		webView.Margin = new Thickness(0);
	}

	private static partial ReaderPresentationMode GetPresentationModeCore()
	{
#if IOS
		return ReaderPresentationMode.FullScreen;
#else
		return ReaderPresentationMode.FullPage;
#endif
	}

	static partial void ApplyLayoutCore(Grid layoutRoot, WebView webView, EpubReaderRenderState renderState, EpubReaderSettings settings)
	{
		layoutRoot.Padding = new Thickness(0);
		webView.Margin = new Thickness(0);
	}
}