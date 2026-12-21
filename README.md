# Make Predictions — турниры, прогнозы, очки и награды

Полноценное full-stack веб-приложение для прогнозов на киберспортивные турниры:
сетки Single/Double Elimination, прогнозы победителей матчей, очки за активность,
цепочка наград, трансляции с embed-плеером, админ-панель и локализация **RU / EN**.

**Стек:** ASP.NET Core 10 (Blazor Web App, Interactive Server + minimal API), EF Core 10,
SQLite (разработка) / PostgreSQL (продакшен), Docker Compose, тёмная адаптивная тема.

**Целевые пользователи:**
- **Гость** — просмотр публичных страниц (турниры, команды, сетки, трансляции), регистрация и вход.
- **Игрок (Player)** — прогнозы на матчи, очки, история транзакций, «Путь славы» (награды), просмотр трансляций.
- **Администратор (Admin)** — управление командами, турнирами, сетками, результатами, очками, наградами, трансляциями и ролями; может также делать прогнозы.

Подробные материалы: [гид по проекту](docs/guide.md), [спецификация требований](docs/requirements.md), [реестр дефектов](ISSUES.md).

## Архитектура

```mermaid
flowchart TB
    subgraph Client["Браузер"]
        UI["Blazor Web App<br/>Interactive Server (RU/EN)"]
    end

    subgraph App["ASP.NET Core 10 — MakePredictions.Web"]
        Pages["Components/Pages + Shared<br/>публичные, игровые и админ-страницы"]
        Endpoints["Minimal API и form endpoints<br/>/auth/*, /culture/set, /api/*"]
        Services["Доменные сервисы<br/>Auth, Team, Tournament, Bracket,<br/>Prediction, Points, Reward, Stream, Admin"]
        Infra["LanguageMiddleware, Localization,<br/>IFileStorage (LocalFileStorage)"]
    end

    subgraph Data["Хранилища и внешние точки"]
        DB[("SQLite (dev) /<br/>PostgreSQL (prod)")]
        FS[("Файловая система<br/>uploads volume")]
        Ext["IExternalAuthProvider<br/>(внешняя аутентификация)"]
        Stream["Embed-плеер трансляции<br/>(внешний URL)"]
    end

    UI <-->|"HTTP + WebSocket (SignalR circuit)"| Pages
    UI -->|"POST/GET"| Endpoints
    Pages --> Services
    Endpoints --> Services
    Pages --> Infra
    Endpoints --> Infra
    Services -->|"EF Core DbContext (transient)"| DB
    Pages -->|"загрузка логотипов/наград"| FS
    Services --> Ext
    Pages --> Stream
    Infra -->|"/uploads → PhysicalFileProvider"| FS
```

**Архитектурный стиль:** монолитное веб-приложение с чётким разделением на слои представления
(Blazor-компоненты), доменных сервисов и доступа к данным (EF Core). Сервисы регистрируются как
scoped и получают собственный transient `AppDbContext`, что исключает гонки при одновременном
рендере layout и страницы. Аутентификация — cookie `mp.auth`; формы входа/регистрации —
минимальные POST-эндпоинты с antiforgery.

### Модули и ответственность

| Модуль / файл | Ответственность |
|---|---|
| `Program.cs` | Конфигурация DI, аутентификация/авторизация, middleware, API/form-эндпоинты, миграции и сид |
| `Components/Pages/Home.razor`, `TournamentsPage.razor`, `TournamentDetail.razor` | Главная, список турниров, публичная страница турнира с сеткой |
| `Components/Pages/PredictPage.razor` | Доска прогнозов игрока: выбор победителей, проекция пар, подтверждение |
| `Components/Pages/Profile.razor`, `PointsPage.razor` | Профиль, «Путь славы» (цепочка наград), история очков |
| `Components/Pages/StreamsPage.razor`, `StreamDetail.razor` | Список трансляций, embed-плеер, сайдбар активностей, начисление за просмотр |
| `Components/Pages/TeamsPage.razor`, `TeamDetail.razor` | Публичный каталог команд (пагинация 8/стр) и страница команды |
| `Components/Pages/Admin/*` | Админ-дашборд, команды, турниры и панель турнира, очки, награды, запросы, стримы, пользователи, транзакции |
| `Components/Shared/BracketView.razor`, `AdminBracketEditor.razor`, `AdminMatchCard.razor` | Отображение сетки и ввод результатов/расписания/очков матчей |
| `Services/AuthServices.cs` | Регистрация/вход, `UserState` (кэш пользователя circuit), `IExternalAuthProvider` |
| `Services/TeamService.cs` | CRUD команд, валидация тегов, пагинация, логотипы |
| `Services/TournamentService.cs` | CRUD турниров, посев команд, статусы, настройки очков, открытие/закрытие прогнозов |
| `Services/BracketService.cs` | Генерация Single/Double Elimination, ввод результатов, продвижение, начисления, сброс прогнозов |
| `Services/BracketProjection.cs` | Проекция будущих участников матчей по прогнозам/результатам |
| `Services/PredictionService.cs` | Сохранение/подтверждение прогнозов, базовые очки, сброс сломанных прогнозов |
| `Services/PointsService.cs` | Идемпотентные начисления, настройки очков, история транзакций |
| `Services/RewardService.cs` | Цепочка наград, однократные запросы, статусы и обработка админом |
| `Services/StreamService.cs` | CRUD трансляций, идемпотентное начисление за просмотр |
| `Services/AdminService.cs` | Статистика дашборда, поиск пользователей, управление ролями |
| `Services/Localization.cs`, `LanguageMiddleware.cs` | Словарь RU/EN, выбор культуры по cookie/браузеру |
| `Services/Storage.cs` | Абстракция `IFileStorage` и локальное сохранение загрузок |
| `Data/AppDbContext.cs`, `Entities.cs`, `Enums.cs` | EF-модель, связи, каскады, перечисления |
| `Data/DbSeeder.cs` | Идемпотентные демо-данные (пользователи, команды, награды, турниры, стрим) |
| `wwwroot/` | Тёмная тема CSS, JS-хелперы, изображения, uploads |
| `tests/MakePredictions.Web.Tests` | xUnit-тесты сервисов, БД-интеграции, сценариев жизненного цикла и HTTP-провайдера |

### Точки интеграции

- **База данных:** EF Core 10; SQLite (dev) / PostgreSQL 16 (prod/Docker), миграции в `Data/Migrations`, автоматическое применение при старте (`Database:AutoMigrate`).
- **Файловая система:** загрузка логотипов команд и изображений наград через `IFileStorage` в `Storage:UploadsPath` (в Docker — volume `/data/uploads`), публичная раздача `/uploads/...`.
- **Внешние сервисы:** `IExternalAuthProvider` (абстракция внешней аутентификации; dev-заглушка, HTTP-реализация тестируется), внешние embed-URL трансляций (YouTube и др.).
- **HTTP-клиенты:** `HttpClient`/`IHttpClientFactory` для внешнего auth-провайдера (покрывается тестами с заглушкой `HttpMessageHandler`).
- **Аутентификация/сессии:** cookie `mp.auth`, antiforgery cookie, Data Protection keys (volume `dataprotection` в Docker).

---

## Быстрый старт через Docker Compose (PostgreSQL)

Требуются Docker и Docker Compose.

```bash
docker compose up --build -d
# приложение: http://localhost:8080
docker compose logs -f web
```

Compose поднимает:

* `db` — PostgreSQL 16 (volume `postgres_data`);
* `web` — приложение на порту `8080`, автоматически применяет миграции и сидирует демо-данные;
* volume `uploads` — загруженные логотипы команд и картинки наград, раздаются по `/uploads`;
* volume `dataprotection` — ключи ASP.NET Core Data Protection, чтобы сессии входа переживали перезапуск контейнера.

Остановить / удалить данные:

```bash
docker compose down        # остановить, сохранить данные
docker compose down -v     # остановить и удалить БД и загрузки
```

Демо-аккаунты (создаются сидером):

| Логин    | Пароль      | Роль   |
|----------|-------------|--------|
| `admin`  | `admin123`  | Admin  |
| `player` | `player123` | Player |

> Сидер можно отключить переменной `Seed__Enabled=false`, авто-миграции — `Database__AutoMigrate=false`.

---

## Локальный запуск (SQLite, без Docker)

Нужен .NET SDK 9.

```bash
cd src/MakePredictions.Web
dotnet restore
dotnet run
# http://localhost:5080
```

По умолчанию используется SQLite-файл `predictions.dev.db` (в `Development`) или
`predictions.db` (в `Production`). При старте приложение само применяет миграции
(`Database:AutoMigrate=true`) и заполняет демо-данные (`Seed:Enabled=true`).

Сборка без запуска:

```bash
dotnet build src/MakePredictions.Web/MakePredictions.Web.csproj
dotnet publish src/MakePredictions.Web/MakePredictions.Web.csproj -c Release -o ./publish
```

---

## Миграции EF Core

Миграции лежат в `src/MakePredictions.Web/Data/Migrations` и сгенерированы под
продакшен-провайдер PostgreSQL; они же применяются к SQLite в dev-режиме.

Установка инструмента (версия должна совпадать с major-версией EF Core):

```bash
dotnet tool install --global dotnet-ef --version 10.0.0
export PATH="$PATH:$HOME/.dotnet/tools"
```

Создать новую миграцию (генерируйте с провайдером PostgreSQL):

```bash
cd src/MakePredictions.Web
Database__Provider=Postgres \
ConnectionStrings__Default="Host=localhost;Database=predictions;Username=predictions;Password=predictions" \
dotnet ef migrations add <MigrationName> --output-dir Data/Migrations
```

Применить миграции вручную (без запуска приложения):

```bash
cd src/MakePredictions.Web
dotnet ef database update
# для PostgreSQL:
Database__Provider=Postgres \
ConnectionStrings__Default="Host=localhost;Port=5432;Database=predictions;Username=predictions;Password=predictions" \
dotnet ef database update
```

Через Docker SDK-контейнер (если .NET SDK не установлен на хосте):

```bash
docker run --rm -v "$PWD":/src -w /src/src/MakePredictions.Web mcr.microsoft.com/dotnet/sdk:10.0 \
  bash -c 'dotnet tool install --tool-path /tools dotnet-ef --version 10.0.0 && \
           PATH=$PATH:/tools dotnet-ef database update'
```

Удалить последнюю миграцию:

```bash
dotnet ef migrations remove
```

---

## Сидирование

Выполняется автоматически при старте, если `Seed:Enabled=true` (по умолчанию).
Сидер идемпотентен: создаёт данные только если соответствующих записей ещё нет.

Создаётся:

* настройки очков (базовый прогноз 20, просмотр трансляции 10, квиз, кнопка);
* пользователи `admin/admin123` (Admin) и `player/player123` (Player);
* 8 команд с SVG-логотипами и составами;
* 4 награды цепочки (50 / 120 / 250 / 500 очков);
* 2 турнира в статусе `Planned`: **Steel Cup 2026** (Single Elimination) и
  **Iron League: Double Elimination** (Double Elimination);
* трансляция с YouTube embed-плеером;
* игроку `player` начислен стартовый бонус 100 очков и два базовых прогноза (итоговый баланс 140).

Ручной запуск только сидирования/миграций из кода не требуется — управляйте переменными окружения:

```bash
Seed__Enabled=false
Database__AutoMigrate=false
```

---

## Конфигурация

Настройки читаются из `appsettings.json`, `appsettings.Development.json` и переменных окружения
(двойное подчёркивание — разделитель секций).

| Переменная | По умолчанию | Описание |
|---|---|---|
| `Database__Provider` | `Sqlite` | `Sqlite` или `Postgres` |
| `ConnectionStrings__Default` | `Data Source=predictions.db` | Строка подключения |
| `Database__AutoMigrate` | `true` | Применять миграции при старте |
| `Seed__Enabled` | `true` | Заполнять демо-данные |
| `Storage__UploadsPath` | `wwwroot/uploads` | Каталог загруженных изображений (в Docker `/data/uploads`) |
| `ASPNETCORE_URLS` | — | Адрес прослушивания (в Docker `http://+:8080`) |

Загруженные файлы сохраняются в `Storage:UploadsPath`, публичный URL — `/uploads/...`,
раздача настроена через `PhysicalFileProvider` (работает и в Production, и в Docker volume).
Абстракция хранилища — `IFileStorage` (`Services/Storage.cs`), легко заменить на S3/CDN.

---

## Arch Linux: установка окружения

```bash
sudo pacman -Syu
# .NET SDK 9 (или мета-пакет dotnet-sdk с актуальной версией)
sudo pacman -S dotnet-sdk-9.0
# Docker и Compose
sudo pacman -S docker docker-compose docker-buildx
sudo systemctl enable --now docker
sudo usermod -aG docker "$USER"
newgrp docker   # или перелогиниться
```

Проверка:

```bash
dotnet --info
docker --version
docker compose version
```

Локальный запуск на Arch Linux:

```bash
git clone <repo-url> predictions_txr
cd predictions_txr/src/MakePredictions.Web
dotnet restore
dotnet run
# открыть http://localhost:5080
```

Если `dotnet-sdk-10.0` отсутствует в вашем зеркале, установите `dotnet-sdk`
(нужен SDK 10 с target pack `net10.0`).

Запуск через Docker Compose на Arch Linux — аналогично разделу выше:

```bash
cd predictions_txr
docker compose up --build -d
# http://localhost:8080
```

---

## Возможности

### Публичные страницы
* `/` — главная: «рваная» шапка, прогресс наград, карточки дней турнира, команды, трансляция.
* `/tournaments`, `/tournaments/{id}` — список турниров со статусами и полная сетка
  (верхняя/нижняя сетка, гранд-финал), счёт, посев, ссылки на команды.
* `/teams`, `/teams/{id}` — команды с пагинацией, логотипами, составом, описанием и историей матчей.
* `/streams`, `/streams/{id}` — embed-плеер и правая сайд-панель (заготовка квизов/кнопок,
  настраиваемое расписание 3–5 квизов, 1–3 кнопки на 2–3 часа, таймер ~60 сек).
* Автоопределение языка по браузеру (`Accept-Language`) и переключатель RU/EN в хедере.

### Игрок
* Регистрация/вход по логину и паролю (пароли — `PasswordHasher`, хеши).
* Прогнозы только на победителя, на все матчи, включая нижнюю сетку Double Elimination.
* Экран прогнозов `/tournaments/{id}/predict`: карточки матчей, подсветка выбора,
  кнопка «Подтвердить», базовая награда за каждый подтверждённый прогноз.
* До подтверждения выбор можно менять; после подтверждения прогноз фиксируется;
  матч закрывается ровно в момент старта (`ScheduledAt`).
* Приём прогнозов управляется администратором: при закрытых прогнозах страница
  `/tournaments/{id}/predict` заблокирована, сохранение отклоняется и на сервере.
  Перегенерация сетки сбрасывает прогнозы турнира и закрывает приём до повторного открытия.
* После ввода результата админом «сломанные» прогнозы на будущие матчи сбрасываются
  каскадно (например, прогноз финала `1 vs 2` при реальном выходе `4 vs 2`), базовые очки сохраняются.
* `/profile` — профиль, никнейм, прогресс-бар и цепочка наград со статусами
  Locked 🔒 / Available ★ / Requested / Issued ✓, одноразовый запрос награды.
* `/points` — баланс и история транзакций.
* Посещение активной трансляции один раз начисляет очки (идемпотентно по `userId + streamId`).

### Админ (`/admin`)
* `/admin/teams` — CRUD команд, пагинация 8/стр, тег 2–4 символа (уникальный),
  загрузка логотипа (PNG/JPG/WebP до 2 МБ), состав, описание; регион не используется.
* `/admin/tournaments` — создание турнира (название, даты, этапность, формат, число команд,
  очки за верный прогноз), `TwoStage` заложен в модели (UI помечен TODO).
  Панель турнира: заполнение командами с поиском, изменение посева кнопками ↑/↓,
  генерация сетки, смена статусов `Planned → Ongoing → Finished`, кнопка «Открыть/Закрыть прогнозы».
  Перегенерация сетки запрещена в `Ongoing`/`Finished`; она сбрасывает прогнозы и закрывает приём.
  Ввод счёта прямо внутри сетки (ввод результата + проведение победителя + начисление
  очков за верный прогноз + сброс сломанных прогнозов — в одной транзакции).
  Настройка очков за верный прогноз: на турнир, раунд и отдельный матч; расписание матчей.
* `/admin/rewards` — цепочка наград (картинка, название, количество за запрос,
  строго возрастающий порог очков); очки за награды не списываются.
* `/admin/reward-requests` — запросы наград (игрок, ID, награда, количество, дата, статус),
  ручная установка `Issued` / `Rejected`.
* `/admin/point-settings` — базовые очки за прогноз (20), за трансляцию, квиз, кнопку.
* `/admin/transactions` — история всех транзакций очков.
* `/admin/streams` — CRUD трансляций и расписания активностей.
* `/admin/users` — управление администраторами (назначение/снятие роли `Admin`,
  защита от снятия последнего администратора).
* Администратор также может делать прогнозы как игрок.

### API (чтение)
* `GET /api/health`
* `GET /api/teams`
* `GET /api/tournaments`
* `GET /api/tournaments/{id}/bracket`
* `GET /api/me` (требуется вход)

---

## Тестирование и покрытие

Проект тестов: `tests/MakePredictions.Web.Tests` (xUnit, SQLite in-memory для интеграционных
тестов, Moq для изоляции JS-зависимостей, заглушка `HttpMessageHandler` для HTTP-провайдера).

```bash
# все тесты (юнит, интеграционные с БД, сценарные переходы)
dotnet test tests/MakePredictions.Web.Tests/MakePredictions.Web.Tests.csproj

# запуск с отчётом покрытия coverlet (настройки исключений подхватываются автоматически)
dotnet test tests/MakePredictions.Web.Tests/MakePredictions.Web.Tests.csproj \
  --collect:"XPlat Code Coverage" --results-directory ./coverage
```

Без локального .NET SDK те же команды можно выполнить в контейнере:

```bash
docker run --rm -v "$PWD":/src -v mp_nuget:/root/.nuget/packages -w /src \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  dotnet test tests/MakePredictions.Web.Tests/MakePredictions.Web.Tests.csproj \
  --collect:"XPlat Code Coverage" --results-directory /src/coverage
```

Результат: **22 теста, 0 ошибок; покрытие строк 95.08%** (исключены миграции,
`Program`/`DbSeeder` — конфигурация и сидирование, сгенерированный Razor-код
компонентов `Components`, а также перечисления и ключи `Enums`/`PointKeys`).
Покрываются доменные сервисы, EF-модель, локализация, хранилище, HTTP-провайдер
и сценарные переходы статусов турнира/сетки/прогнозов. Файл исключений —
`coverage.runsettings`; он автоматически подключается к тестовому проекту через
`RunSettingsFilePath`, поэтому учитывается и без флага `--settings`.
Дополнительные материалы ЛР 3–5: `docs/test-plan.md`, `docs/checklist.md`,
`docs/test-cases.md`, `docs/ui-checklist.md`, `docs/security.md`,
`docs/load-plan.md`, `docs/load-results.md`, `docs/linter.md`, `docs/traceability.md`,
`docs/screens/` (скриншоты), `tests/MakePredictions.UITests` (6 UI-тестов Playwright,
0 ошибок), `tests/api` (Postman-коллекция, 28 запросов / 72 проверки, 0 ошибок;
отчёт `tests/api/newman-report.html`), `tests/load` (Locust, 5 прогонов, 0 ошибок).

---

## Структура проекта

```
.
├── Dockerfile
├── docker-compose.yml
├── README.md
├── ISSUES.md                      # реестр дефектов и расхождений
├── coverage.runsettings           # настройки coverlet, подключаются через RunSettingsFilePath
├── docs/requirements.md           # спецификация требований и верификация
├── docs/guide.md                  # руководство пользователя и администратора
├── docs/screens/                  # скриншоты UI (ЛР 3–4)
├── tests/MakePredictions.Web.Tests # xUnit: юнит, интеграционные, сценарные тесты
├── tests/MakePredictions.UITests  # Playwright + NUnit, Page Object
├── tests/api                      # Postman-коллекция и отчёт Newman
├── tests/load                     # Locust-сценарий, результаты и график
└── src/MakePredictions.Web
    ├── Program.cs                 # DI, auth, middleware, endpoints, migrate+seed
    ├── Data/
    │   ├── Entities.cs, Enums.cs, AppDbContext.cs, PointKeys.cs, DbSeeder.cs
    │   └── Migrations/            # EF Core миграции
    ├── Services/
    │   ├── AuthServices.cs        # UserState, AuthService, IExternalAuthProvider
    │   ├── BracketService.cs      # генерация сеток, результаты, начисление, сброс
    │   ├── BracketProjection.cs   # проекция будущих пар по прогнозам
    │   ├── PredictionService.cs   # сохранение прогнозов, базовые очки, сброс
    │   ├── PointsService.cs       # идемпотентные начисления, история
    │   ├── RewardService.cs       # цепочка наград и запросы
    │   ├── StreamService.cs       # трансляции и просмотры
    │   ├── TeamService.cs, TournamentService.cs, AdminService.cs
    │   ├── Storage.cs             # IFileStorage + локальное хранилище
    │   ├── Localization.cs        # словарь RU/EN + LanguageService
    │   └── LanguageMiddleware.cs
    ├── Components/
    │   ├── App.razor, Routes.razor, Layout/MainLayout.razor
    │   ├── Shared/                # BracketView, AdminBracketEditor, AdminMatchCard и др.
    │   └── Pages/                 # публичные и админ-страницы
    └── wwwroot/
        ├── css/site.css           # тёмная тема, адаптив
        ├── js/app.js              # cookie-хелперы, определение языка, confirm
        ├── images/                # favicon, логотипы команд, картинки наград, фон
        └── uploads/               # локальные загрузки в dev (в Docker — volume)
```

---

## Ручной чек-лист

1. Главная открывается, язык определяется по браузеру, переключатель RU/EN работает.
2. Вход `player/player123`: хедер показывает никнейм и баланс 140.
3. Войти `admin/admin123` → `/admin/tournaments/1` → «Открыть прогнозы».
   Затем игроком открыть Steel Cup 2026 → «Делать прогнозы»: выбрать победителей, подтвердить —
   баланс увеличился на 20 за каждый матч, прогнозы заблокированы (🔒).
4. Войти `admin/admin123` → `/admin/tournaments/1` → «Начать» → вкладка «Сетка» →
   ввести счёт в матче 1-го раунда (например, андердог выигрывает).
   Прогноз игрока на матч получает статус неверного (базовые очки остались),
   прогноз на следующий матч с несовпавшими участниками сбрасывается,
   матч открывается для нового прогноза.
5. Ввести верный результат для другого матча — игроку начисляются очки за верный прогноз.
6. `/admin/rewards`: попытка создать награду с порогом меньше предыдущего отклоняется.
7. Игрок в `/profile` запрашивает доступную награду; повторный запрос невозможен.
   Админ в `/admin/reward-requests` ставит `Issued`.
8. Игрок заходит на `/streams/1` — начисляются очки; повторный заход очков не даёт.
9. `/admin/teams`: пагинация 8/стр, создание/редактирование с загрузкой логотипа;
   загруженный логотип отображается в списке и на публичной странице.
10. `/admin/users`: назначение второго администратора и снятие роли (нельзя снять последнего).
