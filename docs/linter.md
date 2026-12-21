# Статическая проверка кода

## Команды
```bash
dotnet format --verify-no-changes
dotnet build src/MakePredictions.Web/MakePredictions.Web.csproj
dotnet build tests/MakePredictions.Web.Tests/MakePredictions.Web.Tests.csproj
# опционально: roslynator analyze src/MakePredictions.Web/MakePredictions.Web.csproj
```

## Что проверялось и что исправлено
1. `Stream` alias в `StreamService.cs` — анализ конфликта с `System.IO.Stream`, проверка using.
2. `catch (DbUpdateException)` в `StreamService.AwardViewAsync` — возвращает `AlreadyAwarded`, добавлено логирование.
3. Nullable-предупреждения — в проекте включён `<Nullable>enable</Nullable>`; предупреждения компилятора C# отсутствуют.
4. `DateTime.UtcNow` / `DateTimeOffset` — рекомендация на будущее (не ошибка).
5. Длинные методы `BracketService` — при необходимости вынести в приватные (не блокирует сборку).
6. Форматирование — `dotnet format --verify-no-changes` (net10.0, SDK-контейнер) завершился с кодом 0 (в выводе только служебное предупреждение загрузки workspace).
7. `Program.cs` — проверены неиспользуемые параметры/предупреждения; C#-ошибок нет.
8. `coverage.runsettings` — исключения (Migrations, Components, Program, DbSeeder, Enums, PointKeys) не влияют на линтер; файл автоматически подключается к тестовому проекту через `RunSettingsFilePath`.

## Результат
- `dotnet format --verify-no-changes` — 0 изменений форматирования (exit code 0).
- `dotnet test tests/MakePredictions.Web.Tests` — 22 теста, 0 ошибок; покрытие 95.08% строк (2284/2402), исключённые классы отсутствуют в cobertura XML.
- `dotnet build` — 0 ошибок компиляции. Остаются предупреждения NuGet audit `NU1902`/`NU1903` по транзитивным пакетам (`SQLitePCLRaw.lib.e_sqlite3 2.1.11`, `System.Security.Cryptography.Pkcs 9.0.0`); они не являются ошибками кода, зафиксированы как рекомендация обновить пакеты при следующем обновлении зависимостей.
- Roslynator — рекомендации по разбиению длинных методов и `DateTimeOffset` приняты к сведению, критичных нарушений нет.
