# ЛР 4. API-тестирование в Postman

## Окружение
- `baseUrl`: `http://localhost:8080` (Docker) или `http://localhost:5080` (локально)
- `csrf`: извлекается из GET `/login` или `/register`
- Cookie `mp.auth` и `mp.antiforgery` сохраняются автоматически (cookie jar)

## Коллекция (описание запросов)

### 1. Auth
1. `GET {{baseUrl}}/login` — pre-request: извлечь `__RequestVerificationToken` в `csrf`
2. `POST {{baseUrl}}/auth/login` (form-urlencoded: `username`, `password`,
   `returnUrl=/`, `__RequestVerificationToken={{csrf}}`)
   - Тесты: статус 302; `Location` = `/`; cookie `mp.auth` присутствует
3. `POST {{baseUrl}}/auth/register` (form: `username`, `password`, `nickname`,
   `email`, antiforgery) — тест: 302, пользователь создан
4. `POST {{baseUrl}}/auth/logout` (antiforgery) — тест: 302, cookie удалена

### 2. Public API
1. `GET /api/health` — 200, `status=ok`, `utc` — тест: `pm.expect(json.status).eql("ok")`
2. `GET /api/teams` — 200, `total` число, `items` массив `{id,name,tag,logoUrl}`
3. `GET /api/tournaments` — 200, массив `{id,title,status,format,teamCount,pointsForCorrectPrediction}`
4. `GET /api/tournaments/1/bracket` — 200, массив матчей `{bracketSide,round,matchNumber,teamAId,teamBId,winnerTeamId,scoreA,scoreB,status}`
5. `GET /api/tournaments/99999/bracket` — 200, пустой массив (не 500)

### 3. Auth API
1. `GET /api/me` без cookie — 401
2. `GET /api/me` с cookie — 200 `{id, username, nickname, role, pointsBalance}`

### 4. Негативные
1. `POST /auth/login` без antiforgery — 302 `/login?error=csrf`
2. `POST /auth/login` с пустыми полями — 302 `/login?error=required`
3. `POST /auth/login` с неверным паролем — 302 `/login?error=invalid`
4. `GET /api/nonexistent` — 404
5. `GET /admin` без cookie — 302 `/login`
6. `GET /admin` с cookie Player — 302 `/access-denied`

### 5. Связывание запросов
- Pre-request script в папке Auth:
```javascript
const loginRes = await pm.sendRequest(`${pm.environment.get('baseUrl')}/login`);
const match = loginRes.text().match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/);
pm.environment.set('csrf', match ? match[1] : '');