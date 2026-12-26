using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using PicMill.Core.Sources;

namespace PicMill.App;

public partial class PasswordDialog : Window
{
    public PasswordDialog() => InitializeComponent();

    /// <summary>암호를 묻는다. 건너뛰거나 작업이 취소되면 암호가 null이다. SkipRest가 true면 이 작업에서 다시 묻지 않는다.</summary>
    public static async Task<(string? Password, bool SkipRest)> AskAsync(Window owner, PasswordRequest request, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested) return (null, false);
        var dialog = new PasswordDialog();
        var name = Path.GetFileName(request.Path);
        dialog.Question.Text = request.WasWrong
            ? $"암호가 맞지 않습니다. ‘{name}’의 암호를 다시 입력하세요."
            : $"‘{name}’은(는) 암호가 걸려 있습니다. 암호를 입력하세요.";
        dialog.Opened += (_, _) => dialog.PasswordBox.Focus();
        using var registration = cancellation.Register(() => Dispatcher.UIThread.Post(() => dialog.Close(null)));
        var password = await dialog.ShowDialog<string?>(owner);
        return (password, password is null && dialog.SkipRest.IsChecked == true);
    }

    private void Skip(object? sender, RoutedEventArgs e) => Close(null);

    private void Confirm(object? sender, RoutedEventArgs e) => Close(PasswordBox.Text ?? "");
}
