using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Ozzvuchka.Core.Casting;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Localization;
using Ozzvuchka.Core.Models;

namespace Ozzvuchka.App.Views;

/// <summary>The voices page: what is installed, what was added by hand, who speaks.</summary>
/// <remarks>
/// Windows usually has one Russian voice, so the app makes several characters
/// from it by shifting the pitch. This page shows every voice that exists, lets
/// a new one be built on top of an installed voice, and lists the characters
/// heard so far with the voice each one got.
/// </remarks>
public sealed class VoicesPage : Page
{
    private readonly AppHost _host = AppHost.Current;
    private readonly StackPanel _root = new() { Spacing = 0 };

    public VoicesPage()
    {
        Content = Ui.Scroll(_root);
        Loaded += (_, _) =>
        {
            Build();
            _host.VoicesChanged += OnVoicesChanged;
            _host.Engine.Spoken += OnSpoken;
        };
        Unloaded += (_, _) =>
        {
            _host.VoicesChanged -= OnVoicesChanged;
            _host.Engine.Spoken -= OnSpoken;
        };
    }

    private void OnVoicesChanged() => DispatcherQueue.TryEnqueue(Build);

    private void OnSpoken(SpokenLine line) => DispatcherQueue.TryEnqueue(Build);

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title(Labels.VoicesTitle));
        _root.Children.Add(Ui.Subtitle(Labels.VoicesSubtitle));

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 2, 0, 4),
        };
        actions.Children.Add(Ui.Accent(Labels.AddVoice, AddVoice));
        actions.Children.Add(Ui.Button(Labels.RefreshVoicesList, () =>
        {
            _host.RefreshVoices();
            Build();
        }, "\uE72C"));
        actions.Children.Add(Ui.Button(Labels.InstallVoices, InstallVoices, "\uE896"));
        _root.Children.Add(actions);

        // The user's own voices
        _root.Children.Add(Ui.Heading(Labels.CustomVoicesTitle));
        var (customCard, customPanel) = Ui.Card(4);
        var custom = _host.Settings.CustomVoices;
        if (custom.Count == 0)
        {
            customPanel.Children.Add(Ui.Caption(Labels.CustomVoicesEmpty));
        }
        else
        {
            foreach (var voice in custom) customPanel.Children.Add(CustomRow(voice));
        }
        _root.Children.Add(customCard);

        // Installed voices, grouped by language
        _root.Children.Add(Ui.Heading(Labels.VoicesInstalled));
        var (installedCard, installedPanel) = Ui.Card(2);
        var installed = _host.Voices.Where(v => !v.IsCustom).ToList();
        if (installed.Count == 0)
        {
            installedPanel.Children.Add(Ui.Body(Labels.NoVoicesAtAll));
            installedPanel.Children.Add(Ui.Caption(Labels.InstallVoicesDetail));
        }
        else
        {
            foreach (var group in installed
                         .GroupBy(v => v.Language)
                         .OrderByDescending(g => g.Key.StartsWith("ru", StringComparison.OrdinalIgnoreCase)))
            {
                installedPanel.Children.Add(Ui.Heading(LanguageNames.For(group.Key)));
                foreach (var voice in group) installedPanel.Children.Add(VoiceRow(voice));
            }
        }
        _root.Children.Add(installedCard);

        // Who speaks
        _root.Children.Add(Ui.Heading(Labels.VoicesCast));
        var (castCard, castPanel) = Ui.Card(2);
        var cast = _host.Engine.Cast;
        if (cast.Count == 0)
        {
            castPanel.Children.Add(Ui.Caption(Labels.VoicesCastEmpty));
        }
        else
        {
            foreach (var (name, voice) in cast)
            {
                var row = new StackPanel { Spacing = 1, Padding = new Thickness(0, 4, 0, 4) };
                row.Children.Add(Ui.Body(name));
                row.Children.Add(Ui.Caption($"{voice.Name} · {GenderLabel(voice.Gender)} · {LanguageNames.For(voice.Language)}"));
                castPanel.Children.Add(row);
            }
        }
        _root.Children.Add(castCard);
    }

    private FrameworkElement VoiceRow(VoiceProfile voice)
    {
        var grid = new Grid { ColumnSpacing = 8, Padding = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Ui.Body(voice.Name));
        texts.Children.Add(Ui.Caption(GenderLabel(voice.Gender)));
        grid.Children.Add(texts);

        var listen = Ui.IconButton("\uE768", Labels.AddVoiceTest, () =>
            _host.Speech.Speak(Labels.VoiceSample, voice, voice.Language, _host.Settings));
        Grid.SetColumn(listen, 1);
        grid.Children.Add(listen);
        return grid;
    }

    private FrameworkElement CustomRow(CustomVoice voice)
    {
        var grid = new Grid { ColumnSpacing = 8, Padding = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Ui.Body(voice.Name));
        texts.Children.Add(Ui.Caption(
            $"{GenderLabel(voice.Gender)} · {LanguageNames.For(voice.Language)} · " +
            $"{Labels.AddVoicePitch} {voice.Pitch:0.00} · {Labels.AddVoiceRate} {voice.RateScale:0.00}"));
        grid.Children.Add(texts);

        var listen = Ui.IconButton("\uE768", Labels.AddVoiceTest, () =>
        {
            var profile = voice.ToProfile();
            _host.Speech.Speak(Labels.VoiceSample, profile, profile.Language, _host.Settings);
        });
        Grid.SetColumn(listen, 1);
        grid.Children.Add(listen);

        var remove = Ui.IconButton("\uE74D", Labels.RemoveVoice, () =>
        {
            _host.ApplyAndSave(s => s.CustomVoices.RemoveAll(v => v.Id == voice.Id));
            _host.RefreshVoices();
            Build();
        });
        Grid.SetColumn(remove, 2);
        grid.Children.Add(remove);
        return grid;
    }

    private static string GenderLabel(VoiceGender gender) =>
        gender == VoiceGender.Male ? Labels.UnknownMale : Labels.UnknownFemale;

    private async void AddVoice()
    {
        var installed = _host.Speech.Installed;
        if (installed.Count == 0)
        {
            await Ui.ShowDialogAsync(this, Labels.AddVoiceTitle, Labels.NoVoicesAtAll, Labels.AddVoiceCancel);
            return;
        }

        var nameBox = new TextBox { PlaceholderText = Labels.AddVoiceNamePlaceholder, Width = 340 };
        var baseCombo = new ComboBox { Width = 340 };
        foreach (var voice in installed)
        {
            baseCombo.Items.Add($"{voice.Name} · {LanguageNames.For(voice.Language)}");
        }
        baseCombo.SelectedIndex = Math.Max(0, installed.FindIndex(v => v.Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase)));

        var genderCombo = new ComboBox { Width = 340 };
        genderCombo.Items.Add(Labels.UnknownMale);
        genderCombo.Items.Add(Labels.UnknownFemale);
        genderCombo.SelectedIndex = installed[baseCombo.SelectedIndex].Gender == VoiceGender.Male ? 0 : 1;

        var pitch = new Slider { Minimum = 0.5, Maximum = 1.8, StepFrequency = 0.02, Value = 1.0, Width = 340 };
        var rate = new Slider { Minimum = 0.7, Maximum = 1.4, StepFrequency = 0.02, Value = 1.0, Width = 340 };

        var panel = new StackPanel { Spacing = 8, MinWidth = 400 };
        panel.Children.Add(Ui.Caption(Labels.AddVoiceDetail));
        panel.Children.Add(Ui.Field(Labels.AddVoiceName, nameBox));
        panel.Children.Add(Ui.Field(Labels.AddVoiceBase, baseCombo));
        panel.Children.Add(Ui.Field(Labels.AddVoiceGender, genderCombo));
        panel.Children.Add(Ui.Field(Labels.AddVoicePitch, pitch));
        panel.Children.Add(Ui.Field(Labels.AddVoiceRate, rate));
        panel.Children.Add(Ui.Button(Labels.AddVoiceTest, () =>
        {
            var baseVoice = installed[Math.Max(0, baseCombo.SelectedIndex)];
            var preview = new VoiceProfile("preview", "preview", baseVoice.Id,
                genderCombo.SelectedIndex == 0 ? VoiceGender.Male : VoiceGender.Female,
                baseVoice.Language, pitch.Value, rate.Value);
            _host.Speech.Speak(Labels.VoiceSample, preview, baseVoice.Language, _host.Settings);
        }, "\uE768"));

        var dialog = new ContentDialog
        {
            Title = Labels.AddVoiceTitle,
            Content = panel,
            PrimaryButtonText = Labels.AddVoiceSave,
            CloseButtonText = Labels.AddVoiceCancel,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        dialog.PrimaryButtonClick += (_, _) =>
        {
            var baseVoice = installed[Math.Max(0, baseCombo.SelectedIndex)];
            var name = nameBox.Text.Trim();
            if (name.Length == 0) name = $"{baseVoice.Name} {pitch.Value:0.00}";

            var voice = new CustomVoice
            {
                Id = $"custom#{Guid.NewGuid():N}",
                Name = name,
                BaseId = baseVoice.Id,
                Gender = genderCombo.SelectedIndex == 0 ? VoiceGender.Male : VoiceGender.Female,
                Pitch = pitch.Value,
                RateScale = rate.Value,
                Language = baseVoice.Language,
            };
            _host.ApplyAndSave(s => s.CustomVoices.Add(voice));
            _host.RefreshVoices();
            Build();
        };

        await dialog.ShowAsync();
    }

    private async void InstallVoices()
    {
        try
        {
            // The page that adds speech voices, opened in Windows settings: an app
            // cannot install voices itself
            var opened = await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:speech"));
            if (!opened)
            {
                await Ui.ShowDialogAsync(this, Labels.InstallVoices, Labels.InstallVoicesDetail, Labels.AddVoiceCancel);
            }
        }
        catch (Exception)
        {
            await Ui.ShowDialogAsync(this, Labels.InstallVoices, Labels.InstallVoicesDetail, Labels.AddVoiceCancel);
        }
    }
}
