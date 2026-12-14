using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Ozzvuchka.App.Services;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Localization;
using Ozzvuchka.Core.Models;

namespace Ozzvuchka.App.Views;

/// <summary>The main page: pick a window, choose the subtitle area, switch the voiceover on.</summary>
/// <remarks>
/// Everything needed to get going fits on one screen, in the order it is done:
/// the window first, then the area the subtitles sit in, then the switch. The
/// card underneath shows what the app is reading and what it is saying, which is
/// the fastest way to tell whether the subtitle area is right.
/// </remarks>
public sealed class HomePage : Page
{
    private readonly AppHost _host = AppHost.Current;
    private readonly StackPanel _root = new() { Spacing = 0 };

    private readonly TextBlock _windowTitle = Ui.Body(string.Empty);
    private readonly TextBlock _windowDetail = Ui.Caption(string.Empty);
    private readonly TextBlock _status = Ui.Caption(string.Empty);
    private readonly Border _statusDot = new()
    {
        Width = 10,
        Height = 10,
        CornerRadius = new CornerRadius(5),
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly TextBlock _captured = new()
    {
        FontSize = 20,
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true,
    };
    private readonly TextBlock _speaker = Ui.Caption(string.Empty);
    private readonly TextBlock _spoken = new()
    {
        FontSize = 15,
        TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
    private Button? _toggle;

    /// <summary>Why the last line could not be spoken, until the next successful one.</summary>
    private string? _speechError;

    public HomePage()
    {
        Content = Ui.Scroll(_root);
        Loaded += (_, _) =>
        {
            Build();
            _host.Engine.CapturedChanged += OnCaptured;
            _host.Engine.Spoken += OnSpoken;
            _host.Capture.StateChanged += OnState;
            _host.Speech.SpeakingChanged += OnSpeaking;
            _host.Speech.SpeakingChanged += OnSpokenOk;
            _host.Speech.Fail += OnSpeechFailed;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            _host.Engine.CapturedChanged -= OnCaptured;
            _host.Engine.Spoken -= OnSpoken;
            _host.Capture.StateChanged -= OnState;
            _host.Speech.SpeakingChanged -= OnSpeaking;
            _host.Speech.SpeakingChanged -= OnSpokenOk;
            _host.Speech.Fail -= OnSpeechFailed;
        };
    }

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title(Labels.HomeTitle));
        _root.Children.Add(Ui.Subtitle(Labels.HomeSubtitle));

        var statusRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 2, 0, 6),
        };
        statusRow.Children.Add(_statusDot);
        statusRow.Children.Add(_status);
        _root.Children.Add(statusRow);

        // 1. The window
        _root.Children.Add(Ui.Heading(Labels.StepWindow));
        var (windowCard, windowPanel) = Ui.Card();
        windowPanel.Children.Add(Ui.Body(Labels.StepWindowDetail));
        var windowRow = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 8, 0, 0) };
        windowRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        windowRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var windowTexts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _windowTitle.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        windowTexts.Children.Add(_windowTitle);
        windowTexts.Children.Add(_windowDetail);
        windowRow.Children.Add(windowTexts);
        var pick = Ui.Button(Labels.PickWindow, PickWindow, "\uE8A7");
        Grid.SetColumn(pick, 1);
        windowRow.Children.Add(pick);
        windowPanel.Children.Add(windowRow);
        _root.Children.Add(windowCard);

        // 2. The subtitle area
        _root.Children.Add(Ui.Heading(Labels.StepRegion));
        var (regionCard, regionPanel) = Ui.Card();
        var choices = RegionChoices();
        var detail = Ui.Caption(choices[RegionIndex()].Detail);
        regionPanel.Children.Add(Ui.Combo(choices.Select(c => c.Label), RegionIndex(), index =>
        {
            _host.ApplyAndSave(s => s.Region = choices[index].Region);
            detail.Text = choices[index].Detail;
            if (_host.Settings.Enabled) _host.StartReading();
        }, 340));
        regionPanel.Children.Add(detail);
        _root.Children.Add(regionCard);

        // 3. The switch
        _root.Children.Add(Ui.Heading(Labels.StepGo));
        var (goCard, goPanel) = Ui.Card();
        var goRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _toggle = Ui.Accent(_host.Settings.Enabled ? Labels.Disable : Labels.Enable, ToggleEnabled);
        goRow.Children.Add(_toggle);
        goRow.Children.Add(Ui.Button(Labels.TestVoice, TestVoice, "\uE768"));
        goPanel.Children.Add(goRow);
        _root.Children.Add(goCard);

        // What the app hears
        _root.Children.Add(Ui.Heading(Labels.PreviewTitle));
        var (previewCard, previewPanel) = Ui.Card(6);
        _speaker.Text = Labels.PreviewEmpty;
        previewPanel.Children.Add(_speaker);
        previewPanel.Children.Add(_captured);
        previewPanel.Children.Add(_spoken);
        _root.Children.Add(previewCard);
    }

    private sealed record RegionChoice(SubtitleRegion Region, string Label, string Detail);

    private static List<RegionChoice> RegionChoices() => new()
    {
        new(SubtitleRegion.Bottom, Labels.RegionBottom, Labels.RegionBottomDetail),
        new(SubtitleRegion.BottomTall, Labels.RegionBottomTall, Labels.RegionBottomTallDetail),
        new(SubtitleRegion.LowerThird, Labels.RegionLowerThird, Labels.RegionLowerThirdDetail),
        new(SubtitleRegion.Center, Labels.RegionCenter, Labels.RegionCenterDetail),
        new(SubtitleRegion.WholeScreen, Labels.RegionWhole, Labels.RegionWholeDetail),
    };

    private int RegionIndex() =>
        Math.Max(0, Enum.GetValues<SubtitleRegion>().ToList().IndexOf(_host.Settings.Region));

    private void Refresh()
    {
        _windowTitle.Text = _host.Settings.WindowTitle.Length > 0 ? _host.Settings.WindowTitle : Labels.NoWindow;
        _windowDetail.Text = _host.Settings.WindowTitle.Length > 0 ? Labels.PickerDetail : Labels.StepWindowDetail;
        if (_toggle is not null)
        {
            _toggle.Content = _host.Settings.Enabled ? Labels.Disable : Labels.Enable;
        }
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var state = _host.Capture.State;
        var talking = _host.Speech.IsSpeaking;

        // A speech failure outranks the idle state: the status line is the only
        // place the user learns why the voice stayed silent, and every later
        // status event would otherwise wipe it away
        if (!talking && _speechError is not null)
        {
            _status.Text = _speechError;
            _statusDot.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 200, 70, 70));
            return;
        }

        _status.Text = talking
            ? Labels.StatusTalking
            : state switch
            {
                CaptureState.Reading => _host.Capture.IsFallback ? Labels.StatusScreenCopy : Labels.StatusReading,
                CaptureState.NoWindow => Labels.StatusNoWindow,
                CaptureState.Failed => Labels.StatusFailed,
                _ => Labels.StatusIdle,
            };

        var colour = talking
            ? Windows.UI.Color.FromArgb(255, 122, 92, 255)
            : state == CaptureState.Reading
                ? Windows.UI.Color.FromArgb(255, 60, 180, 120)
                : Windows.UI.Color.FromArgb(255, 150, 150, 150);
        _statusDot.Background = new SolidColorBrush(colour);
    }

    private async void PickWindow()
    {
        var windows = CaptureCoordinator.ListWindows();
        if (windows.Count == 0)
        {
            await Ui.ShowDialogAsync(this, Labels.PickerTitle, Labels.PickerEmpty, Labels.PickerCancel);
            return;
        }

        var list = new ListView { SelectionMode = ListViewSelectionMode.Single, MinWidth = 480, MaxHeight = 360 };
        foreach (var window in windows)
        {
            var row = new StackPanel { Spacing = 2, Padding = new Thickness(0, 6, 0, 6) };
            row.Children.Add(Ui.Body(window.Title));
            row.Children.Add(Ui.Caption(window.Process));
            list.Items.Add(new ListViewItem { Content = row, Tag = window });
        }
        list.SelectedIndex = 0;

        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Ui.Caption(Labels.PickerDetail));
        body.Children.Add(list);

        var dialog = new ContentDialog
        {
            Title = Labels.PickerTitle,
            Content = body,
            PrimaryButtonText = Labels.PickerChoose,
            CloseButtonText = Labels.PickerCancel,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        dialog.PrimaryButtonClick += (_, _) =>
        {
            if (list.SelectedItem is ListViewItem { Tag: CaptureCoordinator.WindowInfo info })
            {
                _host.UseWindow(info);
            }
        };
        await dialog.ShowAsync();
        Refresh();
    }

    private void ToggleEnabled()
    {
        _host.SetEnabled(!_host.Settings.Enabled);
        Refresh();
    }

    private void TestVoice()
    {
        var language = _host.Settings.OriginalVoices ? "en" : "ru";
        var (male, female) = _host.Engine.SampleVoices(language);
        _host.Engine.Preview(Labels.TestSampleText, female ?? male, language);
    }

    private void OnCaptured(string line)
    {
        _captured.Text = line;
        if (line.Length == 0) _speaker.Text = Labels.PreviewEmpty;
    }

    private void OnSpoken(SpokenLine line)
    {
        _speaker.Text = line.Speaker.Length > 0
            ? $"{Labels.SpeakerLabel}: {line.Speaker} · {line.VoiceName}"
            : $"{Labels.SpokenLabel}: {line.VoiceName}";
        _spoken.Text = line.Spoken;
    }

    private void OnState(CaptureState state) => DispatcherQueue.TryEnqueue(UpdateStatus);

    private void OnSpeaking(string? line) => DispatcherQueue.TryEnqueue(UpdateStatus);

    /// <summary>Shows why the voice stayed silent instead of swallowing it.</summary>
    private void OnSpeechFailed(string reason) => DispatcherQueue.TryEnqueue(() =>
    {
        _speechError = reason == "no-voice" ? Labels.SpeechNoVoice : $"{Labels.StatusSpeechFailed}: {reason}";
        UpdateStatus();
    });

    /// <summary>The voice spoke, so the old failure no longer explains anything.</summary>
    private void OnSpokenOk(string? line)
    {
        if (line is null) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            _speechError = null;
            UpdateStatus();
        });
    }
}
