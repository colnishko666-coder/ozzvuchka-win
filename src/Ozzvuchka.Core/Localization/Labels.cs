namespace Ozzvuchka.Core.Localization;

/// <summary>Every label the app shows, in both languages.</summary>
/// <remarks>
/// Kept in one place and written as a ternary so the two languages cannot drift
/// apart: a new label is a compile-time constant, not a resource key that might
/// be missing at run time.
/// </remarks>
public static class Labels
{
    private static bool Ru => Strings.IsRussian;

    // MARK: - App and navigation

    public static string AppName => Ru ? "Озвучка" : "Voiceover";
    public static string Tagline => Ru ? "Субтитры PS5 — вслух" : "PS5 subtitles, out loud";
    public static string NavHome => Ru ? "Озвучка" : "Voiceover";
    public static string NavVoices => Ru ? "Голоса" : "Voices";
    public static string NavSettings => Ru ? "Настройки" : "Settings";
    public static string NavLog => Ru ? "Журнал" : "Log";
    public static string NavAbout => Ru ? "О программе" : "About";

    // MARK: - Home

    public static string HomeTitle => Ru ? "Озвучка субтитров" : "Subtitle voiceover";
    public static string HomeSubtitle => Ru
        ? "Запустите PS Remote Play, выберите его окно — и приложение будет читать субтитры с экрана и говорить их."
        : "Start PS Remote Play, pick its window, and the app reads the subtitles off the screen and speaks them.";
    public static string StepWindow => Ru ? "1. Окно игры" : "1. Game window";
    public static string StepWindowDetail => Ru
        ? "Выберите окно PS Remote Play. Окно можно перекрывать — захват идёт прямо из него."
        : "Pick the PS Remote Play window. You may cover it — capture reads it directly.";
    public static string PickWindow => Ru ? "Выбрать окно" : "Pick a window";
    public static string NoWindow => Ru ? "Окно не выбрано" : "No window picked";
    public static string StepRegion => Ru ? "2. Область субтитров" : "2. Subtitle area";
    public static string StepGo => Ru ? "3. Включить озвучку" : "3. Turn the voiceover on";
    public static string Enable => Ru ? "Включить озвучку" : "Turn on the voiceover";
    public static string Disable => Ru ? "Выключить озвучку" : "Turn off the voiceover";
    public static string TestVoice => Ru ? "Проверить голос" : "Test the voice";
    public static string PreviewTitle => Ru ? "Что слышно" : "What is heard";
    public static string PreviewEmpty => Ru
        ? "Пока ничего. Включите субтитры в игре и нажмите «Включить озвучку»."
        : "Nothing yet. Turn subtitles on in the game and press “Turn on the voiceover”.";
    public static string SpeakerLabel => Ru ? "Говорит" : "Speaker";
    public static string SpokenLabel => Ru ? "Произносит" : "Says";
    public static string StatusIdle => Ru ? "Озвучка выключена" : "Voiceover off";
    public static string StatusReading => Ru ? "Читает экран" : "Reading the screen";
    public static string StatusTalking => Ru ? "Говорит" : "Speaking";
    public static string StatusNoWindow => Ru ? "Окно не выбрано" : "No window picked";
    public static string StatusFailed => Ru ? "Не удалось начать чтение" : "Could not start reading";
    public static string StatusScreenCopy => Ru ? "Читает экран (копирование)" : "Reading the screen (copy)";
    public static string StatusSpeechFailed => Ru ? "Не удалось озвучить" : "Could not speak";
    public static string SpeechNoVoice => Ru
        ? "В системе не нашлось ни одного голоса для озвучивания. Откройте «Голоса» → «Установить голоса Windows» и добавьте русский голос."
        : "No speech voice was found on this machine. Open “Voices” → “Install Windows voices” and add a Russian voice.";

    // MARK: - Window picker

    public static string PickerTitle => Ru ? "Выберите окно" : "Pick a window";
    public static string PickerDetail => Ru
        ? "Выберите окно, в котором идёт игра. Чаще всего это «PS Remote Play»."
        : "Choose the window the game is in. Usually that is “PS Remote Play”.";
    public static string PickerEmpty => Ru
        ? "Подходящих окон не нашлось. Запустите PS Remote Play и попробуйте снова."
        : "No suitable window found. Start PS Remote Play and try again.";
    public static string PickerCancel => Ru ? "Отмена" : "Cancel";
    public static string PickerChoose => Ru ? "Выбрать" : "Choose";

    // MARK: - Settings

    public static string SettingsTitle => Ru ? "Настройки" : "Settings";
    public static string SectionReading => Ru ? "Распознавание" : "Recognition";
    public static string SectionSpeakers => Ru ? "Говорящие" : "Speakers";
    public static string SectionVoice => Ru ? "Голос" : "Voice";
    public static string SectionTranslation => Ru ? "Перевод" : "Translation";
    public static string SectionInterface => Ru ? "Интерфейс" : "Interface";
    public static string SectionDebug => Ru ? "Отладка" : "Debug";

    public static string RegionLabel => Ru ? "Область субтитров" : "Subtitle area";
    public static string RegionBottom => Ru ? "Нижняя полоса" : "Bottom band";
    public static string RegionBottomDetail => Ru
        ? "Обычное место субтитров в играх — работает в большинстве"
        : "The usual subtitle place in games — works in most";
    public static string RegionBottomTall => Ru ? "Нижняя треть" : "Bottom third";
    public static string RegionBottomTallDetail => Ru
        ? "Если в игре две строки или подпись говорящего"
        : "For two-line subtitles and speaker names";
    public static string RegionLowerThird => Ru ? "Нижняя треть без края" : "Lower third, above the edge";
    public static string RegionLowerThirdDetail => Ru
        ? "Если игра рисует свою полосу под субтитрами"
        : "When the game draws its own bar under the text";
    public static string RegionCenter => Ru ? "Центр" : "Centre";
    public static string RegionCenterDetail => Ru
        ? "Если субтитры выше центра экрана"
        : "When subtitles sit above the middle";
    public static string RegionWhole => Ru ? "Весь экран" : "Whole screen";
    public static string RegionWholeDetail => Ru
        ? "Медленнее, но находит текст где угодно"
        : "Slower, but finds the text anywhere";

    public static string SubtitleLanguage => Ru ? "Язык субтитров" : "Subtitle language";
    public static string LanguageEnglish => Ru ? "Английский" : "English";
    public static string LanguageRussian => Ru ? "Русский" : "Russian";
    public static string LanguageAuto => Ru ? "Определять сам" : "Detect automatically";

    public static string Timing => Ru ? "Когда говорить" : "When to speak";
    public static string TimingPrompt => Ru ? "Сразу" : "Right away";
    public static string TimingPromptDetail => Ru
        ? "Быстрее, иногда начнёт строку, которую игра ещё дописывает"
        : "Faster; may start a line the game is still writing";
    public static string TimingRelaxed => Ru ? "С паузой" : "With a pause";
    public static string TimingRelaxedDetail => Ru
        ? "Ждёт, пока строка дорисуется целиком"
        : "Waits until the line is fully drawn";

    public static string DetectSpeakers => Ru ? "Различать говорящих по имени" : "Tell speakers apart by name";
    public static string DetectSpeakersDetail => Ru
        ? "Если субтитр начинается с имени — «ДЖОН: Привет» или имя стоит строкой выше — каждому персонажу достаётся свой голос: мужчине мужской, женщине женский. Один и тот же персонаж всегда говорит одним голосом, а двое мужчин в сцене звучат по-разному."
        : "When a line starts with a name — “JOHN: Hello”, or the name on the line above — each character gets its own voice: a male one for a man, a female one for a woman. The same character always keeps its voice, and two men in a scene sound different.";
    public static string UnknownSpeaker => Ru ? "Если имя не распознать" : "When no name is recognised";
    public static string UnknownMale => Ru ? "Мужской голос" : "A male voice";
    public static string UnknownFemale => Ru ? "Женский голос" : "A female voice";
    public static string MalesInScene => Ru ? "Мужских голосов в сцене" : "Male voices per scene";
    public static string FemalesInScene => Ru ? "Женских голосов в сцене" : "Female voices per scene";
    public static string PickAutomatically => Ru ? "Подобрать сам" : "Pick automatically";
    public static string NarratorVoice => Ru ? "Голос рассказчика" : "Narrator voice";
    public static string NarratorDetail => Ru
        ? "Рассказчик говорит строки без имени и то, где пол определить нельзя."
        : "The narrator speaks lines without a name, and anything whose gender cannot be told.";
    public static string BestAvailable => Ru ? "Лучший доступный" : "Best available";
    public static string NarratorPitch => Ru ? "Высота голоса рассказчика" : "Narrator pitch";
    public static string VoiceQualityNote => Ru
        ? "Windows обычно даёт один русский голос; остальные персонажи получаются изменением его высоты. Дополнительные голоса ставятся в «Параметры › Время и язык › Речь»."
        : "Windows usually gives one Russian voice; other characters come from changing its pitch. More voices are installed in Settings › Time & language › Speech.";
    public static string NoRussianVoice => Ru
        ? "Русские голоса не найдены. Добавьте русский голос в «Параметры › Время и язык › Речь › Голоса»."
        : "No Russian voice found. Add a Russian voice in Settings › Time & language › Speech › Voices.";
    public static string TestMale => Ru ? "Послушать мужской" : "Hear the male voice";
    public static string TestFemale => Ru ? "Послушать женский" : "Hear the female voice";
    public static string TestSampleText => Ru
        ? "Джон: Я ждал тебя здесь очень долго. Мэри: Прости, я не могла прийти раньше."
        : "John: I have waited for you here a very long time. Mary: Sorry, I could not come earlier.";

    public static string RateLabel => Ru ? "Скорость речи" : "Speaking rate";
    public static string VolumeLabel => Ru ? "Громкость голоса" : "Voice volume";
    public static string DuckLabel => Ru ? "Приглушать игру" : "Duck the game audio";
    public static string DuckDetail => Ru
        ? "Насколько тише становится игра, пока говорит голос."
        : "How much quieter the game gets while the voice talks.";

    public static string TranslateToggle => Ru ? "Переводить на русский" : "Translate into Russian";
    public static string TranslateDetail => Ru
        ? "Английская строка переводится перед озвучкой."
        : "An English line is translated before it is spoken.";
    public static string DeepLKeyLabel => Ru ? "Ключ DeepL" : "DeepL key";
    public static string DeepLKeyDetail => Ru
        ? "Необязательно. С ключом перевод точнее; без ключа используется бесплатный MyMemory. Ключ остаётся на этом компьютере."
        : "Optional. A key gives better translation; without one the free MyMemory is used. The key stays on this computer.";

    public static string LanguageLabel => Ru ? "Язык интерфейса" : "Interface language";
    public static string LanguageSystem => Ru ? "Как в системе" : "As in the system";
    public static string InterfaceLanguageNote => Ru
        ? "Голос озвучки не зависит от этого переключателя — он говорит на языке оригинала или по-русски, как выбрано в «Голосе»."
        : "The voice does not follow this switch — it speaks the original language or Russian, as chosen under Voice.";

    public static string ShowCaptured => Ru ? "Показывать распознанную строку" : "Show the recognised line";
    public static string ShowCapturedDetail => Ru
        ? "Строка видна в приложении. Помогает понять, правильно ли выбрана область субтитров."
        : "The line is shown in the app. Helps tell whether the subtitle area is right.";
    public static string SampleRate => Ru ? "Частота проверки экрана" : "Screen sampling rate";
    public static string Settle => Ru ? "Пауза перед озвучкой" : "Pause before speaking";
    public static string Backend => Ru ? "Способ захвата" : "Capture method";
    public static string BackendGraphics => Ru ? "Захват окна (быстрее)" : "Window capture (faster)";
    public static string BackendCopy => Ru ? "Копирование с экрана (запасной)" : "Screen copy (fallback)";
    public static string BackendDetail => Ru
        ? "Если захват окна даёт чёрный кадр, переключитесь на копирование с экрана: тогда окно должно быть на виду."
        : "If window capture gives a black frame, switch to screen copy — the window then has to stay visible.";

    // MARK: - Voice mode

    public static string ModeLabel => Ru ? "Режим озвучки" : "Voiceover mode";
    public static string ModeRussian => Ru ? "По-русски" : "In Russian";
    public static string ModeRussianDetail => Ru
        ? "Строка переводится и произносится русским голосом."
        : "The line is translated and spoken by a Russian voice.";
    public static string ModeOriginal => Ru ? "Оригинальными голосами" : "Original voices";
    public static string ModeOriginalDetail => Ru
        ? "Без перевода: английская строка читается английским голосом, русская — русским. Нужны голоса нужного языка в Windows."
        : "No translation: an English line is read by an English voice, a Russian one by a Russian voice. Needs voices of that language in Windows.";

    // MARK: - Voices page

    public static string VoicesTitle => Ru ? "Голоса" : "Voices";
    public static string VoicesSubtitle => Ru
        ? "Все голоса, которые нашлись на этом компьютере, ваши собственные голоса и кто из персонажей каким говорит."
        : "Every voice found on this computer, the ones you made yourself, and which character speaks with which.";
    public static string VoicesInstalled => Ru ? "Голоса системы" : "System voices";
    public static string VoicesCast => Ru ? "Кто говорит" : "Who speaks";
    public static string VoicesCastEmpty => Ru
        ? "Ещё никто не говорил. Включите озвучку, и здесь появится список персонажей."
        : "Nobody has spoken yet. Turn the voiceover on and the characters will appear here.";
    public static string AddVoice => Ru ? "Добавить голос" : "Add a voice";
    public static string AddVoiceTitle => Ru ? "Свой голос" : "A voice of your own";
    public static string AddVoiceDetail => Ru
        ? "Соберите голос из установленного: выберите основу, пол и высоту. Он появится в списках рядом с остальными."
        : "Build a voice from an installed one: choose the base, the gender and the pitch. It then appears in the lists with the rest.";
    public static string AddVoiceName => Ru ? "Название" : "Name";
    public static string AddVoiceNamePlaceholder => Ru ? "Например «Бархат»" : "For example “Velvet”";
    public static string AddVoiceBase => Ru ? "Основа" : "Base voice";
    public static string AddVoiceGender => Ru ? "Пол" : "Gender";
    public static string AddVoicePitch => Ru ? "Высота" : "Pitch";
    public static string AddVoiceRate => Ru ? "Темп" : "Tempo";
    public static string AddVoiceSave => Ru ? "Добавить" : "Add";
    public static string AddVoiceCancel => Ru ? "Отмена" : "Cancel";
    public static string AddVoiceTest => Ru ? "Послушать" : "Listen";
    public static string RemoveVoice => Ru ? "Удалить" : "Remove";
    public static string CustomVoicesTitle => Ru ? "Мои голоса" : "My voices";
    public static string CustomVoicesEmpty => Ru
        ? "Пока нет своих голосов. Нажмите «Добавить голос», чтобы собрать нужный."
        : "No voices of your own yet. Press “Add a voice” to build one.";
    public static string InstallVoices => Ru ? "Установить голоса Windows" : "Install Windows voices";
    public static string InstallVoicesDetail => Ru
        ? "Откроет параметры Windows, где добавляются русские и другие голоса: «Время и язык › Речь › Голоса»."
        : "Opens the Windows settings page where Russian and other voices are added: Time & language › Speech › Voices.";
    public static string RefreshVoicesList => Ru ? "Обновить список" : "Refresh the list";
    public static string VoiceSample => Ru ? "Проверка голоса. Раз, два, три." : "Testing the voice. One, two, three.";
    public static string NoVoicesAtAll => Ru
        ? "Голосов не найдено. Установите хотя бы один голос Windows."
        : "No voices found. Install at least one Windows voice.";

    // MARK: - Log

    public static string LogTitle => Ru ? "Журнал" : "Log";
    public static string LogSubtitle => Ru
        ? "Последние строки: что было на экране, что услышали и каким голосом."
        : "Recent lines: what was on screen, what was heard, and in which voice.";
    public static string LogEmpty => Ru ? "Пока пусто" : "Empty so far";
    public static string LogClear => Ru ? "Очистить" : "Clear";

    // MARK: - About

    public static string AboutTitle => Ru ? "О программе" : "About";
    public static string AboutText => Ru
        ? "«Озвучка» читает субтитры игры с окна PS Remote Play, распознаёт текст и говорит его. Камера и дополнительные устройства не нужны: всё берётся из того, что показывает сама игра."
        : "“Voiceover” reads a game's subtitles from the PS Remote Play window, recognises the text and speaks it. No camera or extra hardware: it uses what the game itself shows.";
    public static string AboutPrivacy => Ru
        ? "Изображение с экрана остаётся на компьютере. В сеть уходит только текст строки — и только когда включён перевод."
        : "The screen picture stays on this computer. Only the text of a line goes out, and only when translation is on.";
    public static string AboutShortcuts => Ru
        ? "Горячие клавиши: F9 — включить или выключить озвучку, F10 — замолчать."
        : "Shortcuts: F9 turns the voiceover on or off, F10 silences the voice.";
}
