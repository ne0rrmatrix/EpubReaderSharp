namespace EpubReaderSharp.Handlers;

public interface IEpubReaderDeviceHandler
{
	WebView CreateWebView();

	ReaderPresentationMode GetPresentationMode();

	void ApplyLayout(Grid layoutRoot, WebView webView, EpubReaderRenderState renderState, EpubReaderSettings settings);
}