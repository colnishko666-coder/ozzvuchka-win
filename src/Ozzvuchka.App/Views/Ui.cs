using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Ozzvuchka.Core.Localization;

namespace Ozzvuchka.App.Views;

/// <summary>Builds the controls the pages are made of, in the app's own look.</summary>
/// <remarks>
/// The pages are built in code rather than XAML so every label can come from the
/// language tables: the layout sits next to the text it shows, and a missing
/// translation is a compile error rather than a stray English word.
/// </remarks>
public static class Ui
{
    /// <summary>The app's own colour, for the few places that need it directly.</summary>
    public static Brush AccentBrush => new SolidColorBrush(ColorHelper.FromArgb(255, 122, 92, 255));

    private static Brush Resource(string key) => (Brush)Application.Current.Resources[key];

    public static TextBlock Title(string text) => new()
    {
        Text = text,
        FontSize = 28,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        TextWrapping = TextWrapping.Wrap,
    };

    public static TextBlock Subtitle(string text) => new()
    {
        Text = text,
        FontSize = 14,
        TextWrapping = TextWrapping.Wrap,
        Foreground = Resource("TextFillColorSecondaryBrush"),
        Margin = new Thickness(0, 4, 0, 8),
    };

    public static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = Resource("TextFillColorSecondaryBrush"),
        Margin = new Thickness(2, 16, 0, 6),
    };

    public static TextBlock Body(string text) => new()
    {
        Text = text,
        FontSize = 14,
        TextWrapping = TextWrapping.Wrap,
    };

    public static TextBlock Caption(string text) => new()
    {
        Text = text,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Foreground = Resource("TextFillColorSecondaryBrush"),
    };

    /// <summary>A rounded card with a vertical stack inside it.</summary>
    public static (Border Card, StackPanel Content) Card(double spacing = 8, Thickness? padding = null)
    {
        var panel = new StackPanel { Spacing = spacing };
        var border = new Border
        {
            Background = Resource("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = Resource("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = padding ?? new Thickness(16),
            Child = panel,
        };
        return (border, panel);
    }

    /// <summary>A row with a label on the left and a control on the right.</summary>
    public static Grid Row(string title, string? detail, FrameworkElement control)
    {
        var grid = new Grid { ColumnSpacing = 12, Padding = new Thickness(0, 6, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Body(title));
        if (!string.IsNullOrEmpty(detail)) texts.Children.Add(Caption(detail));
        grid.Children.Add(texts);

        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        return grid;
    }

    /// <summary>A labelled control with its own explanation underneath.</summary>
    public static StackPanel Field(string label, FrameworkElement control, string? detail = null)
    {
        var panel = new StackPanel { Spacing = 4, Padding = new Thickness(0, 6, 0, 6) };
        panel.Children.Add(Body(label));
        panel.Children.Add(control);
        if (!string.IsNullOrEmpty(detail)) panel.Children.Add(Caption(detail));
        return panel;
    }

    public static ToggleSwitch Toggle(bool value, Action<bool> onChanged)
    {
        var toggle = new ToggleSwitch { IsOn = value, OnContent = string.Empty, OffContent = string.Empty };
        toggle.Toggled += (_, _) => onChanged(toggle.IsOn);
        return toggle;
    }

    public static Slider Slider(double value, double min, double max, double step, Action<double> onChanged)
    {
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            StepFrequency = step,
            Value = value,
            Width = 260,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        slider.ValueChanged += (_, e) => onChanged(e.NewValue);
        return slider;
    }

    public static ComboBox Combo(IEnumerable<string> items, int selected, Action<int> onChanged, double width = 260)
    {
        var combo = new ComboBox { Width = width, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var item in items) combo.Items.Add(item);
        combo.SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, combo.Items.Count - 1));
        combo.SelectionChanged += (_, _) => onChanged(combo.SelectedIndex);
        return combo;
    }

    public static Button Accent(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
            Padding = new Thickness(16, 8, 16, 8),
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    public static Button Button(string text, Action onClick, string? glyph = null)
    {
        var button = new Button();
        if (glyph is null)
        {
            button.Content = text;
        }
        else
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 14 });
            content.Children.Add(new TextBlock { Text = text });
            button.Content = content;
        }
        button.Click += (_, _) => onClick();
        return button;
    }

    /// <summary>An icon-only button, for the little actions beside a row.</summary>
    public static Button IconButton(string glyph, string tooltip, Action onClick)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 14 },
            Padding = new Thickness(8),
        };
        ToolTipService.SetToolTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    /// <summary>A block of text that reads like a log entry: monospaced and selectable.</summary>
    public static TextBlock Mono(string text) => new()
    {
        Text = text,
        FontFamily = new FontFamily("Consolas"),
        FontSize = 13,
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true,
    };

    public static ScrollViewer Scroll(FrameworkElement content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Padding = new Thickness(28, 20, 28, 40),
    };

    public static async Task ShowDialogAsync(FrameworkElement host, string title, string body, string close)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = Body(body),
            CloseButtonText = close,
            XamlRoot = host.XamlRoot,
        };
        await dialog.ShowAsync();
    }
}
