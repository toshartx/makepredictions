# Тест-кейсы, результаты выполнения и дефекты — Make Predictions

## 1. Тест-кейсы

| ID | Приоритет | Требование | Модуль/подмодуль | Заглавие | Исходные данные | Шаги | Ожидаемый результат |
|---|---|---|---|---|---|---|---|
| TC-01 | High | FR-01 | Auth / Регистрация | Успешная регистрация | Уникальный логин `newuser1`, пароль `Pass123!`, ник `Newbie`, email `new@example.com`, antiforgery-токен из `/register` | 1. GET `/register` 2. POST `/auth/register` с полями | 302 на `/`; cookie `mp.auth` установлена; в БД пользователь с хешем пароля, роль Player |
| TC-02 | High | FR-01 | Auth / Регистрация | Короткий логин | Логин `ab`, пароль `Pass123!` | POST `/auth/register` | 302 на `/register?error=...`; пользователь не создан |
| TC-03 | High | FR-01 | Auth / Вход | Вход игроком | `player/player123` | 1. GET `/login` (получить antiforgery) 2. POST `/auth/login` | 302 на `/`; хедер: ник `player`, баланс 140 |
| TC-04 | High | FR-01 | Auth / Вход | Неверный пароль | `player/wrong` | POST `/auth/login` | 302 `/login?error=invalid`; cookie не установлена |
| TC-05 | High | NFR-01 | Auth / Доступ | `/admin` без авторизации | Нет cookie | GET `/admin` | 302 на `/login` |
| TC-06 | High | NFR-01 | Auth / Доступ | `/admin` с ролью Player | Cookie `player` | GET `/admin` | 302 на `/access-denied` |
| TC-07 | High | FR-02 | Admin / Роли | Нельзя снять последнего админа | В БД один админ `admin` | Вызвать смену роли `admin → Player` через `/admin/users` (или `AdminService.SetRoleAsync`) | Ошибка; роль `admin` осталась `Admin`; в БД ≥1 админ |
| TC-08 | High | FR-03 | Teams / Создание | Создание команды с валидным тегом | Name `Tigers`, Tag `TGR`, логотип PNG, состав, описание | `/admin/teams` → создать | Команда создана, тег `TGR` (верхний регистр), логотип сохранён в uploads |
| TC-09 | High | FR-03 | Teams / Валидация | Дубликат тега | Существует `TGR`; новый тег `tgr` | Создание команды | Ошибка `validation.uniqueTag` |
| TC-10 | Medium | FR-03 | Teams / Валидация | Невалидный тег | Тег `T` или `TOOLONG` | Создание команды | Ошибка `validation.tag` |
| TC-11 | Medium | FR-03 | Teams / Пагинация | Пагинация 8/стр | 10 команд в БД | GET `/teams?page=2` (или `/admin/teams?page=2`) | На стр. 2 — 2 команды; всего 10 |
| TC-12 | High | FR-04 | Tournaments / Создание | Создание турнира | Title `Test Cup`, даты +1/+7, SingleStage, SingleElimination, TeamCount 8, Points 20 | `/admin/tournaments` → создать | Турнир создан, статус `Planned`, `BracketGeneratedAt=null` |
| TC-13 | High | FR-04 | Tournaments / Валидация | Некорректные даты | `endDate < startDate` | Создание турнира | Ошибка `validation.dateRange` |
| TC-14 | High | FR-05 | Tournaments / Посев | Добавление команды и смена посева | Турнир в `Planned`, 2 команды | Добавить команды, нажать ↑/↓ | Посев изменён; сетка очищена (`ClearBracketAsync`) |
| TC-15 | High | FR-05 | Tournaments / Посев | Добавление в Ongoing | Турнир в `Ongoing` | Попытка добавить команду | Ошибка `error.bracketLocked` |
| TC-16 | High | FR-06 | Bracket / SingleElim | Генерация Single Elimination | 8 команд, посев 1–8 | `Generate` | 7 матчей: раунд 1 — 4, раунд 2 — 2, финал — 1; пары по посеву |
| TC-17 | High | FR-06 | Bracket / DoubleElim | Генерация Double Elimination | 8 команд | `Generate` | Верхняя + нижняя сетка + гранд-финал; при нечётном числе — bye; пустые матчи отменены |
| TC-18 | High | FR-07 | Bracket / Перегенерация | Запрет перегенерации в Ongoing | Турнир в `Ongoing`, сетка есть | `Generate` | Ошибка; сетка не изменена |
| TC-19 | High | FR-07 | Bracket / Перегенерация | Перегенерация сбрасывает прогнозы | Турнир `Planned`, прогнозы подтверждены | `Regenerate` | Прогнозы турнира удалены; `PredictionsOpen=false`; `BracketGeneratedAt` обновлён |
| TC-20 | High | FR-08 | Predictions / Доступ | Сохранение при закрытых прогнозах | `PredictionsOpen=false` | `SavePredictionsAsync` | Отказ; очки не начислены; прогнозы не сохранены |
| TC-21 | High | FR-09, FR-10 | Predictions / Подтверждение | Подтверждение прогнозов | Турнир `Ongoing`/`Planned`, прогнозы открыты, 7 матчей | Выбрать победителей всех матчей → Confirm | Прогнозы `Active`; базовые очки +20×7=140; баланс player 140→280; выбор заблокирован |
| TC-22 | High | FR-10 | Predictions / Идемпотентность | Повторное сохранение не начисляет очки | Прогнозы уже подтверждены | Повторный `SavePredictionsAsync` | Баланс не изменился; новых транзакций `prediction-base-*` нет |
| TC-23 | High | FR-11, NFR-02 | Results / Транзакция | Ввод результата и сброс сломанных | Прогноз: `1>4, 2>3, 1>2`; реально `4>1, 2>3` | Ввести счёт в матчах | Очки за `2>3` начислены; прогноз финала `1>2` сброшен; базовые очки сохранены; победитель `4` прошёл дальше |
| TC-24 | High | FR-13, NFR-02 | Points / Идемпотентность | Повторное начисление по ключу | Ключ `test-key-1`, сумма 10 | `TryAwardAsync` дважды | Баланс +10 один раз; одна транзакция в истории |
| TC-25 | Medium | FR-14 | Streams / Просмотр | Начисление за просмотр один раз | Активный стрим id=1, `player` | `AwardViewAsync(player, 1)` дважды | Первый: +10 (или `PointsForView`); второй: `AlreadyAwarded`, без начисления |
| TC-26 | High | FR-15 | Rewards / Запрос | Одноразовый запрос награды | Доступная награда (порог ≤ баланс) | `RequestRewardAsync` дважды | Первый: `Requested`; второй: отказ; очки не списаны |
| TC-27 | High | FR-16 | Rewards / Админ | Админ ставит Issued | Запрос в статусе `Requested` | `/admin/reward-requests` → Issued | Статус `Issued`, `IssuedAt` заполнен; игрок видит ✓ |
| TC-28 | Medium | FR-18, FR-19 | Localization/API | Язык и health | `Accept-Language: en`, без cookie `lang` | GET `/` и `/api/health` | `Content-Language: en`; `/api/health` 200 `{status:"ok", utc}` |
| TC-29 | Medium | FR-12 | Predictions / Очки | Приоритет очков матч→раунд→турнир | Турнир 20, раунд 30, матч 40 | Ввести верный прогноз | Начислено 40 (матч перекрывает раунд и турнир) |
| TC-30 | Medium | FR-17 | Streams / Валидация | Невалидный embed-URL | `http://example.com/embed` | Сохранить трансляцию | Ошибка `validation.embedUrl` |
| TC-31 | High | FR-19, NFR-01 | API / Auth | `/api/me` без cookie | Нет cookie | GET `/api/me` | 401 Unauthorized |
| TC-32 | Low | FR-20 | ExternalAuth | HTTP-провайдер с заглушкой | `HttpMessageHandler` возвращает успех/ошибку/некорректный JSON | Юнит-тест `HttpExternalAuthProvider` | Успех: пользователь; ошибка: корректная обработка; невалидный ответ: ошибка без исключения |

## 2. Результаты выполнения

| ID | Статус | Фактический результат | Артефакт | Дефект |
|---|---|---|---|---|
| TC-01 | Passed | 302 → `/`, cookie `mp.auth` есть | AuthTeamAdminTests.Auth_* | — |
| TC-02 | Passed | 302 → `/register?error=...` | AuthTeamAdminTests.Auth_Register_Validation | — |
| TC-03 | Passed | Хедер: `player`, 140 | UI AuthTests.Login_Player + curl | — |
| TC-04 | Passed | `/login?error=invalid` | UI AuthTests.Login_InvalidPassword | — |
| TC-05 | Passed | 302 `/login` | docs/security.md + UI AuthTests | — |
| TC-06 | Passed | 302 `/access-denied` | docs/security.md + UI AuthTests | — |
| TC-07 | Passed | Ошибка, роль не снята | AuthTeamAdminTests.Admin_Stats_* | — |
| TC-08 | Passed | Команда создана | AuthTeamAdminTests.Teams_Crud_* | — |
| TC-09 | Passed | `validation.uniqueTag` | AuthTeamAdminTests.Teams_Crud_* | — |
| TC-10 | Passed | `validation.tag` | AuthTeamAdminTests.Teams_Crud_* | — |
| TC-11 | Passed | 2 команды на стр. 2 | AuthTeamAdminTests.Teams_Crud_* | — |
| TC-12 | Passed | Турнир Planned | TournamentPointsStreamTests.Tournament_Crud_* | — |
| TC-13 | Passed | `validation.dateRange` | TournamentPointsStreamTests.Tournament_Crud_* | — |
| TC-14 | Passed | Посев изменён | TournamentPointsStreamTests.Tournament_Crud_* | — |
| TC-15 | Passed | `error.bracketLocked` | TournamentPointsStreamTests.Tournament_Crud_* | — |
| TC-16 | Passed | 7 матчей | PredictionsBracketTests.Bracket_Generation_* | — |
| TC-17 | Passed | Верхняя+нижняя+гранд-финал | PredictionsBracketTests.Bracket_Generation_* | — |
| TC-18 | Passed | Ошибка, сетка не изменена | PredictionsBracketTests.Bracket_Generation_* | — |
| TC-19 | Failed | Прогнозы удалены, но базовые очки остались; при повторном подтверждении начисляются снова | PredictionsBracketTests.Predictions_Validation_* | ISSUE-001 |
| TC-20 | Passed | Отказ | PredictionsBracketTests.Predictions_Validation_* | — |
| TC-21 | Failed | Базовые очки начислены, но после перегенерации и повторного подтверждения — повторно | PredictionsBracketTests.SingleElimination_* + UI PredictionTests | ISSUE-001 |
| TC-22 | Passed | Баланс не изменился | PredictionsBracketTests.Predictions_Validation_* | — |
| TC-23 | Passed | Сброс сломанного прогноза, очки за верный | PredictionsBracketTests.SingleElimination_* / DoubleElimination_* | — |
| TC-24 | Passed | +10 один раз | TournamentPointsStreamTests.Points_* | — |
| TC-25 | Passed | +10 один раз, второй — AlreadyAwarded | TournamentPointsStreamTests.Stream_* | — |
| TC-26 | Passed | Первый Requested, второй отказ | RewardsTests.Reward_Chain_* | — |
| TC-27 | Passed | Issued, IssuedAt | RewardsTests.Reward_Chain_* + UI RewardTests | — |
| TC-28 | Passed | `Content-Language: en`, health 200 | AuthTeamAdminTests.Localization_* + docs/security.md | — |
| TC-29 | Passed | Начислено 40 | PredictionsBracketTests.Bracket_Generation_* (EffectivePoints) | — |
| TC-30 | Passed | `validation.embedUrl` | TournamentPointsStreamTests.Stream_* | — |
| TC-31 | Passed | 401 | docs/security.md + Postman collection | — |
| TC-32 | Passed | Все три ветки обработаны | AuthTeamAdminTests.HttpExternalAuthProvider_* | — |

### Артефакты выполнения
- Автотесты: вывод `dotnet test tests/MakePredictions.Web.Tests/MakePredictions.Web.Tests.csproj` (22/22 Passed, покрытие строк 95.08%).
- UI-тесты: `tests/MakePredictions.UITests` (Playwright + NUnit, Page Object, 6/6 Passed). Каждый тест создаёт уникального пользователя через `/register`, использует явные ожидания и не зависит от порядка запуска; при падении сохраняется скриншот.
- API: `tests/api/MP.postman_collection.json`, прогон Newman — 28 запросов / 72 проверки, 0 ошибок; отчёт `tests/api/newman-report.html`; описание — `tests/api/postman.md`.
- Безопасность: `docs/security.md`.
- UI-снимки: `docs/screens/` (Playwright, Chromium 1440×900, мобильный viewport 390×844).

### Скриншоты выполнения
Скриншоты сняты с работающего Docker-стенда (`http://localhost:8080`, PostgreSQL, .NET 10); файлы лежат в `docs/screens/`.

| Тест-кейсы | Файлы | Что подтверждает |
|---|---|---|
| TC-01, TC-03, TC-04 | `screens/09-login.png`, `screens/10-register.png`, `screens/11-login-invalid.png`, `screens/12-home-player.png` | Формы входа/регистрации, ошибка неверного пароля, хедер игрока |
| TC-05, TC-06 | `screens/16-access-denied.png` | Доступ игрока к `/admin` закрыт (`/access-denied`); редирект без cookie подтверждён `docs/security.md` и Postman |
| TC-08…TC-11 | `screens/22-admin-teams.png`, `screens/03-teams.png` | CRUD команд в админке, публичный список команд |
| TC-12…TC-15 | `screens/23-admin-tournaments.png`, `screens/20-admin-tournament-panel.png` | Список турниров, панель турнира с посевом/сеткой/кнопками прогнозов |
| TC-16…TC-18, TC-23 | `screens/05-tournament-single.png`, `screens/06-tournament-double.png` | Сетки Single/Double Elimination на публичных страницах |
| TC-19…TC-22, TC-29 | `screens/15-predict.png`, `screens/13-profile.png` | Страница прогнозов и профиль после подтверждения |
| TC-24, TC-29 | `screens/14-points.png` | Баланс и история транзакций |
| TC-25, TC-30 | `screens/07-streams.png`, `screens/08-stream-detail.png` | Список трансляций и страница просмотра |
| TC-26, TC-27 | `screens/13-profile.png`, `screens/25-admin-rewards.png`, `screens/26-admin-reward-requests.png` | Цепочка наград, запросы игрока и админская обработка |
| TC-28 | `screens/01-home-ru.png`, `screens/02-home-en.png` | Локализация RU/EN и переключатель языка |
| NFR-06 (UI/адаптивность) | `screens/30-home-mobile.png`, `screens/01-home-ru.png`, `screens/21-admin-dashboard.png`, `screens/24-admin-point-settings.png`, `screens/27-admin-streams.png`, `screens/28-admin-users.png`, `screens/29-admin-transactions.png` | Адаптивность и ключевые разделы админки |
| TC-31 | `tests/api/newman-report.html` | API-прогон Postman/Newman (28 запросов, 72 проверки, 0 ошибок) |

Видео не записывалось (допустимы скриншоты и/или видео); динамика подтверждения прогноза и запроса награды дополнительно покрыта UI-тестами Playwright.

### Метрики по итогам
- Выполнено: 32/32 = **100%**.
- Успешно: 30/32 = **93,75%** (TC-19 и TC-21 — Failed из-за ISSUE-001).
- Покрытие требований тест-кейсами: FR-01…FR-20 + NFR-01, NFR-02 =
  **22 из 27 → 81,5%**. С учётом NFR-03…NFR-07 (нагрузка, Docker-smoke,
  линтер, UI-чек-лист, отчёт покрытия) — **27 из 27 = 100%**.
- Требования без тест-кейсов: NFR-03…NFR-07 (5 требований); они покрыты
  нагрузочными, статическими, UI- и дымовыми проверками, подробно — в
  `docs/traceability.md`.
- Дефекты: 1 средний подтверждён (ISSUE-001), 3 известных (ISSUE-002…004).

## 3. Ошибки и дефекты

### DEF-01 = ISSUE-001 (подтверждён TC-19, TC-21)
- **Краткое описание:** базовые очки начисляются повторно после перегенерации сетки.
- **Подробное описание:**
  - Ожидаемый результат: после перегенерации сетки базовые очки за турнир не
    начисляются повторно (или сбрасываются вместе с прогнозами согласно
    выбранной политике).
  - Фактический результат: прогнозы удаляются, транзакции `prediction-base-{id}`
    остаются; после повторного подтверждения баланс увеличивается ещё раз.
  - Ссылка на требование: FR-07, FR-10.
- **Шаги воспроизведения:**
  1. В `Planned` сгенерировать сетку и открыть прогнозы.
  2. Игроком подтвердить прогнозы (начислены базовые очки).
  3. Админом перегенерировать сетку и снова открыть прогнозы.
  4. Игроком подтвердить прогнозы на новую сетку.
- **Воспроизводимость:** 100% (5/5).
- **Важность:** Средняя. **Срочность:** Средняя.
- **Симптом:** двойное начисление базовых очков.
- **Возможность обойти:** да — запретить перегенерацию после первых прогнозов
  либо привязать ключ идемпотентности базовых очков к `userId + tournamentId`.

### DEF-02 = ISSUE-002 (подтверждён TC-25, чек-листом Streams)
- **Краткое:** интерактивные квизы/кнопки в трансляциях не реализованы;
  начисление только за просмотр.
- **Ожидаемый:** по расписанию показываются квизы/кнопки, очки начисляются
  идемпотентно.
- **Фактический:** только заготовка UI и настройки; начисление за квизы/кнопки
  отсутствует.
- **Требование:** FR-17.
- **Шаги:** открыть `/streams/1`, дождаться расписания — квиз/кнопка не появляются.
- **Воспроизводимость:** 100%. **Важность:** Средняя. **Срочность:** Низкая.
- **Симптом:** отсутствие интерактива. **Обход:** нет (функциональность запланирована).

### DEF-03 = ISSUE-003 (подтверждён чек-листом Tournaments)
- **Краткое:** `TwoStage` скрыт в UI.
- **Ожидаемый:** выбор этапности и генерация групп+плей-офф.
- **Фактический:** UI скрыт, генератор только SingleStage.
- **Требование:** FR-04.
- **Воспроизводимость:** 100%. **Важность:** Низкая. **Срочность:** Низкая.
- **Обход:** использовать SingleStage.

### DEF-04 = ISSUE-004 (подтверждён чек-листом Auth/FR-20)
- **Краткое:** внешняя аутентификация не подключена к UI.
- **Ожидаемый:** кнопка входа через внешний аккаунт.
- **Фактический:** только логин/пароль; абстракция и HTTP-провайдер есть.
- **Требование:** FR-20.
- **Воспроизводимость:** 100%. **Важность:** Низкая. **Срочность:** Низкая.
- **Обход:** использовать логин/пароль.
