using System.Windows;
using System.Windows.Controls;
using MAMO.Desktop.ViewModels;

namespace MAMO.Desktop.Views;

public partial class FirstAdminSetupView : UserControl
{
    public FirstAdminSetupView()
    {
        InitializeComponent();
    }

    private void AdminPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is FirstAdminSetupViewModel vm)
        {
            vm.Password = AdminPasswordBox.Password;
        }
    }

    private void AdminPinBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is FirstAdminSetupViewModel vm)
        {
            vm.Pin = AdminPinBox.Password;
        }
    }
}
