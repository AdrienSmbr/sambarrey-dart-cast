namespace SambarreyDart.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
	}

	// Pas de Shell : il plante au démarrage sous iOS 12. Une seule page, remplacée bientôt
	// par la vue Blazor.
	protected override Window CreateWindow(IActivationState? activationState) =>
		new Window(new ContentPage
		{
			BackgroundColor = Color.FromArgb("#0A120F"),
			Content = new Label
			{
				Text = "Sambarrey Dart",
				TextColor = Color.FromArgb("#F4F1EA"),
				FontSize = 34,
				HorizontalOptions = LayoutOptions.Center,
				VerticalOptions = LayoutOptions.Center,
			},
		});
}
