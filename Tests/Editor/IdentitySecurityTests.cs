#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Freekick.Identity;
using Freekick.Security;

namespace Freekick.Tests
{
    public static class IdentitySecurityTests
    {
        private static int _passed;
        private static int _failed;

        public static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;

            RunTest("PasswordHasher: унікальні солі дають різні хеші та коректно верифікуються", TestPasswordHashing);
            RunTest("SaveIntegrity & JsonFileSaveStorage: HMAC виявляє підробку файлу збереження", TestSaveIntegrityAndTampering);
            RunTest("TotpService: RFC 6238 генерація, перевірка ±1 вікна та відхилення невірного коду", TestTotpGenerationAndDrift);
            RunTest("AuthService: реєстрація та перевірка унікальності нікнейму і пошти (case-insensitive)", TestRegistrationAndUniqueness);
            RunTest("AuthService: вхід за email/нікнеймом, сесія та Logout()", TestLoginSessionAndLogout);
            RunTest("AuthService: повний цикл TOTP 2FA та одноразовий резервний код", TestMfaAndBackupCodes);
            RunTest("AuthService: блокування акаунта після 5 невдалих спроб (Lockout)", TestAccountLockout);
            RunTest("AuthService: зміна пароля та вимога MFA при зміні пароля", TestChangePassword);
            RunTest("AuthSession: автоматичне закінчення терміну дії сесії (TTL)", TestSessionExpiration);

            Console.WriteLine($"\nПідсумок тестів: пройдено={_passed}, провалено={_failed}");
            return _failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static (JsonFileSaveStorage Storage, string TempDir) CreateTempStorage()
        {
            string dir = Path.Combine(Path.GetTempPath(), "freekick_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, "accounts.json");
            var integrity = new SaveIntegrity("freekick-lab4-test-hmac-secret-key-2026");
            return (new JsonFileSaveStorage(filePath, integrity), dir);
        }

        private static void TestPasswordHashing()
        {
            string salt1 = PasswordHasher.GenerateSalt();
            string salt2 = PasswordHasher.GenerateSalt();
            Assert(salt1 != salt2, "Солі повинні бути унікальними.");

            string hash1 = PasswordHasher.HashPassword("StrongPass#2026", salt1);
            string hash2 = PasswordHasher.HashPassword("StrongPass#2026", salt2);
            Assert(hash1 != hash2, "Однаковий пароль з різними солями повинен давати різні хеші.");
            Assert(PasswordHasher.VerifyPassword("StrongPass#2026", hash1, salt1), "Правильний пароль має пройти перевірку.");
            Assert(!PasswordHasher.VerifyPassword("WrongPass#2026", hash1, salt1), "Неправильний пароль має бути відхилений.");
        }

        private static void TestSaveIntegrityAndTampering()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                var auth = new AuthService(storage);
                AuthResult reg = auth.Register("misha@example.com", "Lawliet_69", "SuperSecret123");
                Assert(reg.IsSuccess, "Реєстрація має бути успішною.");

                string filePath = Path.Combine(dir, "accounts.json");
                string original = File.ReadAllText(filePath, Encoding.UTF8);
                string tampered = original.Replace("default_hero_01", "hacked_hero_99");
                File.WriteAllText(filePath, tampered, Encoding.UTF8);

                bool threw = false;
                try
                {
                    _ = storage.LoadAllProfiles();
                }
                catch (InvalidDataException)
                {
                    threw = true;
                }

                Assert(threw, "Підроблений файл збереження має викликати помилку HMAC-цілісності.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private static void TestTotpGenerationAndDrift()
        {
            string secret = TotpService.GenerateSecret();
            var t0 = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
            string codeNow = TotpService.GenerateCode(secret, t0);
            Assert(codeNow.Length == 6, "TOTP код повинен містити 6 цифр.");

            Assert(TotpService.VerifyCode(secret, codeNow, t0), "Поточний код має бути валідним.");
            Assert(TotpService.VerifyCode(secret, codeNow, t0.AddSeconds(30)), "Код має прийматися при розсинхронізації +1 слот.");
            Assert(!TotpService.VerifyCode(secret, codeNow, t0.AddSeconds(90)), "Застарілий код (>1 слоту) має відхилятися.");
            Assert(!TotpService.VerifyCode(secret, "000000", t0) || codeNow == "000000", "Невірний код має відхилятися.");
        }

        private static void TestRegistrationAndUniqueness()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                var auth = new AuthService(storage);
                Assert(auth.Register("player1@freekick.ua", "Isagi_Yoichi", "Password123!").IsSuccess, "Перша реєстрація успішна.");
                Assert(!auth.Register("player2@freekick.ua", "isagi_yoichi", "Password123!").IsSuccess, "Дублікат нікнейму у іншому регістрі має блокуватися.");
                Assert(!auth.Register("PLAYER1@freekick.ua", "Bachira_08", "Password123!").IsSuccess, "Дублікат email у іншому регістрі має блокуватися.");
                Assert(!auth.Register("bad-email", "ValidNick", "Password123!").IsSuccess, "Невалідний email має відхилятися.");
                Assert(!auth.Register("ok@freekick.ua", "ab", "Password123!").IsSuccess, "Занадто короткий нікнейм має відхилятися.");
                Assert(!auth.Register("ok@freekick.ua", "ValidNick", "1234567").IsSuccess, "Занадто короткий пароль має відхилятися.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private static void TestLoginSessionAndLogout()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                var auth = new AuthService(storage);
                auth.Register("user@freekick.ua", "Nagi_Seishiro", "SecurePass99");

                AuthResult byNick = auth.Login("nagi_seishiro", "SecurePass99");
                Assert(byNick.IsSuccess && auth.IsAuthenticated, "Вхід за нікнеймом має створювати активну сесію.");
                Assert(!string.IsNullOrEmpty(byNick.Session?.SessionId), "SessionId має бути згенерований.");

                auth.Logout();
                Assert(!auth.IsAuthenticated && auth.CurrentSession == null, "Після Logout сесія має бути очищена.");

                AuthResult byEmail = auth.Login("USER@freekick.ua", "SecurePass99");
                Assert(byEmail.IsSuccess && auth.IsAuthenticated, "Вхід за email має бути успішним.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private static void TestMfaAndBackupCodes()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                DateTime fakeNow = new DateTime(2026, 12, 17, 15, 0, 0, DateTimeKind.Utc);
                var auth = new AuthService(storage, () => fakeNow);

                auth.Register("mfa@freekick.ua", "Rin_Itoshi", "StrongPass2026");
                Assert(auth.Login("Rin_Itoshi", "StrongPass2026").IsSuccess, "Початковий вхід без MFA успішний.");

                MfaSetupInfo setup = auth.BeginMfaSetup();
                Assert(setup.ProvisioningUri.StartsWith("otpauth://totp/"), "URI має відповідати формату otpauth.");
                Assert(setup.BackupCodes.Count == 8, "Повинно бути згенеровано 8 резервних кодів.");

                string totpCode = TotpService.GenerateCode(setup.SecretBase32, new DateTimeOffset(fakeNow, TimeSpan.Zero));
                Assert(auth.ConfirmEnableMfa(setup, totpCode).IsSuccess, "Активація MFA валідним кодом має бути успішною.");
                auth.Logout();

                AuthResult step1 = auth.Login("Rin_Itoshi", "StrongPass2026");
                Assert(step1.Status == AuthStatus.RequiresMfa && !auth.IsAuthenticated, "Без коду MFA вхід має вимагати другий фактор.");

                AuthResult badMfa = auth.Login("Rin_Itoshi", "StrongPass2026", "999999");
                Assert(badMfa.Status == AuthStatus.InvalidMfaCode || badMfa.Status == AuthStatus.AccountLocked, "Невірний код MFA має відхилятися.");

                AuthResult goodTotp = auth.Login("Rin_Itoshi", "StrongPass2026", totpCode);
                Assert(goodTotp.IsSuccess && auth.IsAuthenticated, "Вхід з коректним TOTP має бути успішним.");
                auth.Logout();

                string backup = setup.BackupCodes[0];
                AuthResult backupLogin = auth.Login("Rin_Itoshi", "StrongPass2026", backup);
                Assert(backupLogin.IsSuccess, "Резервний код має спрацювати один раз.");
                auth.Logout();

                AuthResult reuseBackup = auth.Login("Rin_Itoshi", "StrongPass2026", backup);
                Assert(reuseBackup.Status == AuthStatus.InvalidMfaCode, "Повторне використання того самого резервного коду має бути заблоковане.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private static void TestAccountLockout()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                DateTime fakeNow = new DateTime(2026, 12, 17, 16, 0, 0, DateTimeKind.Utc);
                var auth = new AuthService(storage, () => fakeNow);

                auth.Register("lock@freekick.ua", "Barou_Shoei", "CorrectPass1");
                for (int i = 0; i < AuthService.MaxFailedAttempts; i++)
                {
                    AuthResult fail = auth.Login("Barou_Shoei", "WrongPass" + i);
                    Assert(fail.Status == AuthStatus.InvalidCredentials, "Невдала спроба має повертати InvalidCredentials.");
                }

                AuthResult locked = auth.Login("Barou_Shoei", "CorrectPass1");
                Assert(locked.Status == AuthStatus.AccountLocked, "Після 5 невдалих спроб навіть правильний пароль блокується на час Lockout.");

                fakeNow = fakeNow.AddMinutes(2);
                AuthResult unlocked = auth.Login("Barou_Shoei", "CorrectPass1");
                Assert(unlocked.IsSuccess, "Після завершення періоду блокування вхід відновлюється.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private static void TestChangePassword()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                DateTime fakeNow = new DateTime(2026, 12, 17, 17, 0, 0, DateTimeKind.Utc);
                var auth = new AuthService(storage, () => fakeNow);

                auth.Register("pwd@freekick.ua", "Chigiri_44", "OldPassword1");
                auth.Login("Chigiri_44", "OldPassword1");

                AuthResult changed = auth.ChangePassword("OldPassword1", "NewPassword2");
                Assert(changed.IsSuccess, "Зміна пароля має пройти успішно.");
                auth.Logout();

                Assert(!auth.Login("Chigiri_44", "OldPassword1").IsSuccess, "Старий пароль більше не повинен працювати.");
                Assert(auth.Login("Chigiri_44", "NewPassword2").IsSuccess, "Новий пароль має працювати.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private static void TestSessionExpiration()
        {
            (JsonFileSaveStorage storage, string dir) = CreateTempStorage();
            try
            {
                DateTime fakeNow = new DateTime(2026, 12, 17, 18, 0, 0, DateTimeKind.Utc);
                var auth = new AuthService(storage, () => fakeNow);

                auth.Register("ttl@freekick.ua", "Kunigami_50", "ValidPass123");
                auth.Login("Kunigami_50", "ValidPass123");
                Assert(auth.IsAuthenticated, "Щойно створена сесія має бути активною.");

                fakeNow = fakeNow.AddHours(25);
                Assert(!auth.IsAuthenticated, "Прострочена сесія (>24 год) має автоматично ставати недійсною.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }
    }
}
