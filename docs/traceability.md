# ЛР 5. Матрица трассируемости

| Требование | Приоритет | Тест-кейсы (ЛР 3) | Автотесты xUnit (ЛР 2) | UI-тесты (ЛР 4) | Нагрузка/API (ЛР 4–5) | Покрыто | Дефекты | Риск |
|---|---|---|---|---|---|---|---|---|
| FR-01 | High | TC-01…TC-04 | `AuthTeamAdminTests.Auth_*` | `AuthTests` | Locust login | ✅ | — | Низкий |
| FR-02 | High | TC-07 | `AuthTeamAdminTests.Admin_Stats_*` | — | — | ✅ | — | Низкий |
| FR-03 | High | TC-08…TC-11 | `AuthTeamAdminTests.Teams_Crud_*` | — | GET `/api/teams` | ✅ | — | Низкий |
| FR-04 | High | TC-12, TC-13 | `TournamentPointsStreamTests.Tournament_Crud_*` | — | — | ✅ | ISSUE-003 | Средний |
| FR-05 | High | TC-14, TC-15 | `TournamentPointsStreamTests.Tournament_Crud_*` | — | — | ✅ | — | Низкий |
| FR-06 | High | TC-16, TC-17 | `PredictionsBracketTests.Bracket_Generation_*` | — | GET bracket | ✅ | — | Низкий |
| FR-07 | High | TC-18, TC-19 | `PredictionsBracketTests.Bracket_Generation_*`, `Predictions_Validation_*` | — | — | ✅ | ISSUE-001 | Высокий |
| FR-08 | High | TC-20 | `PredictionsBracketTests.Predictions_Validation_*` | `PredictionTests` | — | ✅ | — | Низкий |
| FR-09 | High | TC-21 | `PredictionsBracketTests.SingleElimination_*` | `PredictionTests` | — | ✅ | — | Низкий |
| FR-10 | High | TC-21, TC-22 | `PredictionsBracketTests.Predictions_Validation_*` | `PredictionTests` | — | ✅ | ISSUE-001 | Высокий |
| FR-11 | High | TC-23 | `PredictionsBracketTests.SingleElimination_*`, `DoubleElimination_*` | — | — | ✅ | — | Средний |
| FR-12 | Medium | TC-29 | `PredictionsBracketTests.Bracket_Generation_*` (EffectivePoints) | — | — | ✅ | — | Средний |
| FR-13 | High | TC-24 | `TournamentPointsStreamTests.Points_*` | — | — | ✅ | — | Низкий |
| FR-14 | Medium | TC-25 | `TournamentPointsStreamTests.Stream_*` | — | — | ✅ | ISSUE-002 | Средний |
| FR-15 | High | TC-26 | `RewardsTests.Reward_Chain_*` | `RewardTests` | — | ✅ | — | Низкий |
| FR-16 | High | TC-27 | `RewardsTests.Reward_Chain_*` | `RewardTests` | — | ✅ | — | Низкий |
| FR-17 | Medium | TC-30 | `TournamentPointsStreamTests.Stream_*` | — | GET `/streams` (ручная) | ⚠️ частично | ISSUE-002 | Средний |
| FR-18 | Medium | TC-28 | `AuthTeamAdminTests.Localization_*` | — | curl `Accept-Language` | ✅ | — | Низкий |
| FR-19 | Low | TC-28, TC-31 | `Localization_*` | — | Postman/curl `/api/*` | ✅ | — | Низкий |
| FR-20 | Low | TC-32 | `AuthTeamAdminTests.HttpExternalAuthProvider_*` | — | — | ⚠️ частично | ISSUE-004 | Низкий |
| NFR-01 | High | TC-05, TC-06 | `UserState_*`, `Auth_*` | `AuthTests` | `docs/security.md` | ✅ | — | Низкий |
| NFR-02 | High | TC-23, TC-24 | Интеграционные тесты транзакций/идемпотентности | — | — | ✅ | — | Средний |
| NFR-03 | High | — | Пагинация в `Teams_Crud_*` | — | Locust 1–300 users | ✅ | — | Средний |
| NFR-04 | High | Docker-дым | `LocalFileStorage_*` | — | `/api/health`, Compose | ✅ | — | Низкий |
| NFR-05 | Medium | Ревью | 22 теста, сборка без ошибок (предупреждения NU1902/NU1903 задокументированы) | — | Линтер (`docs/linter.md`) | ✅ | — | Низкий |
| NFR-06 | Medium | UI-чек-лист | — | UI-тесты + `docs/ui-checklist.md` | — | ✅ | — | Низкий |
| NFR-07 | High | `dotnet test` | 22 теста, 95.08% строк | — | — | ✅ | — | Низкий |

## Расчёт покрытия требований тест-кейсами
- Всего требований: 27 (20 FR + 7 NFR).
- Покрыто тест-кейсами ЛР 3: 23/27 ≈ 85.2% (все FR + NFR-01, NFR-06, NFR-07).
- С учётом автотестов, UI-, API- и нагрузочных проверок: 27/27 = 100%.

## Требования без тест-кейсов
- Среди FR требований без тест-кейсов нет.
- NFR-02…NFR-05 не выделены в отдельные ручные TC, но подтверждены автотестами,
  smoke-проверкой Docker, линтером и нагрузочным тестированием.

## Тесты без требований
- Избыточных тестов нет; каждый автотест и UI-сценарий привязан к FR/NFR.
- Исключения покрытия (`coverage.runsettings`: Migrations, Components, Program, DbSeeder,
  Enums, PointKeys) — не тесты, а служебный/сгенерированный код.

## Зоны высокого риска (больше всего дефектов)
- FR-07/FR-10 — ISSUE-001: повторное начисление базовых очков после перегенерации;
  рекомендуется идемпотентность `userId + tournamentId` или запрет перегенерации после
  первых прогнозов.
- FR-17 — ISSUE-002: интерактивные квизы/кнопки не реализованы (средний риск).
- FR-04 — ISSUE-003: TwoStage скрыт в UI (низкий/средний риск).
- FR-20 — ISSUE-004: внешний вход не подключён к UI (низкий риск).
