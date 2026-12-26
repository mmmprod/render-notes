using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;

namespace Annoter;

public sealed partial class App : Application
{
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs e)
    {
        Window.Current.Content ??= new Ecran();
        Window.Current.Activate();
    }
}
