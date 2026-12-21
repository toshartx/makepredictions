# ЛР 4. API-тестирование в Postman / Newman

## Окружение
- `baseUrl`: `http://localhost:8080` (Docker) или `http://localhost:5080` (локально).
- Коллекция: `tests/api/MP.postman_collection.json` (Postman Collection v2.1, переменные `baseUrl`, `csrf`, `newUser`, `newNick`).
- Cookie `mp.auth` и `mp.antiforgery` сохраняются автоматически (cookie jar Postman/Newman).
- Токен `__RequestVerificationToken` извлекается из HTML `GET /login` в переменную `csrf`. После смены пользователя (`login`, `register`) токен запрашивается заново, так как ASP.NET antiforgery привязывает его к текущему identity.

## Структура коллекции (28 запросов, 72 проверки)

### Public API (без авторизации)
1. `GET /api/health` — 200, `status="ok"`, `utc` непустая строка.
2. `GET /api/teams` — 200, `total` число, `items` массив, поля `id/name/tag/logoUrl`.
3. `GET /api/tournaments` — 200, массив, поля `id/title/status/format/teamCount/pointsForCorrectPrediction`.
4. `GET /api/tournaments/1/bracket` — 200, непустой массив, поля матча `bracketSide/round/matchNumber/teamAId/teamBId/winnerTeamId/scoreA/scoreB/status`.
5. `GET /api/tournaments/99999/bracket` — 200, пустой массив (не 500).
6. `GET /api/nonexistent` — 404.
7. `GET /culture/set?lang=en&redirect=/` — 302 `/`, cookie `lang=en`.
8. `GET /culture/set?lang=ru&redirect=/` — 302, cookie `lang=ru`.

### Auth API (негативные без cookie)
1. `GET /api/me` — 401.
2. `GET /admin` — 302 `/login`.

### Auth и связывание запросов
1. `GET /login` — 200, извлечение `csrf` в переменную коллекции.
2. `POST /auth/login` (неверный пароль) — 302 `?error=invalid`, cookie `mp.auth` нет.
3. `POST /auth/login` (пустые поля) — 302 `?error=required`.
4. `POST /auth/login` без antiforgery — 302 `?error=csrf`.
5. `POST /auth/login` `player/player123` — 302 `/`, cookie `mp.auth` установлена.
6. `GET /login` — обновление `csrf` для аутентифицированного игрока.
7. `GET /admin` с cookie Player — 302 `/access-denied` (разграничение ролей).
8. `GET /api/me` с cookie Player — 200, `username="player"`, `role="Player"`, поля `id/username/nickname/role/pointsBalance`.
9. `POST /auth/register` — новый уникальный пользователь (pre-request script), 302 `/`, cookie установлена.
10. `GET /login` + `GET /api/me` — связанный пользователь (`username={{newUser}}`, `pointsBalance=0`).
11. `POST /auth/logout` — 302 `/`, cookie `mp.auth` удалена.
12. `POST /auth/login` `admin/admin123` — 302 `/admin`, cookie установлена; `GET /admin` — 200, HTML; `GET /api/me` — 200, `role="Admin"`; `POST /auth/logout` — 302, cookie удалена.

## Запуск и отчёт
Требуется Node.js; Newman устанавливается во временный каталог (в репозиторий зависимости не добавляются):

```bash
npx --yes newman run tests/api/MP.postman_collection.json -r cli,json,htmlextra \
  --reporter-json-export tests/api/newman-report.json \
  --reporter-htmlextra-export tests/api/newman-report.html
```

Либо в Postman: Import `tests/api/MP.postman_collection.json` → Run collection → Export report.

## Результат прогона
- Дата: 2026-12-21, стенд `http://localhost:8080` (Docker Compose, PostgreSQL 16, .NET 10).
- Запросов: **28**, проверок (assertions): **72**, ошибок: **0**.
- Среднее время ответа: 10 мс (min 1 мс, max 62 мс).
- HTML-отчёт: `tests/api/newman-report.html` (Newman + htmlextra).

## Связывание запросов (пример test-script)
```javascript
const m = pm.response.text().match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/);
if (m) pm.collectionVariables.set('csrf', m[1]);
```
Далее `POST /auth/login` отправляет `__RequestVerificationToken={{csrf}}`, а cookie `mp.auth` из ответа автоматически используется в `GET /api/me`, `GET /admin` и последующих запросах.
