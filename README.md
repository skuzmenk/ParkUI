# ParkUITest — сервіс трекінгу паркувальних місць

Навчальний проєкт (ЛР «Автоматизоване тестування ПЗ»): бізнес-логіка на C# з модульними, mock/stub та інтеграційними тестами.

## Що всередині

| Шлях | Призначення |
|---|---|
| `src/ParkingTracker` | Бізнес-логіка: сесія й сповіщення (PLTSP-9), бронь (PLTSP-7), вартість (PLTSP-8), місця й фільтр (PLTSP-5/6), SQLite-репозиторій |
| `tests/ParkingTracker.Tests` | xUnit + Moq + SQLite `:memory:` |
| `docs/` | Тест-кейси, середовище, журнал TDD, покриття й мутації, простежуваність |

## Версії інструментів

| Інструмент | Версія |
|---|---|
| .NET SDK | 8.0 або новіший (перевірено: 11.0.100); цільова платформа `net8.0` |
| xUnit / Moq / Microsoft.Data.Sqlite / coverlet.collector | 2.9.2 / 4.20.72 / 8.0.10 / 6.0.2 |
| ReportGenerator (локальний інструмент) | 5.4.1 |

> Для запуску тестів потрібен **.NET 8 runtime** (тести збираються під `net8.0`).

## Запуск (одна команда)

### Windows (PowerShell)
```powershell
dotnet --version
git clone https://github.com/skuzmenk/ParkUITest.git
cd ParkUITest
dotnet test ParkUITest.sln
```

### Linux / macOS (bash, zsh)
```bash
dotnet --version
git clone https://github.com/skuzmenk/ParkUITest.git
cd ParkUITest
dotnet test ParkUITest.sln
```

Очікуваний результат: `Passed! - Failed: 0, Passed: 61`.

## Один тест за назвою
```
dotnet test ParkUITest.sln --filter "FullyQualifiedName~ReleaseExpired_AfterFifteenMinutes_FreesSpotAndRemovesBooking"
```

## Покриття та HTML-звіт (однаково на всіх ОС)
```
dotnet tool restore
dotnet test ParkUITest.sln --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet reportgenerator "-reports:TestResults/*/coverage.cobertura.xml" "-targetdir:coveragereport" "-reporttypes:Html;TextSummary"
```
Відкрити `coveragereport/index.html`. Поточне покриття: рядки 100%, гілки 97.7%.

## Переносимість

- Час і дата передаються параметрами (`DateTime now`), `DateTime.Now` у коді немає; усі моменти часу — UTC.
- Дати в БД — рядки фіксованого формату з `CultureInfo.InvariantCulture`; числа в тестах розбираються з `InvariantCulture`.
- Гроші — лише `decimal`.
- Шляхів до файлів у коді й тестах немає; БД для тестів — `Data Source=:memory:`.
- Файли в UTF-8; `.gitattributes` містить `* text=auto`.
- CI (`.github/workflows/tests.yml`) запускає тести на Ubuntu, Windows і macOS.

## Типові проблеми

| Проблема | Рішення |
|---|---|
| `could not load ... Application Control policy has blocked this file` (Windows) | Політика Smart App Control/WDAC блокує непідписані збірки: додайте виняток для каталогу проєкту або запустіть у контейнері/на іншій машині |
| Кирилиця в консолі як `???` | Windows: `chcp 65001`; Linux/macOS: `export LANG=en_US.UTF-8` |
| `You must install or update .NET` | Встановіть .NET 8 runtime |

## Запуск прототипу (Етап 1: API)

```powershell
dotnet run --project src/ParkingTracker.Api --urls http://localhost:5000
```n
БД SQLite створюється в `src/ParkingTracker.Api/App_Data/parkui.db` із початковими даними. Демо-акаунти: `driver/driver123`, `admin/admin123`, `owner/owner123`. Тести: `dotnet test`.

