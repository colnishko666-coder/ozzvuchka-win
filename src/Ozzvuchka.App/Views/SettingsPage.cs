using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Ozzvuchka.Core.Casting;
using Ozzvuchka.Core.Localization;
using Ozzvuchka.Core.Models;

namespace Ozzvuchka.App.Views;

/// <summary>Every setting, in the order it matters: reading, speakers, voice, translation.</summary>
/// <remarks>
/// Each change is applied and saved immediately — there is no "apply" button,
/// because the app is usually tuned while a game is running and the effect has
/// to be heard at once.
/// </remarks>
public sealed class SettingsPage : Page
{
    private readonly AppHost _host = AppHost.Current;
    private readonly StackPanel _root = new() { Spacing = 0 };

    public SettingsPage()
    {
        Content = Ui.Scroll(_root);
        Loaded += (_, _) => Build();
    }

    private void Build()
    {
        _root.Children.Clear();
        var s = _host.Settings;

        _root.Children.Add(Ui.Title(Labels.SettingsTitle));

        // Recognition
        _root.Children.Add(Ui.Heading(Labels.SectionReading));
        var (readingCard, readingPanel) = Ui.Card();
        var regions = RegionChoices();
        var regionDetail = Ui.Caption(regions[RegionIndex(s.Region)].Detail);
        readingPanel.Children.Add(Ui.Field(Labels.RegionLabel,
            Ui.Combo(regions.Select(r => r.Label), RegionIndex(s.Region), index =>
            {
                regionDetail.Text = regions[index].Detail;
                _host.ApplyAndSave(x => x.Region = regions[index].Region);
            }, 340)));
        readingPanel.Children.Add(regionDetail);
        readingPanel.Children.Add(Ui.Field(Labels.SubtitleLanguage,
            Ui.Combo(new[] { Labels.LanguageEnglish, Labels.LanguageRussian, Labels.LanguageAuto },
                (int)s.SubtitleLanguage,
                index => _host.ApplyAndSave(x => x.SubtitleLanguage = (SubtitleLanguage)index), 340)));
        readingPanel.Children.Add(Ui.Field(Labels.Timing,
            Ui.Combo(new[] { Labels.TimingPrompt, Labels.TimingRelaxed }, (int)s.Timing,
                index => _host.ApplyAndSave(x => x.Timing = (DubTiming)index), 340),
            s.Timing == DubTiming.Prompt ? Labels.TimingPromptDetail : Labels.TimingRelaxedDetail));
        readingPanel.Children.Add(Ui.Row(Labels.Backend, Labels.BackendDetail,
            Ui.Combo(new[] { Labels.BackendGraphics, Labels.BackendCopy }, (int)s.Backend,
                index => _host.ApplyAndSave(x => x.Backend = (CaptureBackend)index), 280)));
        _root.Children.Add(readingCard);

        // Speakers
        _root.Children.Add(Ui.Heading(Labels.SectionSpeakers));
        var (speakersCard, speakersPanel) = Ui.Card();
        speakersPanel.Children.Add(Ui.Row(Labels.DetectSpeakers, Labels.DetectSpeakersDetail,
            Ui.Toggle(s.DetectSpeakers, value => _host.ApplyAndSave(x => x.DetectSpeakers = value))));
        speakersPanel.Children.Add(Ui.Field(Labels.UnknownSpeaker,
            Ui.Combo(new[] { Labels.UnknownMale, Labels.UnknownFemale }, (int)s.UnknownSpeaker,
                index => _host.ApplyAndSave(x => x.UnknownSpeaker = (VoiceGender)index), 280)));
        speakersPanel.Children.Add(Ui.Field(Labels.MalesInScene,
            Ui.Slider(s.MalesPerGender, 1, 4, 1, value => _host.ApplyAndSave(x => x.MalesPerGender = (int)value))));
        speakersPanel.Children.Add(Ui.Field(Labels.FemalesInScene,
            Ui.Slider(s.FemalesPerGender, 1, 4, 1, value => _host.ApplyAndSave(x => x.FemalesPerGender = (int)value))));
        _root.Children.Add(speakersCard);

        // Voice: the mode first, because it changes what the rest means
        _root.Children.Add(Ui.Heading(Labels.SectionVoice));
        var (voiceCard, voicePanel) = Ui.Card();

        var modeDetail = Ui.Caption(s.OriginalVoices ? Labels.ModeOriginalDetail : Labels.ModeRussianDetail);
        voicePanel.Children.Add(Ui.Field(Labels.ModeLabel,
            Ui.Combo(new[] { Labels.ModeRussian, Labels.ModeOriginal }, s.OriginalVoices ? 1 : 0, index =>
            {
                var original = index == 1;
                modeDetail.Text = original ? Labels.ModeOriginalDetail : Labels.ModeRussianDetail;
                _host.ApplyAndSave(x =>
                {
                    x.OriginalVoices = original;
                    x.TranslateToRussian = !original;
                });
                _host.Engine.SetTranslator(_host.CreateTranslator());
                _host.Engine.Reset();
            }, 340)));
        voicePanel.Children.Add(modeDetail);

        var maleVoices = _host.Voices.Where(v => v.Gender == VoiceGender.Male).ToList();
        var femaleVoices = _host.Voices.Where(v => v.Gender == VoiceGender.Female).ToList();

        voicePanel.Children.Add(Ui.Field(Labels.UnknownMale,
            Ui.Combo(new[] { Labels.PickAutomatically }.Concat(maleVoices.Select(VoiceLabel)),
                Math.Max(0, maleVoices.FindIndex(v => v.Id == s.MaleVoiceId) + 1),
                index => _host.ApplyAndSave(x =>
                    x.MaleVoiceId = index <= 0 ? string.Empty : maleVoices[index - 1].Id), 380)));

        voicePanel.Children.Add(Ui.Field(Labels.UnknownFemale,
            Ui.Combo(new[] { Labels.PickAutomatically }.Concat(femaleVoices.Select(VoiceLabel)),
                Math.Max(0, femaleVoices.FindIndex(v => v.Id == s.FemaleVoiceId) + 1),
                index => _host.ApplyAndSave(x =>
                    x.FemaleVoiceId = index <= 0 ? string.Empty : femaleVoices[index - 1].Id), 380)));

        voicePanel.Children.Add(Ui.Field(Labels.NarratorVoice,
            Ui.Combo(new[] { Labels.BestAvailable }.Concat(_host.Voices.Select(VoiceLabel)),
                Math.Max(0, _host.Voices.FindIndex(v => v.Id == s.NarratorVoiceId) + 1),
                index => _host.ApplyAndSave(x =>
                    x.NarratorVoiceId = index <= 0 ? string.Empty : _host.Voices[index - 1].Id), 380),
            Labels.NarratorDetail));

        voicePanel.Children.Add(Ui.Field(Labels.NarratorPitch,
            Ui.Slider(s.NarratorPitch, 0.6, 1.5, 0.02, value => _host.ApplyAndSave(x => x.NarratorPitch = value))));

        var testRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Padding = new Thickness(0, 4, 0, 4),
        };
        testRow.Children.Add(Ui.Button(Labels.TestMale, () =>
        {
            var (male, _) = _host.Engine.SampleVoices(SampleLanguage());
            _host.Engine.Preview(Labels.TestSampleText, male, SampleLanguage());
        }, "\uE768"));
        testRow.Children.Add(Ui.Button(Labels.TestFemale, () =>
        {
            var (_, female) = _host.Engine.SampleVoices(SampleLanguage());
            _host.Engine.Preview(Labels.TestSampleText, female, SampleLanguage());
        }, "\uE768"));
        voicePanel.Children.Add(testRow);
        voicePanel.Children.Add(Ui.Caption(_host.Speech.HasRussianVoice ? Labels.VoiceQualityNote : Labels.NoRussianVoice));

        voicePanel.Children.Add(Ui.Field(Labels.RateLabel,
            Ui.Slider(s.Rate, 0.5, 2.0, 0.05, value => _host.ApplyAndSave(x => x.Rate = value))));
        voicePanel.Children.Add(Ui.Field(Labels.VolumeLabel,
            Ui.Slider(s.Volume, 0, 1, 0.05, value => _host.ApplyAndSave(x => x.Volume = value))));
        voicePanel.Children.Add(Ui.Row(Labels.DuckLabel, Labels.DuckDetail,
            Ui.Toggle(s.DuckEnabled, value => _host.ApplyAndSave(x => x.DuckEnabled = value))));
        voicePanel.Children.Add(Ui.Field(Labels.DuckLabel,
            Ui.Slider(s.DuckGameAudio, 0, 1, 0.05, value => _host.ApplyAndSave(x => x.DuckGameAudio = value))));
        _root.Children.Add(voiceCard);

        // Translation
        _root.Children.Add(Ui.Heading(Labels.SectionTranslation));
        var (translateCard, translatePanel) = Ui.Card();
        translatePanel.Children.Add(Ui.Row(Labels.TranslateToggle, Labels.TranslateDetail,
            Ui.Toggle(s.TranslateToRussian && !s.OriginalVoices, value =>
            {
                _host.ApplyAndSave(x =>
                {
                    x.TranslateToRussian = value;
                    if (value) x.OriginalVoices = false;
                });
                _host.Engine.SetTranslator(_host.CreateTranslator());
                _host.Engine.Reset();
            })));
        var keyBox = new PasswordBox
        {
            Password = s.TranslatorKey,
            PlaceholderText = "DeepL API key",
            Width = 380,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        keyBox.PasswordChanged += (_, _) =>
        {
            _host.ApplyAndSave(x => x.TranslatorKey = keyBox.Password);
            _host.Engine.SetTranslator(_host.CreateTranslator());
        };
        translatePanel.Children.Add(Ui.Field(Labels.DeepLKeyLabel, keyBox, Labels.DeepLKeyDetail));
        _root.Children.Add(translateCard);

        // Interface
        _root.Children.Add(Ui.Heading(Labels.SectionInterface));
        var (uiCard, uiPanel) = Ui.Card();
        uiPanel.Children.Add(Ui.Field(Labels.LanguageLabel,
            Ui.Combo(new[] { Labels.LanguageSystem, Labels.LanguageRussian, Labels.LanguageEnglish },
                (int)s.Language,
                index => _host.ApplyAndSave(x => x.Language = (AppLanguage)index), 340),
            Labels.InterfaceLanguageNote));
        _root.Children.Add(uiCard);

        // Debug
        _root.Children.Add(Ui.Heading(Labels.SectionDebug));
        var (debugCard, debugPanel) = Ui.Card();
        debugPanel.Children.Add(Ui.Row(Labels.ShowCaptured, Labels.ShowCapturedDetail,
            Ui.Toggle(s.ShowCapturedText, value => _host.ApplyAndSave(x => x.ShowCapturedText = value))));
        debugPanel.Children.Add(Ui.Field(Labels.SampleRate,
            Ui.Slider(s.SampleMilliseconds, 100, 800, 25,
                value => _host.ApplyAndSave(x => x.SampleMilliseconds = (int)value))));
        debugPanel.Children.Add(Ui.Field(Labels.Settle,
            Ui.Slider(s.SettleSeconds, 0.1, 2.0, 0.05,
                value => _host.ApplyAndSave(x => x.SettleSeconds = value))));
        _root.Children.Add(debugCard);
    }

    private string SampleLanguage() => _host.Settings.OriginalVoices ? "en" : "ru";

    private static string VoiceLabel(VoiceProfile voice) =>
        $"{voice.Name} · {LanguageNames.For(voice.Language)}";

    private sealed record RegionChoice(SubtitleRegion Region, string Label, string Detail);

    private static List<RegionChoice> RegionChoices() => new()
    {
        new(SubtitleRegion.Bottom, Labels.RegionBottom, Labels.RegionBottomDetail),
        new(SubtitleRegion.BottomTall, Labels.RegionBottomTall, Labels.RegionBottomTallDetail),
        new(SubtitleRegion.LowerThird, Labels.RegionLowerThird, Labels.RegionLowerThirdDetail),
        new(SubtitleRegion.Center, Labels.RegionCenter, Labels.RegionCenterDetail),
        new(SubtitleRegion.WholeScreen, Labels.RegionWhole, Labels.RegionWholeDetail),
    };

    private static int RegionIndex(SubtitleRegion region) =>
        Math.Max(0, Enum.GetValues<SubtitleRegion>().ToList().IndexOf(region));
}
