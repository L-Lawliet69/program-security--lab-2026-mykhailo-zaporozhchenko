# -*- coding: utf-8 -*-
"""
Лабораторна робота №4 (п. 10–13):
Простий скрипт атаки за словником (перебором) на SHA-256.
"""

import hashlib
import sys
import time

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


def brute_force_sha256(
    target_hash: str, algorithm: str, dictionary: list[str]
) -> tuple[str | None, int, float]:
    """Почергово хешує кандидатів (SHA-256) та порівнює з еталонним хешем."""
    if algorithm.lower() not in ("sha256", "sha-256"):
        raise ValueError(f"Непідтримуваний алгоритм: {algorithm}")
    start = time.perf_counter()
    for idx, candidate in enumerate(dictionary, start=1):
        candidate_hash = hashlib.sha256(candidate.encode("utf-8")).hexdigest()
        if candidate_hash == target_hash:
            elapsed = time.perf_counter() - start
            return candidate, idx, elapsed
    elapsed = time.perf_counter() - start
    return None, len(dictionary), elapsed


def main() -> None:
    target_password = "pass: Запорожченко"
    # П. 11: Хеш №5 (SHA-256)
    hash_5 = sys.argv[1] if len(sys.argv) > 1 else hashlib.sha256(target_password.encode("utf-8")).hexdigest()
    algo = sys.argv[2] if len(sys.argv) > 2 else "sha256"
    dictionary = build_dictionary(target_password)

    print(f"П. 9. Вхідний рядок: {target_password!r}")
    print(f"П. 11. Хеш №5 ({algo}): {hash_5}")
    print(f"Розмір словника: {len(dictionary)} позицій (правильний пароль на позиції {len(dictionary)})")

    found, attempts, elapsed = brute_force_sha256(hash_5, algo, dictionary)
    print(f"Результат перебору SHA-256: знайдено={found!r} на спробі #{attempts}")
    print(f"Фактичний час виконання (SHA-256): {elapsed:.6f} с ({elapsed * 1000:.4f} мс)")


if __name__ == "__main__":
    main()
