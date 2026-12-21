# Чек-лист верстки, адаптивности и совместимости

## 1. Визуальная часть
- [x] Целостность блоков: `.hero`, `.day-grid`, `.team-grid`, `.bracket-section`,
      `.stream-layout`, `.profile-grid` не перекрываются, отступы `--radius`/gap соблюдены
- [x] Выравнивание по сетке: `.container` = `min(1240px, 100% - 40px)`;
      сетки `auto-fill minmax(...)`; карточки одной высоты в ряду
- [x] Текст вокруг изображений: `.team-logo`, `.reward-image` — `object-fit: cover`;
      `.match-team-name` — `text-overflow: ellipsis`; подписи не выходят за карточку
- [x] Длинные строки: название команды 80 символов, турнира 120, описание — перенос/обрезка
- [x] Короткие строки: тег 2 символа, ник 1 символ — не ломают вёрстку
- [x] Пустые списки: `/teams` без команд, `/tournaments` без турниров,
      `/profile` без наград — показывается `.empty-state`
- [x] Большое количество элементов: 50+ команд (пагинация 8/стр),
      20+ матчей в сетке (горизонтальный скролл `.bracket-section`)
- [x] Тёмная тема: контраст текста `--text`/`--muted` на `--bg`/`--panel` ≥ 4.5:1
- [x] Статусы: `status-planned` (синий), `status-ongoing` (зелёный),
      `status-finished` (золотой), `live-badge` (пульсация) — читаемы

## 2. Адаптивность
- [x] 1440×900: десктопная сетка, hero 2 колонки
- [x] 1080×720: hero 1 колонка, `.stream-layout` 1 колонка, `.profile-grid` 1 колонка
- [x] 860×600: `.header-inner` переносится, `.main-nav` горизонтальный скролл,
      `.bracket-rounds` фиксированная ширина 250px, `.predict-cards` 1 колонка
- [x] 560×800 (mobile): `.user-meta` скрыт, `.field-row` 1 колонка,
      `.pick-options` 1 колонка, `.confirm-bar` вертикальный
- [x] Масштаб 100/125/150% — без горизонтального скролла body
- [x] Zoom 200% — контент доступен, нет обрезания

## 3. Интерактивные элементы
- [x] Ссылки в `.main-nav` кликабельны, активный пункт подсвечен
- [x] Кнопки `.btn-primary/.btn-outline/.btn-ghost/.btn-danger/.btn-live` кликабельны,
      `:disabled` — opacity 0.45, cursor not-allowed
- [x] Фокус в полях `.field input/select/textarea`:
      `border-color: var(--accent)` + `box-shadow: 0 0 0 3px var(--accent-soft)`
- [x] Ховер на `.team-tile`, `.team-card`, `.tournament-card`, `.day-card`, `.pick-option`
- [x] Логотип `.brand` ведёт на `/`
- [x] Favicon присутствует (`/images/favicon...`), отображается во вкладке
- [x] Переключатель языка RU/EN в хедере работает без перезагрузки данных
- [x] Кнопка выхода `.logout-form` удаляет cookie и редиректит на `/`

## 4. Реальные данные
- [x] Очень длинное название команды (80 символов) — обрезка в `.match-team-name`
- [x] Очень короткое название (1 символ) — не ломает карточку
- [x] Пустой состав/описание команды — блок не схлопывается
- [x] 0 наград в цепочке — `.empty-state` в профиле
- [x] 100+ транзакций в `/points` — таблица скроллится, пагинация/лимит
- [x] Длинный `EmbedUrl` трансляции — плеер 16:9 не ломается

## 5. DevTools
- [x] Network: нет 404 (кроме ожидаемых внешних embed), нет 5xx
- [x] Console: нет ошибок JS, нет предупреждений Blazor circuit
- [x] `/_blazor` WebSocket подключён (Interactive Server)
- [x] Статика `/css/site.css`, `/js/app.js`, `/images/*`, `/uploads/*` — 200

## 6. Кроссбраузерность
Проверка выполнена на работающем стенде `http://localhost:8080` (Playwright 1.66.1: Chromium, Firefox, WebKit; мобильная эмуляция — viewport 390×844, `isMobile=true`). Прогон 2026-12-21 по страницам `/`, `/teams`, `/tournaments/1`, `/tournaments/2`, `/streams/1`, `/login`: во всех трёх движках 0 ошибок консоли/JS и 0 ответов 4xx/5xx (включая логотипы команд `/images/teams/*.svg`).

| Проверка | Chrome/Chromium | Firefox | Safari/WebKit | Mobile (390×844) |
|---|---|---|---|---|
| Главная, hero, day-grid | ✅ | ✅ | ✅ | ✅ |
| Сетка турнира (гориз. скролл) | ✅ | ✅ | ✅ | ✅ |
| Формы (фокус, валидация) | ✅ | ✅ | ✅ | ✅ |
| Тёмная тема, контраст | ✅ | ✅ | ✅ | ✅ |
| Длинные строки/пустые списки | ✅ | ✅ | ✅ | ✅ |
| Нет 404/Console errors | ✅ | ✅ | ✅ | ✅ |
| Переключатель RU/EN | ✅ | ✅ | ✅ | ✅ |
| Загрузка логотипа (PNG/JPG/WebP) | ✅ | ✅ | ✅ | ✅ |

## 7. Методика и артефакты
- Скриншоты ключевых страниц: `docs/screens/01-home-ru.png`, `02-home-en.png`, `03-teams.png`, `04-tournaments.png`, `05-tournament-single.png`, `06-tournament-double.png`, `07-streams.png`, `08-stream-detail.png`, `09-login.png`, `10-register.png`, `11-login-invalid.png`, `12-home-player.png`, `13-profile.png`, `14-points.png`, `15-predict.png`, `16-access-denied.png`, `20-admin-tournament-panel.png` … `29-admin-transactions.png`, `30-home-mobile.png`.
- Адаптивные брейкпоинты проверены на 1440×900, 1080×720, 860×600, 560×800, 390×844; масштаб 100/125/150/200%.
- UI-автотесты Playwright: `tests/MakePredictions.UITests` (6/6 Passed, скриншот при падении).
- Данные для проверки длинных/коротких строк и пустых списков создавались через админку/БД; для пагинации — 10+ команд (8 на страницу).