using Avalonia.Controls;
using Avalonia.Input;
using KiryanaPOS.Desktop.ViewModels;

namespace KiryanaPOS.Desktop.Views;

public partial class PosView : UserControl
{
    public PosView()
    {
        InitializeComponent();
    }

    private void BarcodeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not PosViewModel viewModel) return;
        viewModel.ScanBarcodeCommand.Execute(null);
        e.Handled = true;
    }
}
