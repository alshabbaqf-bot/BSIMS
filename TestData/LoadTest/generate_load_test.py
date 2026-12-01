"""
Generates large fake status-history files for BSIMS load testing (import + detection).

Every number follows one scenario with a known outcome, so the expected anomaly
count per rule is known exactly and written to an expected-results file.
All data is generated: made-up phone numbers (3200xxxx mobile, 1750xxxx fixed line),
customer IDs LOAD-Cxxxxxxx, audit IDs from 950000000.

Usage: python generate_load_test.py <number_count> <output_name>
"""

import csv
import json
import random
import sys
from datetime import datetime, timedelta, timezone

BAHRAIN = timezone(timedelta(hours=3))
HEADER = ["AUDIT_ID", "PHONE_NUMBER", "STATE_ID", "MOD_T", "BTC_NUM_TYPE",
          "BTC_CUSTOMER_ID", "POOL_TYPE", "IS_BTC_NUMBER", "VANITY_CATEGORY"]

# Status ids
NEW, ASSIGNED, QUARANTINED, UNASSIGNED, RELEASED, WORK_IN_PROGRESS = 1, 2, 3, 4, 12, 15
PREPAID, PSTN = 1, 3  # number types: mobile prepaid, fixed-line PSTN

# Scenario shares (must add up to 1.0)
SCENARIOS = [
    ("normal_assignment", 0.40),        # NEW → RELEASED → WIP → ASSIGNED
    ("long_quarantine_mobile", 0.22),   # … → QUARANTINED → UNASSIGNED after 95–200 days
    ("long_quarantine_fixed", 0.08),    # fixed line, after 185–300 days
    ("early_exit_mobile", 0.08),        # mobile, UNASSIGNED after 10–80 days → anomaly
    ("early_exit_fixed", 0.02),         # fixed line, UNASSIGNED after 100–170 days → anomaly
    ("owner_mismatch", 0.05),           # QUARANTINED → ASSIGNED to another customer → anomaly
    ("reconnection", 0.10),             # QUARANTINED → ASSIGNED to the same customer (allowed)
    ("invalid_transition", 0.05),       # NEW → ASSIGNED directly → anomaly
]


def bahrain_daytime(day: datetime, rng: random.Random) -> datetime:
    """A time between 10:00 and 16:00 Bahrain time on the given day (no midnight edge cases)."""
    return day.replace(hour=10, minute=0, second=0) + timedelta(minutes=rng.randint(0, 360))


def build_history(scenario, rng, customer_number):
    """Returns a list of (status, Bahrain time, customer or '') for one number."""
    start_day = datetime(2024, 1, 1, tzinfo=BAHRAIN) + timedelta(days=rng.randint(0, 540))
    customer = f"LOAD-C{customer_number:07d}"
    other_customer = f"LOAD-C{customer_number + 5_000_000:07d}"

    if scenario == "invalid_transition":
        return [(NEW, bahrain_daytime(start_day, rng), ""),
                (ASSIGNED, bahrain_daytime(start_day + timedelta(days=2), rng), customer)]

    # Normal start of life for every other scenario
    history = [
        (NEW, bahrain_daytime(start_day, rng), ""),
        (RELEASED, bahrain_daytime(start_day + timedelta(days=1), rng), ""),
        (WORK_IN_PROGRESS, bahrain_daytime(start_day + timedelta(days=2), rng), ""),
        (ASSIGNED, bahrain_daytime(start_day + timedelta(days=3), rng), customer),
    ]
    if scenario == "normal_assignment":
        return history

    quarantine_day = start_day + timedelta(days=3 + rng.randint(30, 200))
    history.append((QUARANTINED, bahrain_daytime(quarantine_day, rng), customer))

    days_in_quarantine = {
        "long_quarantine_mobile": (95, 200),
        "long_quarantine_fixed": (185, 300),
        "early_exit_mobile": (10, 80),
        "early_exit_fixed": (100, 170),
        "owner_mismatch": (5, 200),
        "reconnection": (5, 200),
    }[scenario]
    exit_day = quarantine_day + timedelta(days=rng.randint(*days_in_quarantine))

    if scenario == "owner_mismatch":
        history.append((ASSIGNED, bahrain_daytime(exit_day, rng), other_customer))
    elif scenario == "reconnection":
        history.append((ASSIGNED, bahrain_daytime(exit_day, rng), customer))
    else:
        history.append((UNASSIGNED, bahrain_daytime(exit_day, rng), ""))
    return history


def main():
    number_count = int(sys.argv[1])
    output_name = sys.argv[2]
    rng = random.Random(20261130)  # fixed seed → the same file every time

    names = [name for name, _ in SCENARIOS]
    weights = [share for _, share in SCENARIOS]
    counts = {name: 0 for name in names}
    rows = []

    for index in range(number_count):
        scenario = rng.choices(names, weights)[0]
        counts[scenario] += 1
        is_fixed = scenario in ("long_quarantine_fixed", "early_exit_fixed")
        phone = (17_500_000 if is_fixed else 32_000_000) + index
        number_type = PSTN if is_fixed else PREPAID

        for status, changed_at, customer in build_history(scenario, rng, index):
            unix_seconds = int(changed_at.astimezone(timezone.utc).timestamp())
            rows.append([unix_seconds, phone, status, number_type, customer])

    # Same order as the other test files: time first, then audit id in time order.
    rows.sort(key=lambda row: (row[0], row[1], row[2]))

    with open(f"{output_name}.csv", "w", newline="", encoding="utf-8") as file:
        writer = csv.writer(file)
        writer.writerow(HEADER)
        for audit_offset, (unix_seconds, phone, status, number_type, customer) in enumerate(rows):
            writer.writerow([950_000_000 + audit_offset, phone, status, unix_seconds,
                             number_type, customer, "Retail", 1, ""])

    expected = {
        "file": f"{output_name}.csv",
        "rows": len(rows),
        "numbers": number_count,
        "scenarios": counts,
        "expected_anomalies": {
            "QUARANTINE_EARLY_EXIT": counts["early_exit_mobile"] + counts["early_exit_fixed"],
            "QUARANTINE_OWNER_MISMATCH": counts["owner_mismatch"],
            "INVALID_TRANSITION": counts["invalid_transition"],
            "RANDOM_MAX_DAYS": 0,
            "POST_QUARANTINE_STATE": "0, or "
                                     f"{counts['owner_mismatch'] + counts['reconnection']} "
                                     "if the rule also checks QUARANTINED → ASSIGNED",
        },
    }
    with open(f"{output_name}_expected.json", "w", encoding="utf-8") as file:
        json.dump(expected, file, indent=2)
    print(json.dumps(expected, indent=2))


if __name__ == "__main__":
    main()
