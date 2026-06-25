using System.Windows;
using ModernWpf;

namespace TaskbarTidy;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        ThemeManager.Current.ApplicationTheme = null;
        base.OnStartup(e);
    }
}
