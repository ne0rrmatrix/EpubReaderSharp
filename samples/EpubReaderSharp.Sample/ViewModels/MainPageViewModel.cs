using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Windows.Input;
using EpubReaderSharp.Sample.Models;
using EpubReaderSharp.Sample.Services;
using Microsoft.Maui.Controls;

namespace EpubReaderSharp.Sample.ViewModels;

public sealed partial class MainPageViewModel : ObservableObject
{
	const string noValuePlaceholder = "<none>";

	readonly ISampleBookCatalogService bookCatalogService;
	readonly ISampleFontCatalogService fontCatalogService;
	readonly IEpubBookArchiveLoader epubBookArchiveLoader;
	readonly IEpubReaderController controller;
	readonly IReadOnlyList<ReaderTheme> themes = [ReaderTheme.KindleLight, ReaderTheme.Sepia, ReaderTheme.Night];
	readonly Command openSelectedBookCommand;
	readonly Command decreaseFontSizeCommand;
	readonly Command increaseFontSizeCommand;
	readonly Command toggleThemeCommand;
	readonly Command previousPageCommand;
	readonly Command nextPageCommand;
	readonly Command<string> openTocEntryCommand;
	bool isInitialized;
	bool isBusy;
	int currentThemeIndex;
	double fontSizePercent = EpubReaderSettings.Default.FontSizePercent;
	string bookTitle = "EpubReaderSharp";
	string bookSubtitle = "Choose a packaged EPUB";
	string locationText = "Open a packaged EPUB to start reading";
	string presentationText = FormatPresentation(ReaderPresentationMode.FullPage);
	EpubReaderSettings settings = EpubReaderSettings.Default;
	EpubReaderRenderState? renderState;
	SampleBookCatalogItem? selectedBook;
	SampleFontOption? selectedFont;

	public MainPageViewModel(
		ISampleBookCatalogService bookCatalogService,
		ISampleFontCatalogService fontCatalogService,
		IEpubBookArchiveLoader epubBookArchiveLoader,
		IEpubReaderController controller)
	{
		this.bookCatalogService = bookCatalogService ?? throw new ArgumentNullException(nameof(bookCatalogService));
		this.fontCatalogService = fontCatalogService ?? throw new ArgumentNullException(nameof(fontCatalogService));
		this.epubBookArchiveLoader = epubBookArchiveLoader ?? throw new ArgumentNullException(nameof(epubBookArchiveLoader));
		this.controller = controller ?? throw new ArgumentNullException(nameof(controller));
		this.controller.LocationChanged += OnControllerLocationChanged;
		openSelectedBookCommand = new Command(async () => await OpenSelectedBookAsync(), () => SelectedBook is not null && !IsBusy);
		decreaseFontSizeCommand = new Command(async () => await DecreaseFontSizeAsync(), () => RenderState is not null && !IsBusy);
		increaseFontSizeCommand = new Command(async () => await IncreaseFontSizeAsync(), () => RenderState is not null && !IsBusy);
		toggleThemeCommand = new Command(async () => await ToggleThemeAsync(), () => RenderState is not null && !IsBusy);
		previousPageCommand = new Command(async () => await GoToPreviousPageAsync(), () => RenderState?.CanGoPrevious == true && !IsBusy);
		nextPageCommand = new Command(async () => await GoToNextPageAsync(), () => RenderState?.CanGoNext == true && !IsBusy);
		openTocEntryCommand = new Command<string>(async tocEntryId => await OpenTocEntryAsync(tocEntryId), tocEntryId => !string.IsNullOrWhiteSpace(tocEntryId) && !IsBusy);
		Log("MainPageViewModel constructed.");
	}

	public ObservableCollection<SampleBookCatalogItem> AvailableBooks { get; } = [];

	public ObservableCollection<SampleFontOption> AvailableFonts { get; } = [];

	public ObservableCollection<EpubTocEntry> TableOfContents { get; } = [];

	public IEpubReaderController Controller => controller;

	public Command OpenSelectedBookCommand => openSelectedBookCommand;

	public ICommand DecreaseFontSizeCommand => decreaseFontSizeCommand;

	public ICommand IncreaseFontSizeCommand => increaseFontSizeCommand;

	public ICommand ToggleThemeCommand => toggleThemeCommand;

	public ICommand PreviousPageCommand => previousPageCommand;

	public ICommand NextPageCommand => nextPageCommand;

	public ICommand OpenTocEntryCommand => openTocEntryCommand;

	public bool IsInitialized => isInitialized;

	public bool IsBusy
	{
		get => isBusy;
		private set
		{
			if (SetProperty(ref isBusy, value))
			{
				Log($"IsBusy changed to {value}.");
				RefreshCommands();
			}
		}
	}

	public string BookTitle
	{
		get => bookTitle;
		private set => SetProperty(ref bookTitle, value);
	}

	public string BookSubtitle
	{
		get => bookSubtitle;
		private set => SetProperty(ref bookSubtitle, value);
	}

	public string LocationText
	{
		get => locationText;
		private set => SetProperty(ref locationText, value);
	}

	public string PresentationText
	{
		get => presentationText;
		private set => SetProperty(ref presentationText, value);
	}

	public EpubReaderSettings Settings
	{
		get => settings;
		private set => SetProperty(ref settings, value);
	}

	public EpubReaderRenderState? RenderState
	{
		get => renderState;
		private set
		{
			if (SetProperty(ref renderState, value))
			{
				Log($"RenderState updated. Section={value?.Location.SectionId}, Page={value?.Location.SectionPageNumber}/{value?.Location.SectionPageCount}, CanGoPrevious={value?.CanGoPrevious}, CanGoNext={value?.CanGoNext}, Fragment={value?.TargetFragmentId ?? noValuePlaceholder}.");
				PresentationText = FormatPresentation(value?.PresentationMode ?? ReaderPresentationMode.FullPage);
				RefreshCommands();
			}
		}
	}

	public SampleBookCatalogItem? SelectedBook
	{
		get => selectedBook;
		set
		{
			if (SetProperty(ref selectedBook, value))
			{
				Log($"SelectedBook changed to '{value?.DisplayTitle ?? noValuePlaceholder}'.");
				openSelectedBookCommand.ChangeCanExecute();
			}
		}
	}

	public SampleFontOption? SelectedFont
	{
		get => selectedFont;
		set => SetProperty(ref selectedFont, value);
	}

	public async Task InitializeAsync(CancellationToken cancellationToken = default)
	{
		Log($"InitializeAsync starting. IsInitialized={isInitialized}.");
		if (isInitialized)
		{
			Log("InitializeAsync skipped because the view model is already initialized.");
			return;
		}

		IsBusy = true;
		try
		{
			var books = await bookCatalogService.GetBooksAsync(cancellationToken);
			var fonts = fontCatalogService.GetFonts();
			Log($"InitializeAsync loaded {books.Count} books and {fonts.Count} fonts.");
			ReplaceCollection(AvailableBooks, books);
			ReplaceCollection(AvailableFonts, fonts);
			SelectedBook ??= AvailableBooks.FirstOrDefault();
			SelectedFont ??= AvailableFonts.FirstOrDefault(font => font.DisplayName == "Georgia") ?? AvailableFonts.FirstOrDefault();
			Settings = await CreateReaderSettingsAsync(cancellationToken);
			isInitialized = true;
			OnPropertyChanged(nameof(IsInitialized));
			if (SelectedBook is not null)
			{
				Log($"InitializeAsync opening default book '{SelectedBook.DisplayTitle}'.");
				await OpenSelectedBookAsync(cancellationToken);
			}
		}
		finally
		{
			IsBusy = false;
			Log("InitializeAsync finished.");
		}
	}

	public async Task ApplySelectedFontAsync(CancellationToken cancellationToken = default)
	{
		Log($"ApplySelectedFontAsync invoked. SelectedFont='{SelectedFont?.DisplayName ?? noValuePlaceholder}'.");
		if (!isInitialized)
		{
			Log("ApplySelectedFontAsync ignored because initialization is not complete.");
			return;
		}

		await ApplyCurrentSettingsAsync(cancellationToken);
	}

	public async Task OpenSelectedBookAsync(CancellationToken cancellationToken = default)
	{
		Log($"OpenSelectedBookAsync invoked. SelectedBook='{SelectedBook?.DisplayTitle ?? noValuePlaceholder}'.");
		if (SelectedBook is null)
		{
			Log("OpenSelectedBookAsync ignored because no book is selected.");
			return;
		}

		IsBusy = true;
		try
		{
			await using var bookStream = await bookCatalogService.OpenBookStreamAsync(SelectedBook, cancellationToken);
			var book = await epubBookArchiveLoader.LoadAsync(bookStream, cancellationToken);
			Log($"Loaded book '{book.Title}' with {book.Sections.Count} sections and {book.TableOfContents.Count} top-level TOC entries.");
			Settings = await CreateReaderSettingsAsync(cancellationToken);
			var currentRenderState = await controller.OpenBookAsync(book, cancellationToken);
			if (Settings != controller.Settings)
			{
				currentRenderState = await controller.ApplySettingsAsync(Settings, cancellationToken);
			}

			RenderState = currentRenderState;
			BookTitle = book.Title;
			BookSubtitle = book.Author;
			LocationText = FormatLocation(currentRenderState.Location);
			ReplaceCollection(TableOfContents, controller.GetFlattenedTableOfContents());
			Log($"OpenSelectedBookAsync completed. Flattened TOC count={TableOfContents.Count}.");
		}
		finally
		{
			IsBusy = false;
			Log("OpenSelectedBookAsync finished.");
		}
	}

	async Task DecreaseFontSizeAsync(CancellationToken cancellationToken = default)
	{
		Log($"DecreaseFontSizeAsync invoked. Current font size={fontSizePercent}.");
		fontSizePercent = Math.Max(75, fontSizePercent - 10);
		Log($"DecreaseFontSizeAsync adjusted font size to {fontSizePercent}.");
		await ApplyCurrentSettingsAsync(cancellationToken);
	}

	async Task IncreaseFontSizeAsync(CancellationToken cancellationToken = default)
	{
		Log($"IncreaseFontSizeAsync invoked. Current font size={fontSizePercent}.");
		fontSizePercent = Math.Min(250, fontSizePercent + 10);
		Log($"IncreaseFontSizeAsync adjusted font size to {fontSizePercent}.");
		await ApplyCurrentSettingsAsync(cancellationToken);
	}

	async Task ToggleThemeAsync(CancellationToken cancellationToken = default)
	{
		Log($"ToggleThemeAsync invoked. Current theme index={currentThemeIndex}.");
		currentThemeIndex = (currentThemeIndex + 1) % themes.Count;
		Log($"ToggleThemeAsync switched to theme index={currentThemeIndex}.");
		await ApplyCurrentSettingsAsync(cancellationToken);
	}

	async Task GoToPreviousPageAsync(CancellationToken cancellationToken = default)
	{
		Log("GoToPreviousPageAsync invoked.");
		if (RenderState is null)
		{
			Log("GoToPreviousPageAsync ignored because RenderState is null.");
			return;
		}

		IsBusy = true;
		try
		{
			RenderState = await controller.GoToPreviousPageAsync(cancellationToken);
		}
		finally
		{
			IsBusy = false;
			Log("GoToPreviousPageAsync finished.");
		}
	}

	async Task GoToNextPageAsync(CancellationToken cancellationToken = default)
	{
		Log("GoToNextPageAsync invoked.");
		if (RenderState is null)
		{
			Log("GoToNextPageAsync ignored because RenderState is null.");
			return;
		}

		IsBusy = true;
		try
		{
			RenderState = await controller.GoToNextPageAsync(cancellationToken);
		}
		finally
		{
			IsBusy = false;
			Log("GoToNextPageAsync finished.");
		}
	}

	async Task OpenTocEntryAsync(string? tocEntryId, CancellationToken cancellationToken = default)
	{
		Log($"OpenTocEntryAsync invoked with tocEntryId='{tocEntryId ?? noValuePlaceholder}'.");
		if (string.IsNullOrWhiteSpace(tocEntryId))
		{
			Log("OpenTocEntryAsync ignored because the TOC entry id is blank.");
			return;
		}

		IsBusy = true;
		try
		{
			RenderState = await controller.GoToTocEntryAsync(tocEntryId, cancellationToken);
		}
		finally
		{
			IsBusy = false;
			Log("OpenTocEntryAsync finished.");
		}
	}

	async Task ApplyCurrentSettingsAsync(CancellationToken cancellationToken = default)
	{
		Log("ApplyCurrentSettingsAsync invoked.");
		Settings = await CreateReaderSettingsAsync(cancellationToken);
		if (RenderState is null)
		{
			Log("ApplyCurrentSettingsAsync stopped because RenderState is null.");
			return;
		}

		IsBusy = true;
		try
		{
			RenderState = await controller.ApplySettingsAsync(Settings, cancellationToken);
		}
		finally
		{
			IsBusy = false;
			Log("ApplyCurrentSettingsAsync finished.");
		}
	}

	async Task<EpubReaderSettings> CreateReaderSettingsAsync(CancellationToken cancellationToken)
	{
		var font = SelectedFont ?? AvailableFonts.FirstOrDefault() ?? new SampleFontOption("Georgia", "georgia.ttf", "ReaderGeorgia", "serif");
		var additionalCss = await fontCatalogService.BuildEmbeddedFontCssAsync(font, cancellationToken);
		Log($"CreateReaderSettingsAsync produced settings with font='{font.DisplayName}', fontSizePercent={fontSizePercent}, themeIndex={currentThemeIndex}.");
		return new EpubReaderSettings(fontSizePercent, font.CssFontStack, themes[currentThemeIndex], true, additionalCss);
	}

	void OnControllerLocationChanged(object? sender, EpubReaderLocation location)
	{
		Log($"Controller location changed. Section={location.SectionId}, LogicalPage={location.LogicalPageNumber}/{location.LogicalPageCount}, SectionPage={location.SectionPageNumber}/{location.SectionPageCount}.");
		LocationText = FormatLocation(location);
	}

	void RefreshCommands()
	{
		openSelectedBookCommand.ChangeCanExecute();
		decreaseFontSizeCommand.ChangeCanExecute();
		increaseFontSizeCommand.ChangeCanExecute();
		toggleThemeCommand.ChangeCanExecute();
		previousPageCommand.ChangeCanExecute();
		nextPageCommand.ChangeCanExecute();
		openTocEntryCommand.ChangeCanExecute();
		Log($"RefreshCommands -> OpenBook={openSelectedBookCommand.CanExecute(null)}, A-={decreaseFontSizeCommand.CanExecute(null)}, A+={increaseFontSizeCommand.CanExecute(null)}, Theme={toggleThemeCommand.CanExecute(null)}, Previous={previousPageCommand.CanExecute(null)}, Next={nextPageCommand.CanExecute(null)}.");
	}

	static void ReplaceCollection<T>(ObservableCollection<T> collection, IEnumerable<T> items)
	{
		collection.Clear();
		foreach (var item in items)
		{
			collection.Add(item);
		}
	}

	static string FormatLocation(EpubReaderLocation location)
	{
		return $"Page {location.LogicalPageNumber} of {location.LogicalPageCount} • {location.SectionTitle}";
	}

	static string FormatPresentation(ReaderPresentationMode presentationMode)
	{
		return presentationMode == ReaderPresentationMode.FullScreen ? "Fullscreen" : "Full page";
	}

	static void Log(string message)
	{
		Debug.WriteLine($"[MainPageViewModel] {DateTime.UtcNow:O} {message}");
	}
}
