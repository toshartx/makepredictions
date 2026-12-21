# ЛР 5. Матрица трассируемости — Make Predictions

## 1. Правила построения

- **Требования:** 27 (FR-01…FR-20, NFR-01…NFR-07) из `docs/requirements.md`.
- **Тест-кейсы:** 32 (TC-01…TC-32) из `docs/test-cases.md`.
- **Виды подтверждения:** xUnit-тесты (`tests/MakePredictions.Web.Tests`), Playwright UI
  (`tests/MakePredictions.UITests`), Postman/Newman (`tests/api`), Locust (`tests/load`),
  скриншоты (`docs/screens/`), UI-чек-лист и линтер.
- **Обозначения в матрице «требование × тест-кейс»:**
  - `●` — требование указано в тест-кейсе как основное/дополнительное;
  - `○` — требование дополнительно проверяется сценарием тест-кейса, но не является его целью;
  - `—` — тест-кейс не покрывает требование.
- Требование считается покрытым тест-кейсами, если в строке есть хотя бы один `●`/`○`.
- Требование считается покрытым по итогам всех работ, если оно подтверждено тест-кейсом
  либо другим видом проверки (нагрузка, линтер, Docker-smoke, UI-чек-лист, отчёт покрытия).

## 2. Матрица «требование × тест-кейс»

| Требование | TC-01 | TC-02 | TC-03 | TC-04 | TC-05 | TC-06 | TC-07 | TC-08 | TC-09 | TC-10 | TC-11 | TC-12 | TC-13 | TC-14 | TC-15 | TC-16 | TC-17 | TC-18 | TC-19 | TC-20 | TC-21 | TC-22 | TC-23 | TC-24 | TC-25 | TC-26 | TC-27 | TC-28 | TC-29 | TC-30 | TC-31 | TC-32 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| FR-01 | ● | ● | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-02 | — | — | — | — | — | — | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-03 | — | — | — | — | — | — | — | ● | ● | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-04 | — | — | — | — | — | — | — | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-05 | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-06 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-07 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-08 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — | — | — | — | — | — | — | — |
| FR-09 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — | — | — | — | — | — | — |
| FR-10 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — | — | — |
| FR-11 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — | — | — | — | — |
| FR-12 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — |
| FR-13 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — | — | — | — |
| FR-14 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — | — | — |
| FR-15 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — | — |
| FR-16 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — | — |
| FR-17 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — |
| FR-18 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | — | — |
| FR-19 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | — | — | ● | — |
| FR-20 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● |
| NFR-01 | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ○ | — |
| NFR-02 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | ● | ● | — | — | — | — | — | — | — | — |
| NFR-03 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| NFR-04 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| NFR-05 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| NFR-06 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| NFR-07 | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |

### 2.1. Сводка покрытия требований

| Показатель | Значение |
|---|---:|
| Всего требований | 27 |
| Покрыто тест-кейсами (`●`/`○`) | **22/27 = 81,5%** |
| В том числе FR | 20/20 = 100% |
| В том числе NFR | 2/7 = 28,6% (NFR-01, NFR-02) |
| Требования без тест-кейсов | NFR-03, NFR-04, NFR-05, NFR-06, NFR-07 |
| Покрыто другими проверками | 5/5 = 100% (см. раздел 4) |
| Покрыто всеми видами проверок | **27/27 = 100%** |
| Требования без какой-либо проверки | 0 |

> Формальное покрытие именно тест-кейсами — 81,5%: все функциональные требования и
> два NFR покрыты TC-01…TC-32. Остальные пять NFR — нефункциональные (нагрузка,
> развёртывание, сопровождаемость, UI, покрытие кода), поэтому подтверждаются
> профильными инструментами и артефактами, а не ручными тест-кейсами.

## 3. Матрица «тест-кейс → требование → чем покрыт»

| Тест-кейс | Требование | Уровень | Автоматизация / артефакт | Результат | Дефект |
|---|---|---|---|---|---|
| TC-01 | FR-01 | unit, API | `AuthTeamAdminTests.Auth_Register_Login_And_UpdateNickname_Work`; Postman `POST /auth/register` | Passed | — |
| TC-02 | FR-01 | unit | `AuthTeamAdminTests.Auth_Register_Validation_ReturnsErrorKey`, `Auth_Register_DuplicateUsername_IsRejected` | Passed | — |
| TC-03 | FR-01 | unit, UI, API | `Auth_Register_Login_And_UpdateNickname_Work`; UI `AuthTests.Login_Player_ShowsNicknameAndBalance`; Postman login/`api/me` | Passed | — |
| TC-04 | FR-01 | UI, API | UI `AuthTests.Login_InvalidPassword_ShowsError`; Postman «неверный пароль» | Passed | — |
| TC-05 | NFR-01 | UI, API | UI `AuthTests.AdminPage_WithoutAuth_RedirectsToLogin`; Postman `GET /admin`; `docs/security.md` | Passed | — |
| TC-06 | NFR-01 | UI, API | UI `AuthTests.AdminPage_AsPlayer_RedirectsToAccessDenied`; Postman `GET /admin` (Player); `docs/security.md` | Passed | — |
| TC-07 | FR-02 | unit | `AuthTeamAdminTests.Admin_Stats_Search_And_LastAdminProtection` | Passed | — |
| TC-08 | FR-03 | unit, файлы, UI-скриншоты | `AuthTeamAdminTests.Teams_Crud_Validation_Search_Page_And_Delete`; `LocalFileStorage_Saves_Validates_And_Deletes`; `docs/screens/22-admin-teams.png`, `03-teams.png` | Passed | — |
| TC-09 | FR-03 | unit | `AuthTeamAdminTests.Teams_Crud_Validation_Search_Page_And_Delete` | Passed | — |
| TC-10 | FR-03 | unit | `AuthTeamAdminTests.Teams_Crud_Validation_Search_Page_And_Delete` | Passed | — |
| TC-11 | FR-03 | unit | `AuthTeamAdminTests.Teams_Crud_Validation_Search_Page_And_Delete` (пагинация 8/стр.) | Passed | — |
| TC-12 | FR-04 | unit | `TournamentPointsStreamTests.Tournament_Crud_Seeding_Status_Points_And_Schedule` | Passed | — |
| TC-13 | FR-04 | unit | `TournamentPointsStreamTests.Tournament_Crud_Seeding_Status_Points_And_Schedule` | Passed | — |
| TC-14 | FR-05 | unit | `TournamentPointsStreamTests.Tournament_Crud_Seeding_Status_Points_And_Schedule` | Passed | — |
| TC-15 | FR-05 | unit | `TournamentPointsStreamTests.Tournament_Crud_Seeding_Status_Points_And_Schedule` | Passed | — |
| TC-16 | FR-06 | unit | `PredictionsBracketTests.Bracket_Generation_Single_Double_Byes_And_Locks` | Passed | — |
| TC-17 | FR-06 | unit | `PredictionsBracketTests.Bracket_Generation_Single_Double_Byes_And_Locks`; `DoubleElimination_Result_Propagates_To_Lower_And_GrandFinal` | Passed | — |
| TC-18 | FR-07 | unit | `PredictionsBracketTests.Bracket_Generation_Single_Double_Byes_And_Locks` | Passed | — |
| TC-19 | FR-07 | unit | `PredictionsBracketTests.Predictions_Validation_Save_Idempotency_And_ClosedAccess`; `Bracket_Generation_Single_Double_Byes_And_Locks` | **Failed** | ISSUE-001 |
| TC-20 | FR-08 | unit | `PredictionsBracketTests.Predictions_Validation_Save_Idempotency_And_ClosedAccess` | Passed | — |
| TC-21 | FR-09, FR-10 | unit, UI | `PredictionsBracketTests.SingleElimination_Result_Scores_Resets_Downstream_And_Repredicts`; UI `PredictionTests.ConfirmPredictions_AwardsBasePoints` | **Failed** | ISSUE-001 |
| TC-22 | FR-10 | unit | `PredictionsBracketTests.Predictions_Validation_Save_Idempotency_And_ClosedAccess` | Passed | — |
| TC-23 | FR-11, NFR-02 | unit | `PredictionsBracketTests.SingleElimination_Result_Scores_Resets_Downstream_And_Repredicts`; `DoubleElimination_Result_Propagates_To_Lower_And_GrandFinal` | Passed | — |
| TC-24 | FR-13, NFR-02 | unit | `TournamentPointsStreamTests.Points_Settings_Award_Idempotency_And_History` | Passed | — |
| TC-25 | FR-14 | unit | `TournamentPointsStreamTests.Stream_Crud_Views_Are_Idempotent` | Passed | — |
| TC-26 | FR-15 | unit, UI | `RewardsTests.Reward_Chain_Validation_Crud_And_Delete`; UI `RewardTests.RequestAvailableReward_OnceOnly` | Passed | — |
| TC-27 | FR-16 | unit, UI (частично) | `RewardsTests.Reward_Chain_Validation_Crud_And_Delete` (Requested→Issued/Rejected); UI `RewardTests` проверяет переход в Requested | Passed | — |
| TC-28 | FR-18, FR-19 | unit, API | `AuthTeamAdminTests.Localization_Switch_Format_And_Middleware_DetectLanguage`; Postman `Culture EN/RU`, `Health` | Passed | — |
| TC-29 | FR-12 | unit | `PredictionsBracketTests.Bracket_Generation_Single_Double_Byes_And_Locks` (`EffectivePoints`); `Tournament_Crud_Seeding_Status_Points_And_Schedule` | Passed | — |
| TC-30 | FR-17 | unit | `TournamentPointsStreamTests.Stream_Crud_Views_Are_Idempotent` | Passed | — |
| TC-31 | FR-19, NFR-01 | API | Postman `Me without cookie -> 401`; `docs/security.md` | Passed | — |
| TC-32 | FR-20 | unit | `AuthTeamAdminTests.HttpExternalAuthProvider_MapsResponse_UsingStubHandler` (`[Theory]`, 3 ветки) | Passed | — |

### 3.1. Как покрываются сами тест-кейсы

| Показатель | Значение |
|---|---:|
| Всего тест-кейсов | 32 |
| Связано с требованием (`FR`/`NFR`) | **32/32 = 100%** |
| Имеют автоматическое или инструментальное подтверждение | **32/32 = 100%** |
| Выполнено | 32/32 = 100% |
| Passed | 30/32 = 93,75% |
| Failed | 2/32 = 6,25% (TC-19, TC-21 → ISSUE-001) |
| UI-тесты Playwright | 6/6 Passed |
| API-коллекция Postman/Newman | 28 запросов / 72 проверки, 0 ошибок |
| Скриншоты выполнения | 27 файлов (`docs/screens/`) |
| Нагрузочные прогоны Locust | 5 прогонов, 0 ошибок (`docs/load-results.md`) |
| Покрытие кода xUnit | 22/22 теста, 95,08% строк (2284/2402) |

- **Полностью автоматизированы:** 32/32 имеют подтверждение в xUnit, Playwright
  или Postman/Newman; для TC-08 и TC-27 дополнительно используются скриншоты/UI-сценарий.
- **Не покрытые тест-кейсами требования:** NFR-03…NFR-07 — подтверждены профильными
  проверками (таблица ниже), поэтому итоговое покрытие требований — 27/27 = 100%.
- **Избыточные тест-кейсы без требований:** отсутствуют (0 из 32).
- **Проваленные тест-кейсы:** TC-19 и TC-21 выявили подтверждённый дефект ISSUE-001
  (повторное начисление базовых очков после перегенерации сетки); они не считаются
  успешными до исправления дефекта.

## 4. Требования без тест-кейсов и их покрытие другими проверками

| Требование | Почему нет отдельного TC | Чем подтверждено | Статус |
|---|---|---|---|
| NFR-03 | Производительность проверяется нагрузочным инструментом | `docs/load-plan.md`, `docs/load-results.md`, `tests/load/locustfile.py`, 5 прогонов 1–300 users, 0 ошибок, p95 API 9–11 мс; пагинация в `Teams_Crud_*` | ✅ |
| NFR-04 | Развёртывание проверяется запуском стенда | `docker compose up --build -d`, `/api/health` 200, PostgreSQL 16 + volume uploads, локальный SQLite, `LocalFileStorage_*` | ✅ |
| NFR-05 | Сопровождаемость проверяется статически | `docs/linter.md`: `dotnet format --verify-no-changes` (0 расхождений), `dotnet build` (0 ошибок; предупреждения NuGet audit задокументированы) | ✅ |
| NFR-06 | Удобство использования проверяется UI-чек-листом | `docs/ui-checklist.md` (все пункты `[x]`), 27 скриншотов, Playwright Chromium/Firefox/WebKit: 0 ошибок консоли и 0 ответов 4xx/5xx на ключевых страницах | ✅ |
| NFR-07 | Тестируемость проверяется отчётом покрытия | `dotnet test --collect:"XPlat Code Coverage"`: 22/22 теста, 95,08% строк (2284/2402), `coverage.runsettings` через `RunSettingsFilePath` | ✅ |

## 5. Тесты без требований

- Таких тест-кейсов нет: все 32 TC привязаны к FR или NFR.
- Служебные проверки (сборка, форматирование, отчёт покрытия) не оформлены отдельными
  TC, поскольку относятся к NFR-05 и NFR-07 и учтены в разделе 4.
- Исключённые из покрытия классы (`Migrations`, `Components`, `Program`, `DbSeeder`,
  `Enums`, `PointKeys`) — служебный/сгенерированный код, не требования и не тесты.

## 6. Зоны риска и дефекты

| Риск | Требования | Тест-кейсы | Дефект / комментарий |
|---|---|---|---|
| **Высокий** | FR-07, FR-10 | TC-19, TC-21 — Failed | ISSUE-001: повторное начисление базовых очков после перегенерации; нужна регрессия после исправления |
| **Средний** | FR-04 | TC-12, TC-13 | ISSUE-003: TwoStage скрыт в UI, генератор поддерживает SingleStage |
| **Средний** | FR-17 | TC-30 | ISSUE-002: интерактивные квизы/кнопки в трансляциях не реализованы; проверены CRUD и embed-URL |
| **Средний** | FR-11, FR-12 | TC-23, TC-29 | Транзакционность результата и приоритет очков покрыты тестами; требуется регрессия при изменениях |
| **Низкий** | FR-18, FR-19, FR-20 | TC-28, TC-31, TC-32 | ISSUE-004: внешний вход не подключён к UI; абстракция и HTTP-провайдер протестированы |

## 7. Вывод

1. Все 27 требований имеют проверку: 22 покрыты тест-кейсами (81,5%), ещё 5 NFR
   подтверждены нагрузкой, Docker-smoke, линтером, UI-чек-листом и отчётом покрытия —
   итоговое покрытие **27/27 = 100%**.
2. Все 32 тест-кейса привязаны к требованиям и имеют автоматическое/инструментальное
   подтверждение; успешно **30/32 (93,75%)**, два кейса (**TC-19, TC-21**) честно
   отмечены Failed из-за подтверждённого ISSUE-001.
3. Требования с наибольшим числом дефектов и высоким риском — **FR-07 и FR-10**
   (ISSUE-001); после исправления дефекта необходимо повторить TC-19 и TC-21 и
   обновить матрицу.
