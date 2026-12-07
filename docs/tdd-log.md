# Журнал TDD (PLTSP-9: сповіщення за 5 хв до кінця оплаченого часу)

## Цикл 1: статус сесії за залишком часу

### Red
Коміт: `test: add failing SessionTimer boundary tests (PLTSP-9, Red)`

```
Failed!  - Failed: 4, Passed: 3, Skipped: 0, Total: 7
(remainingSeconds: 300, expected: Warning)  Expected: Warning  Actual: Normal
(remainingSeconds: 1,   expected: Warning)  Expected: Warning  Actual: Normal
(remainingSeconds: 0,   expected: Expired)  Expected: Expired  Actual: Normal
(remainingSeconds: -1,  expected: Expired)  Expected: Expired  Actual: Normal
```
Причина: заглушка `GetStatus` завжди повертає `Normal`.

### Green
Коміт: `feat: implement SessionTimer.GetStatus (PLTSP-9, Green)`

```
Passed!  - Failed: 0, Passed: 7, Skipped: 0, Total: 7
```
Мінімальна реалізація: `remaining <= 0` → Expired; `remaining <= 5 хв` → Warning; інакше Normal.

### Refactor
Коміт: `refactor: extract warning threshold and named checks in SessionTimer (PLTSP-9)`

Поріг винесено в публічну константу `SessionTimer.WarningThreshold`, перевірки — у методи `IsExpired` та `IsWithinWarningWindow`. Поведінка не змінилась:
```
Passed!  - Failed: 0, Passed: 7, Skipped: 0, Total: 7
```

## Цикл 2: одне сповіщення на сесію (залежність INotifier, mock)

### Red
Коміт: `test: add failing SessionNotificationService tests with mock INotifier (PLTSP-9, Red)`

```
Failed!  - Failed: 3, Passed: 9, Skipped: 0, Total: 12
CheckAndNotify_FiveMinutesLeft_SendsNotificationExactlyOnce  Expected: True  Actual: False
CheckAndNotify_FiveMinutesLeft_MessageContainsSpotNumber     Expected invocation on the mock once, but was 0 times
CheckAndNotify_CalledTwiceInWarningWindow_NotifiesOnlyOnce   Expected invocation on the mock once, but was 0 times
```
Причина: заглушка `CheckAndNotify` нічого не надсилає. Тести «не надсилати» (залишок > 5 хв, час вичерпано) проходять, бо заглушка теж нічого не надсилає.

### Green
Коміт: `feat: notify driver once when 5 minutes of paid time remain (PLTSP-9, Green)`

```
Passed!  - Failed: 0, Passed: 12, Skipped: 0, Total: 12
```
Мінімальна реалізація: статус не `Warning` → вихід; ключ `місце|paidUntil` уже є в `HashSet` → вихід; інакше `INotifier.Send`.

### Refactor
Коміт: `refactor: extract message and key builders in SessionNotificationService (PLTSP-9)`

Створення ключа дедуплікації та тексту повідомлення винесено в `BuildKey` і `BuildMessage`. Поведінка не змінилась:
```
Passed!  - Failed: 0, Passed: 29, Skipped: 0, Total: 29
```

## Цикл 3: збій залежності INotifier (stub, TC-22)

### Red
Коміт: `test: add failing stub tests for notifier failure (PLTSP-9, Red)`

```
Failed!  - Failed: 2, Passed: 41, Skipped: 0, Total: 43
CheckAndNotify_NotifierThrows_DoesNotThrowAndReturnsFalse   System.InvalidOperationException : Push-сервіс недоступний
CheckAndNotify_NotifierFailedOnce_RetriesOnNextCheck        System.InvalidOperationException : Push-сервіс недоступний
```
Причина: сервіс не обробляє виняток залежності, і він «вилітає» назовні.

### Green
Коміт: `feat: handle notifier failure and retry on next check (PLTSP-9, Green)`

```
Passed!  - Failed: 0, Passed: 43, Skipped: 0, Total: 43
```
Мінімальна реалізація: `try/catch` навколо `INotifier.Send`; ключ дедуплікації додається лише після успішного надсилання.

### Refactor
Не потрібен: код мінімальний, тести зелені.

## Незалежність тестів (FIRST: Independent)
Окремий запуск одного тесту за назвою дає той самий результат, що й повний набір:
```
dotnet test ParkUITest.sln --no-build --filter "FullyQualifiedName~ReleaseExpired_AfterFifteenMinutes_FreesSpotAndRemovesBooking"
Passed!  - Failed: 0, Passed: 1, Skipped: 0, Total: 1
```
Повний набір після додавання інтеграційних тестів: `Passed: 54, Total: 54`.
