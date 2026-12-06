using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace LumenPlayer.App.Views;

/// <summary>
/// Prosty, ciemny dialog tekstowy używany m.in. do zapisu presetów equalizera.
/// </summary>
public static class PromptDialog
{
    public static string? Ask(Window? owner, string title, string prompt, string defaultValue = "")
    {
        var window = new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Background = (Brush)(Application.Current?.Resources["App.Background"] ?? Brushes.Black),
            Foreground = (Brush)(Application.Current?.Resources["App.Text"] ?? Brushes.White),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            Owner = owner
        };

        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(10),
            UseAeroCaptionButtons = false
        });

        var textBox = new TextBox
        {
            Text = defaultValue,
            Margin = new Thickness(0, 10, 0, 0),
            Style = Application.Current?.Resources["LumenTextBox"] as Style
        };

        string? result = null;
        var root = new Border
        {
            Background = window.Background,
            BorderBrush = (Brush)(Application.Current?.Resources["App.Border"] ?? Brushes.DimGray),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20)
        };

        var titleBar = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var heading = new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(heading, 0);
        titleBar.Children.Add(heading);

        var close = new Button
        {
            Content = "\uE8BB",
            FontFamily = window.Resources.Contains("App.IconFont")
                ? (FontFamily)window.Resources["App.IconFont"]
                : new FontFamily("Segoe MDL2 Assets"),
            FontWeight = window.Resources.Contains("App.IconFontWeight")
                ? (FontWeight)window.Resources["App.IconFontWeight"]
                : FontWeights.Normal,
            FontStyle = window.Resources.Contains("App.IconFontStyle")
                ? (FontStyle)window.Resources["App.IconFontStyle"]
                : FontStyles.Normal,
            FontSize = 10,
            Width = 34,
            Height = 28,
            Style = Application.Current?.Resources["IconButton"] as Style,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        close.Click += (_, _) => window.Close();
        Grid.SetColumn(close, 1);
        titleBar.Children.Add(close);

        var layout = new StackPanel();
        layout.Children.Add(titleBar);
        layout.Children.Add(new TextBlock
        {
            Text = prompt,
            Foreground = (Brush)(Application.Current?.Resources["App.TextMuted"] ?? Brushes.LightGray),
            TextWrapping = TextWrapping.Wrap
        });
        layout.Children.Add(textBox);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };

        var cancel = new Button
        {
            Content = "Anuluj",
            Padding = new Thickness(16, 8, 16, 8),
            Margin = new Thickness(0, 0, 8, 0),
            Style = Application.Current?.Resources["BaseButton"] as Style
        };
        cancel.Click += (_, _) => window.Close();

        var confirm = new Button
        {
            Content = "Zapisz",
            Padding = new Thickness(18, 8, 18, 8),
            IsDefault = true,
            Style = Application.Current?.Resources["PrimaryButton"] as Style
        };
        confirm.Click += (_, _) =>
        {
            result = textBox.Text;
            window.DialogResult = true;
        };

        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);
        layout.Children.Add(buttons);
        root.Child = layout;

        root.MouseLeftButtonDown += (_, args) =>
        {
            if (args.ChangedButton != MouseButton.Left) return;
            try
            {
                window.DragMove();
            }
            catch (InvalidOperationException)
            {
                // ignore
            }
        };

        window.Content = root;
        window.Loaded += (_, _) =>
        {
            textBox.Focus();
            textBox.SelectAll();
        };

        window.ShowDialog();
        return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
    }
}
