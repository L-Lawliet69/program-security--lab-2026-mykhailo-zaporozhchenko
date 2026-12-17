# Бізнес-логіка модуля Identity (Ідентифікація, автентифікація та сеанси)

> Модуль: `Identity` (`Assets/Scripts/Identity/`). Реалізовано на простому об'єктно-орієнтованому **C# (.NET 8 / Unity)** без DDD.

---

## 1. Логіка ідентифікації користувачів (п. 15)

| Ідентифікатор | Формат та правила | Сценарії використання |
|---|---|---|
| `Id` (внутрішній ключ) | Незмінний `GUID` (`string`) | Посилання у `MatchSession`, `LeaderboardEntry`, `AuthSession`, індексація у сховищі `accounts.json`. |
| `Email` (обліковий логін) | Валідний email, нормалізується через `Trim().ToLowerInvariant()`, унікальний | Реєстрація, альтернативний вхід (`Login`), відновлення доступу. |
| `Nickname` (публічний ID) | `^[a-zA-Z0-9_-]{3,20}$`, унікальний без урахування регістру (`OrdinalIgnoreCase`) | Реєстрація, вхід (`Login`), відображення у `UserProfileWidget`, мережевому лобі 1v1 та таблиці лідерів. |

---

## 2. Методи автентифікації та сценарії застосування (п. 16)

| Метод | Обов'язковість | Параметри | Сценарій використання |
|---|---|---|---|
| **Пароль** (Knowledge-based) | **Обов'язковий** (базовий фактор) | Мін. 8 символів; **PBKDF2-HMAC-SHA256** (120 000 ітерацій, 16-байтна CSPRNG сіль, `FixedTimeEquals`) | Реєстрація, кожен вхід у систему (`AuthService.Login`), підтвердження критичних дій. |
| **TOTP 2FA** (RFC 6238) | **Опційний** (рекомендований другий фактор) | 160-бітний секрет у Base32, `HMAC-SHA1`, 6 цифр, крок 30 с, допуск ±1 вікно | Вхід користувача з активованим `IsMfaEnabled = true`; активація/вимкнення 2FA; зміна пароля при увімкненій MFA. |
| **Резервні коди відновлення** | **Опційний** (резервний для TOTP) | 8 одноразових кодів (`XXXX-XXXX`), зберігаються як солоні SHA-256 хеші | Аварійний вхід за відсутності доступу до автентифікатора (використаний код видаляється). |

**Додатковий захист від перебору:** після 5 невдалих спроб входу (невірний пароль або MFA-код) обліковий запис тимчасово блокується (`LockoutUntilUtc`) на 1 хвилину.

---

## 3. Зберігання даних, порядок входу, сеанси та вихід (п. 17)

### 3.1. Зберігання автентифікаційних даних
- Профілі `PlayerProfile` зберігаються у локальному JSON-файлі (`JsonFileSaveStorage`) у каталозі `Application.persistentDataPath` із атомарним записом через тимчасовий файл (`*.tmp`) та обов'язковим контрольним підписом **HMAC-SHA256** (`SaveIntegrity`).
- У сховищі зберігаються лише `PasswordHash`, `PasswordSalt`, `PasswordIterations`, `TotpSecret` (за активованої 2FA) та `BackupCodeHashes`. Відкриті паролі та відкриті резервні коди ніколи не записуються на диск.

### 3.2. Порядок перевірки користувача під час входу (`AuthService.Login`)
1. Перевірка непорожніх значень логіна та пароля (`ValidationError`).
2. Нормалізація логіна (`Trim().ToLowerInvariant()`) і пошук профілю за `Email` або `Nickname`.
3. Перевірка активного блокування (`LockoutUntilUtc > UtcNow` → `AccountLocked`).
4. Перевірка пароля через `PasswordHasher.VerifyPassword` у константному часі. При помилці — інкремент `FailedLoginAttempts` (при досягненні 5 — блокування).
5. Якщо `IsMfaEnabled == true`:
   - За відсутності коду повертається `AuthStatus.RequiresMfa` без створення сесії.
   - Перевірка 6-значного TOTP-коду (`TotpService.VerifyCode`) або одноразового резервного коду (після успіху код спалюється). При помилці — інкремент лічильника невдач.
6. Скидання `FailedLoginAttempts = 0` та видача активної сесії `AuthSession`.

### 3.3. Зберігання стану сеансу та завершення роботи
- **Стан автентифікованого користувача:** об'єкт `AuthSession` у пам'яті (`AuthService.CurrentSession`), що містить `SessionId` (256-бітний CSPRNG токен), `UserId`, `Nickname`, `Email`, `IssuedAtUtc`, `ExpiresAtUtc` (TTL 24 год) та прапорець `IsRevoked`.
- **Завершення сеансу (`AuthService.Logout()`):** викликає `CurrentSession.Invalidate()` (`IsRevoked = true`) і встановлює `CurrentSession = null`, після чого `IsAuthenticated` стає `false` і віджет профілю очищується.

---

## 4. Програмна реалізація

- `Assets/Scripts/Security/`: `CryptoRandom.cs`, `PasswordHasher.cs`, `TotpService.cs`, `SaveIntegrity.cs`.
- `Assets/Scripts/Identity/`: `PlayerProfile.cs`, `AuthSession.cs`, `AuthModels.cs`, `ISaveStorage.cs`, `JsonFileSaveStorage.cs`, `AuthService.cs`.
- `Tests/Editor/IdentitySecurityTests.cs`: набір автоматичних тестів для реєстрації, входу, TOTP 2FA, резервних кодів, lockout, TTL сесії, `Logout()` та HMAC-SHA256 цілісності.
