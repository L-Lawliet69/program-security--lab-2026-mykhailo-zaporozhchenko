# -*- coding: utf-8 -*-
"""
Лабораторна робота №4 (п. 2–8):
Дослідження обмеження функції bcrypt у 72 байти (UTF-8) та попарна перевірка хешів.
"""

import secrets
import string
import sys
import bcrypt

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")


def truncate_72_bytes(text: str) -> bytes:
    """Стандартна поведінка bcrypt (як у CyberChef / OpenBSD): обрізка до 72 байтів."""
    return text.encode("utf-8")[:72]


def main() -> None:
    # П. 2: Формування базового текстового рядка
    raw_base = "2026_КБЗІ-23-1_Запорожченко_5_"
    raw_bytes = raw_base.encode("utf-8")
    print(f"П. 2. Початковий рядок: {raw_base!r}")
    print(f"П. 3. Довжина у символах: {len(raw_base)}, у байтах UTF-8: {len(raw_bytes)}")

    # П. 3: Доповнення символами '_' до 72 байтів
    padding_needed = 72 - len(raw_bytes)
    str_1 = raw_base + ("_" * padding_needed)
    print(f"Додано символів '_': {padding_needed}")
    print(f"Рядок №1 (72 байти): {str_1!r} -> {len(str_1.encode('utf-8'))} байт(ів)")

    # П. 5: Доповнення символом '1' (73 байти)
    str_2 = str_1 + "1"
    print(f"Рядок №2 (+ '1'):     {str_2!r} -> {len(str_2.encode('utf-8'))} байт(ів)")

    # П. 6: Доповнення псевдовипадковими 10 символами (82 байти)
    alphabet = string.ascii_letters + string.digits
    random_suffix = "".join(secrets.choice(alphabet) for _ in range(10))
    str_3 = str_1 + random_suffix
    print(f"Рядок №3 (+ 10 симв.): {str_3!r} -> {len(str_3.encode('utf-8'))} байт(ів) [суфікс: {random_suffix}]")

    # П. 7: Видалення одного '_' з кінця базового рядка (71 байт)
    str_4 = str_1[:-1]
    print(f"Рядок №4 (- '_'):     {str_4!r} -> {len(str_4.encode('utf-8'))} байт(ів)")

    strings = [
        ("Рядок №1 (72 B)", str_1),
        ("Рядок №2 (73 B)", str_2),
        ("Рядок №3 (82 B)", str_3),
        ("Рядок №4 (71 B)", str_4),
    ]

    # Демонстрація захисної поведінки bcrypt 5.x без ручного обрізання
    print("\n--- Поведінка бібліотеки Python bcrypt 5.1.0 без обрізання [:72] ---")
    for name, s in strings:
        try:
            _ = bcrypt.hashpw(s.encode("utf-8"), bcrypt.gensalt(rounds=12))
            print(f"{name}: hashpw без обрізання успішний ({len(s.encode('utf-8'))} B)")
        except ValueError as exc:
            print(f"{name}: ValueError -> {exc}")

    # П. 4–7: Генерація хешів №1–№4 (класична поведінка bcrypt / CyberChef.IO з 72-байтовим лімітом)
    hashes = []
    print("\n--- Згенеровані хеші (стандартний 72-байтовий ліміт bcrypt / CyberChef.IO) ---")
    for idx, (name, s) in enumerate(strings, start=1):
        h = bcrypt.hashpw(truncate_72_bytes(s), bcrypt.gensalt(rounds=12))
        hashes.append((f"Хеш №{idx}", h))
        print(f"Хеш №{idx} (від {name}): {h.decode('ascii')}")

    # П. 8: Попарна перевірка всіх 4 хешів проти всіх 4 рядків (16 пар)
    print("\n--- Матриця попарної перевірки bcrypt.checkpw (4x4 = 16 пар) ---")
    header = f"{'Рядок \\ Хеш':<18} | " + " | ".join(f"{h_name:<10}" for h_name, _ in hashes)
    print(header)
    print("-" * len(header))
    for s_name, s in strings:
        row_cells = []
        s_72 = truncate_72_bytes(s)
        for _, h in hashes:
            ok = bcrypt.checkpw(s_72, h)
            row_cells.append(f"{'TRUE' if ok else 'false':<10}")
        print(f"{s_name:<18} | " + " | ".join(row_cells))


if __name__ == "__main__":
    main()
