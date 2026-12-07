# Середовище тестування

Навчальний проєкт: «Сервіс трекінгу паркувальних місць» (Jira: PLTSP).

| Компонент | Значення |
|---|---|
| ОС (основна) | Windows 10.0.26300 (Microsoft Windows NT 10.0.26300.0) |
| ОС (друга, для перевірки відтворюваності) | Ubuntu Linux (`ubuntu-latest`) та macOS (`macos-latest`) у контейнерах GitHub Actions CI |
| Мова / платформа | C#, target framework `net8.0` |
| .NET SDK | 11.0.100 локально (збірка під `net8.0`); `8.0.x` у контейнерах GitHub Actions |
| Фреймворк тестів | xUnit 2.9.2 (`xunit.runner.visualstudio` 2.8.2, `Microsoft.NET.Test.Sdk` 17.11.1) |
| Mock-бібліотека | Moq 4.20.72 |
| БД для інтеграційних тестів | Microsoft.Data.Sqlite 8.0.10, `Data Source=:memory:` |
| Покриття коду | coverlet.collector 6.0.2 + ReportGenerator 5.4.1 (`dotnet-tools.json`) |
| Git | 2.56.1 (windows) |
| IDE | Google Antigravity IDE — усі команди виконуються з CLI незалежно від IDE |

## Команди (Windows PowerShell; на Linux/macOS ідентичні)

```
dotnet --version
dotnet test ParkUITest.sln
dotnet test ParkUITest.sln --collect:"XPlat Code Coverage"
```

## Правила переносимості

- Шляхи формуються через `Path.Combine`, абсолютні шляхи заборонені.
- Грошові суми — лише `decimal`; числа з рядків розбираються з `CultureInfo.InvariantCulture`.
- Поточний час/дата у логіку не потрапляють: передаються параметром (`DateTime now`).
- Файли у UTF-8, `.gitattributes` містить `* text=auto`.
