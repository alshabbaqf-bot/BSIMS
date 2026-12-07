# BSIMS load-test data (fake, generated)

Two large CSV files for testing import speed, detection speed and detection accuracy at scale.
All values are generated: made-up phone numbers (`3200xxxx` mobile, `1750xxxx` fixed line),
customer IDs `LOAD-Cxxxxxxx`, audit IDs from `950000000`. They do not overlap with the
numbers or audit IDs in the other TestData files.

| File | Rows | Numbers | Size |
|---|---|---|---|
| `bsims_load_100k.csv` | 99,868 | 20,000 | ~5 MB |
| `bsims_load_1m.csv` | 999,878 | 200,000 | ~51 MB |

Rows are ordered by `MOD_T`, then `AUDIT_ID`. All times are between 10:00 and 16:00 Bahrain time
(no midnight edge cases; those are covered by 30000020 / 30000021 in the main test file).
Every number is BTC, pool `Retail`, non-vanity; mobile numbers are Prepaid (type 1), fixed-line numbers PSTN (type 3).

## Scenarios (each number follows exactly one)

| Scenario | History | Expected anomaly |
|---|---|---|
| Normal assignment | NEW → RELEASED → WORK_IN_PROGRESS → ASSIGNED | none |
| Long quarantine, mobile | … → ASSIGNED → QUARANTINED → UNASSIGNED after 95–200 days | none |
| Long quarantine, fixed line | the same, after 185–300 days | none |
| Early exit, mobile | the same, after 10–80 days | Early exit from quarantine |
| Early exit, fixed line | the same, after 100–170 days | Early exit from quarantine |
| Owner mismatch | … → QUARANTINED → ASSIGNED to another customer | Quarantined number assigned to another customer |
| Reconnection | … → QUARANTINED → ASSIGNED to the same customer | none |
| Invalid transition | NEW → ASSIGNED directly | Invalid status transition |

## Expected results (on a database without these numbers)

| | `bsims_load_100k.csv` | `bsims_load_1m.csv` |
|---|---|---|
| Import | Completed, 99,868 / 99,868 / 0 / 0, 20,000 numbers | Completed, 999,878 / 999,878 / 0 / 0, 200,000 numbers |
| Early exit from quarantine | 1,998 | 19,886 |
| Quarantined number assigned to another customer | 1,009 | 9,918 |
| Invalid status transition | 1,066 | 10,077 |
| Too long in RANDOM | 0 (no RANDOM rows) | 0 |
| Wrong state after quarantine | 0, or 3,043 if the rule also checks QUARANTINED → ASSIGNED | 0, or 29,932 |
| **Total new anomalies** (first three rules) | **4,073** | **39,881** |

Counts were checked twice: by the generator (from the scenarios) and by an independent script
that re-read the CSV and applied the rules (day-1 quarantine counting in Bahrain calendar days,
allowed transitions, customer comparison).

If the database already contains the main TestData, detection also reports those anomalies as
"already known"; the new-anomaly count for the load file stays as above.

## Notes
- Record the import time and the detection time for each file (evidence for the performance requirements).
- The 1M file is about half of the 100 MB upload limit.
- Running detection a second time must give 0 new anomalies (deduplication at scale).
- The CSV files are not committed to Git (too large; GitHub warns above 50 MB). `generate_load_test.py`
  recreates exactly the same files (fixed random seed): `python3 generate_load_test.py 20000 bsims_load_100k`
  and `python3 generate_load_test.py 200000 bsims_load_1m`.
