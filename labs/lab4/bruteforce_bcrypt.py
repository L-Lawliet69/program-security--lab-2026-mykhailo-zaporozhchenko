# -*- coding: utf-8 -*-
"""
Лабораторна робота №4 (п. 10–13):
Простий скрипт атаки за словником (перебором) на bcrypt (cost=12).
"""

import sys
import time
import bcrypt

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")


def build_dictionary(target_password: str) -> list[str]:
    """Формує словник із 20 кандидатів, де останній (20-й) є правильним."""
    candidates = [
        "123456",
        "password",
        "qwerty123",
        "admin2026",
        "freekick2026",
        "pass: Іваненко",
        "pass: Петренко",
        "pass: Коваленко",
        "pass: Шевченко",
        "pass: Бондаренко",
        "pass: Сидоренко",
        "pass: Ткаченко",
        "pass: Кравченко",
        "pass: Мельник",
        "pass: Бойко",
        "pass: Олійник",
        "pass: Лисенко",
        "pass: Савченко",
        "pass:Zaporozhchenko",
        target_password,  # 20-та (остання) позиція
    ]
    assert len(candidates) == 20
    return candidates


def brute_force_bcrypt(
    target_hash: bytes, algorithm: str, dictionary: list[str]
) -> tuple[str | None, int, float]:
    """Почергово перевіряє кандидатів через bcrypt.checkpw."""
    if algorithm.lower() != "bcrypt":
        raise ValueError(f"Непідтримуваний алгоритм: {algorithm}")
    start = time.perf_counter()
    for idx, candidate in enumerate(dictionary, start=1):
        if bcrypt.checkpw(candidate.encode("utf-8"), target_hash):
            elapsed = time.perf_counter() - start
            return candidate, idx, elapsed
    elapsed = time.perf_counter() - start
    return None, len(dictionary), elapsed


def main() -> None:
    target_password = "pass: Запорожченко"
    # П. 12: Хеш №6 (bcrypt, cost=12)
    hash_6 = (
        sys.argv[1].encode("ascii")
        if len(sys.argv) > 1
        else bcrypt.hashpw(target_password.encode("utf-8"), bcrypt.gensalt(rounds=12))
    )
    algo = sys.argv[2] if len(sys.argv) > 2 else "bcrypt"
    dictionary = build_dictionary(target_password)

    print(f"П. 9. Вхідний рядок: {target_password!r}")
    print(f"П. 12. Хеш №6 ({algo}, cost=12): {hash_6.decode('ascii')}")
    print(f"Розмір словника: {len(dictionary)} позицій (правильний пароль на позиції {len(dictionary)})")

    found, attempts, elapsed = brute_force_bcrypt(hash_6, algo, dictionary)
    print(f"Результат перебору bcrypt: знайдено={found!r} на спробі #{attempts}")
    print(f"Фактичний час виконання (bcrypt cost=12): {elapsed:.6f} с ({elapsed * 1000:.2f} мс)")


if __name__ == "__main__":
    main()
