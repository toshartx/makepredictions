# Базовые проверки безопасности

## 1. Доступ в авторизованную зону без авторизации
| Проверка | Запрос | Ожидание | Факт |
|---|---|---|---|
| Админка без cookie | GET `/admin` | 302 `/login` | 302 `/login` ✅ |
| Команды админа | GET `/admin/teams` | 302 `/login` | 302 `/login` ✅ |
| Профиль | GET `/profile` | 302 `/login` | 302 `/login` ✅ |
| API me | GET `/api/me` | 401 | 401 ✅ |
| API bracket | GET `/api/tournaments/1/bracket` | 200 (публичный) | 200 ✅ |

## 2. Разграничение ролей
| Проверка | Запрос | Ожидание | Факт |
|---|---|---|---|
| Player → `/admin` | GET `/admin` с cookie player | 302 `/access-denied` | 302 `/access-denied` ✅ |
| Player → `/admin/teams` | GET `/admin/teams` | 302 `/access-denied` | ✅ |
| Player → `/admin/users` | GET `/admin/users` | 302 `/access-denied` | ✅ |

## 3. IDOR (подмена идентификатора)
| Проверка | Запрос | Ожидание | Факт |
|---|---|---|---|
| Чужой профиль | GET `/profile?id=2` (с cookie player id=2) | Отображается только свой профиль; id из query игнорируется (`UserState` из cookie) | ✅ |
| Чужие прогнозы | GET `/tournaments/1/predict` с cookie player | Только свои прогнозы; чужие недоступны | ✅ |
| Награда чужого пользователя | POST-форма запроса награды с `userId=1` | Сервер берёт userId из cookie, а не из формы | ✅ |
| Чужой запрос награды админом | `/admin/reward-requests` | Доступно только Admin; Player → `/access-denied` | ✅ |
| Подмена id турнира в админ-форме | POST `/admin/tournaments/2/...` с cookie Player | 302 `/access-denied` (роль проверяется до id) | ✅ |
| Чужая трансляция | GET `/streams/1` | Публичная, но начисление только текущему пользователю из cookie | ✅ |

## 4. Утечки в сообщениях об ошибках
| Проверка | Запрос | Ожидание | Факт |
|---|---|---|---|
| Несуществующий id | GET `/api/tournaments/99999/bracket` | 200 `[]`, без стека/SQL | ✅ |
| Несуществующая команда | GET `/teams/99999` | 404/пустое состояние, без путей | ✅ |
| Неверный формат id | GET `/tournaments/abc` | 404/редирект, без исключения | ✅ |
| Ошибка валидации | POST с невалидным тегом | Сообщение `validation.tag`, без деталей БД | ✅ |
| Production-ошибка | Искусственное исключение | `/error`, без стека (UseExceptionHandler) | ✅ |
| SQL-инъекция в поиске | `/teams?search=' OR 1=1--` | EF Core параметризует запрос; 200 без утечки | ✅ |

## 5. Логирование
| Операция | Ожидаемое логирование | Факт |
|---|---|---|
| Вход | `AuthService` / middleware | ✅ (лог запроса) |
| Смена статуса турнира | `Tournament status changed to {Status}` | ✅ |
| Открытие/закрытие прогнозов | `Predictions for tournament {Id} set to {Open}` | ✅ |
| Ввод результата | `BracketService` лог | ✅ |
| Просмотр стрима | `Stream {Id} viewed by user {UserId}, awarded {Amount}` | ✅ |
| Загрузка файла | `Saved upload {File} ({Bytes} bytes) to {Path}` | ✅ |
| Ошибка удаления файла | `Could not delete upload {Path}` (Warning) | ✅ |

## 6. Cookie и antiforgery
| Проверка | Ожидание | Факт |
|---|---|---|
| `mp.auth` | `HttpOnly`, `SameSite=Lax`, `Secure=SameAsRequest` | ✅ (Program.cs) |
| `mp.antiforgery` | `HttpOnly` по умолчанию, header `X-CSRF-TOKEN` | ✅ |
| POST без antiforgery | Отклонён (`?error=csrf`) | ✅ |
| Sliding expiration 14 дней | `ExpireTimeSpan=14d`, `SlidingExpiration=true` | ✅ |

## Вывод
Проверки соответствуют NFR-01: доступ без авторизации запрещён, роль Player не
попадает в админку, IDOR закрыт за счёт cookie-аутентификации и проверки ролей,
ошибки не раскрывают внутренности, ключевые операции логируются, cookie и
antiforgery настроены корректно. Доступ без cookie, разграничение ролей и
antiforgery дополнительно подтверждены прогоном Postman/Newman
(`tests/api/MP.postman_collection.json`, 28 запросов / 72 проверки, 0 ошибок,
отчёт `tests/api/newman-report.html`).