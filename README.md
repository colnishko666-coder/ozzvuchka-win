# Озвучка для Windows 11

Приложение читает субтитры с экрана (окно PS Remote Play или любое другое), распознаёт текст и озвучивает его по-русски. Голоса мужские и женские подбираются по имени говорящего в субтитре.

## Что нужно

- Windows 11 x64
- Visual Studio 2022 с рабочей нагрузкой «Разработка приложений для Windows» (.NET Desktop + Windows App SDK)
- .NET 8 SDK

`dotnet publish` не подходит: задача сборки ресурсов есть только в MSBuild из Visual Studio.

## Сборка

Открой `Ozzvuchka.sln` в Visual Studio, или из консоли:

```powershell
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
& $msbuild src\Ozzvuchka.App\Ozzvuchka.App.csproj /restore /t:Publish `
  /p:Configuration=Release /p:Platform=x64 /p:RuntimeIdentifier=win-x64 `
  /p:SelfContained=true /p:PublishDir="$PWD\publish\" /p:PublishReadyToRun=false
```

Запуск: `publish\Ozzvuchka.exe`.

## Проверки логики

```powershell
dotnet run --project src/Ozzvuchka.Tests/Ozzvuchka.Tests.csproj -c Release
```

## Структура

- `src/Ozzvuchka.Core` — разбор имён, распределение голосов, перевод, настройки
- `src/Ozzvuchka.App` — WinUI 3: захват окна, OCR, озвучка, интерфейс
- `src/Ozzvuchka.Tests` — проверки логики без зависимостей
- `.github/workflows/build.yml` — сборка архива в CI

## Если не открывается

Лог падения при старте: `%LOCALAPPDATA%\Ozzvuchka\startup-error.txt`
