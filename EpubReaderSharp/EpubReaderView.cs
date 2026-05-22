using System.Diagnostics;
using System.Globalization;
using EpubReaderSharp.Handlers;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace EpubReaderSharp;

public sealed partial class EpubReaderView : ContentView
{
	static readonly BindablePropertyKey currentLocationPropertyKey = BindableProperty.CreateReadOnly(
		nameof(CurrentLocation),
		typeof(EpubReaderLocation),
		typeof(EpubReaderView),
		default(EpubReaderLocation));

	public static readonly BindableProperty CurrentLocationProperty = currentLocationPropertyKey.BindableProperty;

	static readonly BindablePropertyKey presentationModePropertyKey = BindableProperty.CreateReadOnly(
		nameof(PresentationMode),
		typeof(ReaderPresentationMode),
		typeof(EpubReaderView),
		ReaderPresentationMode.FullPage);

	public static readonly BindableProperty PresentationModeProperty = presentationModePropertyKey.BindableProperty;

	public static readonly BindableProperty ControllerProperty = BindableProperty.Create(
		nameof(Controller),
		typeof(IEpubReaderController),
		typeof(EpubReaderView),
		default(IEpubReaderController),
		propertyChanged: OnControllerChanged);

	public static readonly BindableProperty SettingsProperty = BindableProperty.Create(
		nameof(Settings),
		typeof(EpubReaderSettings),
		typeof(EpubReaderView),
		EpubReaderSettings.Default,
		propertyChanged: OnSettingsChanged);

	public static readonly BindableProperty RenderStateProperty = BindableProperty.Create(
		nameof(RenderState),
		typeof(EpubReaderRenderState),
		typeof(EpubReaderView),
		default(EpubReaderRenderState),
		propertyChanged: OnRenderStateChanged);

	readonly IEpubReaderDeviceHandler deviceHandler;
	readonly EventHandler<EpubReaderLocation> controllerLocationChangedHandler;
	readonly WebView webView;
	readonly Grid layoutRoot;
	EpubReaderRenderState? activeRenderState;
	EpubViewportMetrics? lastViewportMetrics;
	int? lastMeasuredPageIndex;
	string? loadedSectionId;
	string? loadedHtml;
	string? lastMeasuredFragmentId;
	string? lastMeasuredSectionId;

	public EpubReaderView()
		: this(ResolveDeviceHandler())
	{
	}

	public EpubReaderView(IEpubReaderDeviceHandler deviceHandler)
	{
		this.deviceHandler = deviceHandler ?? throw new ArgumentNullException(nameof(deviceHandler));
		Log("EpubReaderView constructed.");
		controllerLocationChangedHandler = (_, location) =>
		{
			Log($"Controller location changed event received. Section={location.SectionId}, SectionPage={location.SectionPageNumber}/{location.SectionPageCount}.");
			SetValue(currentLocationPropertyKey, location);
			LocationChanged?.Invoke(this, location);
		};
		SizeChanged += async (_, _) => await SynchronizeViewportAsync();
		webView = this.deviceHandler.CreateWebView();
		webView.Navigated += async (_, _) => await OnWebViewNavigatedAsync();
		layoutRoot = new Grid
		{
			BackgroundColor = Colors.Transparent,
			Children =
			{
				webView
			}
		};

		Content = layoutRoot;
		SetValue(presentationModePropertyKey, this.deviceHandler.GetPresentationMode());
	}

	public event EventHandler<EpubReaderLocation>? LocationChanged;

	public IEpubReaderController Controller
	{
		get => (IEpubReaderController)GetValue(ControllerProperty);
		set => SetValue(ControllerProperty, value);
	}

	public EpubReaderSettings Settings
	{
		get => (EpubReaderSettings)GetValue(SettingsProperty);
		set => SetValue(SettingsProperty, value);
	}

	public EpubReaderRenderState? RenderState
	{
		get => (EpubReaderRenderState?)GetValue(RenderStateProperty);
		set => SetValue(RenderStateProperty, value);
	}

	public EpubReaderLocation? CurrentLocation
	{
		get => (EpubReaderLocation?)GetValue(CurrentLocationProperty);
	}

	public ReaderPresentationMode PresentationMode
	{
		get => (ReaderPresentationMode)GetValue(PresentationModeProperty);
	}

	public async Task OpenBookAsync(EpubBook book, CancellationToken cancellationToken = default)
	{
		var renderState = await Controller.OpenBookAsync(book, cancellationToken);
		var viewportRenderState = await SynchronizeViewportAsync(cancellationToken);
		Settings = Controller.Settings;
		RenderState = viewportRenderState ?? renderState;
	}

	public async Task ApplySettingsAsync(EpubReaderSettings settings, CancellationToken cancellationToken = default)
	{
		var renderState = await Controller.ApplySettingsAsync(settings, cancellationToken);
		var viewportRenderState = await SynchronizeViewportAsync(cancellationToken);
		Settings = settings;
		RenderState = viewportRenderState ?? renderState;
	}

	public async Task GoToNextPageAsync(CancellationToken cancellationToken = default)
	{
		var renderState = await Controller.GoToNextPageAsync(cancellationToken);
		RenderState = renderState;
	}

	public async Task GoToPreviousPageAsync(CancellationToken cancellationToken = default)
	{
		var renderState = await Controller.GoToPreviousPageAsync(cancellationToken);
		RenderState = renderState;
	}

	public async Task GoToTocEntryAsync(string tocEntryId, CancellationToken cancellationToken = default)
	{
		var renderState = await Controller.GoToTocEntryAsync(tocEntryId, cancellationToken);
		RenderState = renderState;
	}

	void ApplyRenderState(EpubReaderRenderState renderState)
	{
		activeRenderState = renderState;
		var isSameDocument = string.Equals(loadedSectionId, renderState.Location.SectionId, StringComparison.Ordinal)
			&& string.Equals(loadedHtml, renderState.Html, StringComparison.Ordinal);
		var targetPageIndex = Math.Max(0, renderState.Location.SectionPageNumber - 1);
		var shouldNavigateWithinDocument = renderState.TargetFragmentId is not null
			|| !string.Equals(lastMeasuredSectionId, renderState.Location.SectionId, StringComparison.Ordinal)
			|| lastMeasuredPageIndex != targetPageIndex
			|| !string.Equals(lastMeasuredFragmentId, renderState.TargetFragmentId, StringComparison.Ordinal);
		Log($"ApplyRenderState -> Section={renderState.Location.SectionId}, TargetPageIndex={targetPageIndex}, SameDocument={isSameDocument}, ShouldNavigateWithinDocument={shouldNavigateWithinDocument}, TargetFragment={renderState.TargetFragmentId ?? "<none>"}.");
		if (isSameDocument)
		{
			if (shouldNavigateWithinDocument)
			{
				Log($"Scheduling in-document navigation to page index {targetPageIndex}.");
				MainThread.BeginInvokeOnMainThread(async () => await GoToMeasuredPageAsync(targetPageIndex));
			}
		}
		else
		{
			Log("Loading new document HTML into the WebView.");
			loadedSectionId = renderState.Location.SectionId;
			loadedHtml = renderState.Html;
			webView.Source = new HtmlWebViewSource
			{
				Html = renderState.Html
			};
		}

		deviceHandler.ApplyLayout(layoutRoot, webView, renderState, Settings);
		SetValue(currentLocationPropertyKey, renderState.Location);
	}

	static void OnControllerChanged(BindableObject bindable, object oldValue, object newValue)
	{
		var readerView = (EpubReaderView)bindable;
		readerView.OnControllerChanged(oldValue as IEpubReaderController, newValue as IEpubReaderController);
	}

	static void OnSettingsChanged(BindableObject bindable, object oldValue, object newValue)
	{
		var readerView = (EpubReaderView)bindable;
		if (readerView.activeRenderState is not null)
		{
			readerView.ApplyRenderState(readerView.activeRenderState);
		}
	}

	static void OnRenderStateChanged(BindableObject bindable, object oldValue, object newValue)
	{
		if (newValue is EpubReaderRenderState renderState)
		{
			((EpubReaderView)bindable).ApplyRenderState(renderState);
		}
	}

	void OnControllerChanged(IEpubReaderController? oldController, IEpubReaderController? newController)
	{
		Log($"OnControllerChanged invoked. OldControllerPresent={oldController is not null}, NewControllerPresent={newController is not null}.");
		if (oldController is not null)
		{
			oldController.LocationChanged -= controllerLocationChangedHandler;
		}

		if (newController is not null)
		{
			newController.LocationChanged += controllerLocationChangedHandler;
			Settings = newController.Settings;
			MainThread.BeginInvokeOnMainThread(async () => await SynchronizeViewportAsync());
		}
	}

	async Task<EpubReaderRenderState?> SynchronizeViewportAsync(CancellationToken cancellationToken = default)
	{
		Log("SynchronizeViewportAsync invoked.");
		if (Controller is null)
		{
			Log("SynchronizeViewportAsync ignored because Controller is null.");
			return null;
		}

		var viewportMetrics = GetViewportMetrics();
		if (viewportMetrics is null || viewportMetrics == lastViewportMetrics)
		{
			Log($"SynchronizeViewportAsync skipped. ViewportAvailable={viewportMetrics is not null}, SameAsLast={viewportMetrics == lastViewportMetrics}.");
			return null;
		}

		lastViewportMetrics = viewportMetrics;
		Log($"SynchronizeViewportAsync updating viewport to {viewportMetrics.Width}x{viewportMetrics.Height}.");
		return await Controller.UpdateViewportAsync(viewportMetrics, cancellationToken);
	}

	EpubViewportMetrics? GetViewportMetrics()
	{
		var width = Width;
		if (width <= 0)
		{
			width = layoutRoot.Width;
		}

		if (width <= 0)
		{
			width = webView.Width;
		}

		var height = Height;
		if (height <= 0)
		{
			height = layoutRoot.Height;
		}

		if (height <= 0)
		{
			height = webView.Height;
		}

		return width > 0 && height > 0 ? new EpubViewportMetrics(width, height) : null;
	}

	async Task OnWebViewNavigatedAsync()
	{
		Log("OnWebViewNavigatedAsync invoked.");
		if (activeRenderState is null || Controller is null)
		{
			Log($"OnWebViewNavigatedAsync ignored. RenderStatePresent={activeRenderState is not null}, ControllerPresent={Controller is not null}.");
			return;
		}

		await ReportPaginationMeasurementAsync(activeRenderState.Location.SectionPageNumber - 1);
	}

	async Task GoToMeasuredPageAsync(int pageIndex)
	{
		await ReportPaginationMeasurementAsync(pageIndex);
	}

	async Task ReportPaginationMeasurementAsync(int desiredPageIndex)
	{
		Log($"ReportPaginationMeasurementAsync invoked for desiredPageIndex={desiredPageIndex}.");
		if (activeRenderState is null || Controller is null)
		{
			Log($"ReportPaginationMeasurementAsync ignored. RenderStatePresent={activeRenderState is not null}, ControllerPresent={Controller is not null}.");
			return;
		}

		var currentRenderState = activeRenderState;
		var viewport = GetViewportMetrics() ?? lastViewportMetrics;
		if (viewport?.HasArea ?? false)
		{
			await webView.EvaluateJavaScriptAsync($"window.__epubReader ? window.__epubReader.setViewport({FormatJavaScriptNumber(viewport.Width)}, {FormatJavaScriptNumber(viewport.Height)}) : JSON.stringify({{ width: 0, height: 0 }});");
		}

		var pageMetricsJson = currentRenderState.TargetFragmentId is null
			? await webView.EvaluateJavaScriptAsync($"window.__epubReader ? window.__epubReader.goToPage({Math.Max(0, desiredPageIndex)}) : JSON.stringify({{ pageCount: 1, currentPageIndex: 0 }});")
			: await webView.EvaluateJavaScriptAsync($"window.__epubReader ? window.__epubReader.goToFragment({JsonSerializer.Serialize(currentRenderState.TargetFragmentId)}, {Math.Max(0, desiredPageIndex)}) : JSON.stringify({{ pageCount: 1, currentPageIndex: 0 }});");
		var pageMetrics = ParsePaginationMetrics(pageMetricsJson);
		Log($"WebView measurement returned PageCount={pageMetrics.PageCount}, CurrentPageIndex={pageMetrics.CurrentPageIndex}, RawJson='{pageMetricsJson}'.");
		lastMeasuredSectionId = currentRenderState.Location.SectionId;
		lastMeasuredPageIndex = pageMetrics.CurrentPageIndex;
		lastMeasuredFragmentId = currentRenderState.TargetFragmentId;
		var updatedRenderState = await Controller.UpdatePaginationMeasurementAsync(
			new EpubPaginationMeasurement(currentRenderState.Location.SectionId, pageMetrics.PageCount, pageMetrics.CurrentPageIndex, viewport));
		if (updatedRenderState is not null && updatedRenderState != activeRenderState)
		{
			Log($"Applying updated render state from measurement. Section={updatedRenderState.Location.SectionId}, SectionPage={updatedRenderState.Location.SectionPageNumber}/{updatedRenderState.Location.SectionPageCount}.");
			ApplyRenderState(updatedRenderState);
		}
		else
		{
			Log("Measurement did not produce a new render state.");
		}
	}

	static PaginationMetrics ParsePaginationMetrics(string? pageMetricsJson)
	{
		return PaginationMetricsParser.Parse(pageMetricsJson);
	}

	static IEpubReaderDeviceHandler ResolveDeviceHandler()
	{
		var services = Application.Current?.Handler?.MauiContext?.Services;
		return services?.GetService<IEpubReaderDeviceHandler>() ?? new EpubReaderDeviceHandler();
	}

	static string FormatJavaScriptNumber(double value)
	{
		return value.ToString("0.###", CultureInfo.InvariantCulture);
	}

	static void Log(string message)
	{
		Debug.WriteLine($"[EpubReaderView] {DateTime.UtcNow:O} {message}");
	}
}