# Технічні нотатки — Identity Module (Unity C#)

## 1. Криптографічний захист паролів і резервних кодів
- **Паролі (`PasswordHasher.cs`):** PBKDF2-HMAC-SHA256 (`Rfc2898DeriveBytes`, 120 000 ітерацій, 32-байтний ключ, 16-байтна випадкова сіль із `RandomNumberGenerator.Fill`). По завершенні буфер пароля очищується через `CryptographicOperations.ZeroMemory()`.
- **Захист від таймінг-атак:** порівняння хешів паролів, резервних кодів, TOTP та HMAC-підписів виконується через `CryptographicOperations.FixedTimeEquals()`.
- **Резервні коди:** 8 кодів формату `XXXX-XXXX` хешуються через `SHA-256` із сіллю (`BackupCodesSalt`) і видаляються зі списку одразу після першого успішного використання.

## 2. Багатофакторна автентифікація (`TotpService.cs`)
- Стандарт **RFC 6238 (TOTP)**: 160-бітний секрет у Base32, `HMAC-SHA1`, 6-значний код, крок 30 секунд.
- Підтримка часового зсуву `±1` крок (±30 с) для стійкості до незначної розсинхронізації годинника клієнта.
- Генерація `otpauth://totp/...` URI для стандартних додатків-автентифікаторів (Google Authenticator, Aegis, Microsoft Authenticator).

## 3. Стан сеансу (`AuthSession.cs`) та захист від перебору
- `SessionId` формується як 32-байтний (256-бітний) CSPRNG токен у Base64URL (`CryptoRandom.GenerateToken`).
- Максимальний час життя сесії за замовчуванням — 24 години (`DefaultSessionLifetime`), з підтримкою `Touch()` та негайним відкликанням через `Logout()`.
- Лічильник невдалих спроб `FailedLoginAttempts` блокує вхід на 1 хвилину після 5 послідовних помилок пароля або коду MFA.

## 4. Збереження та цілісність даних (`JsonFileSaveStorage.cs`)
- Профілі зберігаються у JSON-контейнері (`Profiles` + `HmacSignature`) у `Application.persistentDataPath`.
- Запис здійснюється атомарно через тимчасовий файл (`accounts.json.tmp` $\rightarrow$ `File.Move(..., overwrite: true)`).
- При завантаженні підпис HMAC-SHA256 перевіряється перед поверненням даних; невідповідність підпису викликає `InvalidDataException`.
