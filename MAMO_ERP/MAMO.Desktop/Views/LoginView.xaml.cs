using System.Windows;
using System.Windows.Controls;
using MAMO.Desktop.ViewModels;

namespace MAMO.Desktop.Views;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
    }

    private void SecretBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel vm)
        {
            vm.Secret = SecretBox.Password;
        }
    }
}
