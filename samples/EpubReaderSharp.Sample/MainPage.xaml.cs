using System.Diagnostics;
using EpubReaderSharp.Sample.ViewModels;

namespace EpubReaderSharp.Sample;

public partial class MainPage : ContentPage
{
	readonly MainPageViewModel viewModel;

	public MainPage(MainPageViewModel viewModel)
	{
		InitializeComponent();
		this.viewModel = viewModel;
		BindingContext = viewModel;
		Log("MainPage constructed and binding context assigned.");
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		Log("OnAppearing started.");
		try
		{
			await viewModel.InitializeAsync();
			Log("OnAppearing completed initialization.");
		}
		catch (Exception exception)
		{
			Log($"OnAppearing failed: {exception}");
			throw;
		}
	}

	async void OnFontSelectionChanged(object? sender, EventArgs e)
	{
		Log($"Font selection changed. IsInitialized={viewModel.IsInitialized}.");
		if (!viewModel.IsInitialized)
		{
			Log("Font change ignored because initialization is not complete.");
			return;
		}

		await viewModel.ApplySelectedFontAsync();
		Log("Font selection change applied.");
	}

	void OnDebugButtonClicked(object? sender, EventArgs e)
	{
		if (sender is not Button button)
		{
			Log("Unknown button click received.");
			return;
		}

		var canExecute = button.Command?.CanExecute(button.CommandParameter);
		Log($"Button clicked: Text='{button.Text}', IsEnabled={button.IsEnabled}, CommandBound={button.Command is not null}, CanExecute={canExecute}, Parameter='{button.CommandParameter}', ViewModelIsBusy={viewModel.IsBusy}.");
	}

	static void Log(string message)
	{
		Debug.WriteLine($"[MainPage] {DateTime.UtcNow:O} {message}");
	}
}
