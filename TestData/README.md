# BSIMS fake test data (#11 CSV import, reused for #12/#13)

All values are generated. Phone numbers are made up (3000xxxx mobile, 1700xxxx fixed line), customer IDs are `TEST-Cxxxx`. No real Batelco data. Most timestamps are 10:00 Bahrain time (30000021 tests a near-midnight case); `MOD_T` is Unix seconds (UTC).
Rows are ordered by `MOD_T`, then `AUDIT_ID` (like the source query). Audit IDs were assigned in time order across all files.

## Excel versions
Each CSV has an `.xlsx` twin with the same rows (numeric columns as number cells, phone numbers as text). On an empty database the `.xlsx` file must give the same results as its CSV. If imported after the CSV, the hash differs, so it is not blocked: every row is counted as a duplicate (good duplicate test). In the Excel bad-rows file, line 12 (only 4 values) reports "required" errors instead of a column-count error, because a worksheet row always has all columns.

## Import order and expected import results

| # | File | Expected result |
|---|---|---|
| 1 | `bsims_test_01_valid.csv` | Completed. Total 94, inserted 94, duplicates 0, failed 0. 17 numbers created. |
| 2 | `bsims_test_01_valid.csv` again | Blocked: same file already imported (hash). |
| 3 | `bsims_test_02_bad_rows.csv` | CompletedWithErrors. Total 14, inserted 3, duplicates 2, failed 9. 1 new number (30000013). |
| 4 | `bsims_test_03_bad_header.csv` | Failed: missing column `PHONE_NUMBER` / `VANITY_CATEGORY`, unknown column `PHONE`. Nothing inserted. |
| 5 | `bsims_test_04_out_of_order.csv` | Completed. Total 6, inserted 6. 30000014 keeps current status UNASSIGNED (older rows). 30000001 changes to ASSIGNED (newer rows). |

Phone normalisation checks in file 1: `97330000008` → `30000008`, `+973 30000011` → `30000011`.

### Bad rows in file 2 (line = CSV line, header is line 1)
| Line | Problem | Expected |
|---|---|---|
| 5 | Same AUDIT_ID as file 1 | Duplicate |
| 6 | AUDIT_ID repeated inside the file | Duplicate |
| 7 | STATE_ID 99 | Error: unknown status |
| 8 | MOD_T `2026-02-05` | Error: not Unix seconds |
| 9 | Empty PHONE_NUMBER | Error: required |
| 10 | IS_BTC_NUMBER `Y` | Error: must be 1 or 0 |
| 11 | BTC_NUM_TYPE 9 | Error: unknown number type |
| 12 | 4 columns | Error: wrong column count |
| 13 | AUDIT_ID `abc` | Error: not a number |
| 14 | Phone `3000001` (7 digits) | Error: must be 8 digits |
| 15 | VANITY_CATEGORY `x` | Error: not a number |

## Scenarios per number (for detection testing in #12/#13)

| Number | Type / pool | History (short) | Expected anomaly |
|---|---|---|---|
| 30000001 | Prepaid, Retail | Normal life; quarantine 95 d → UNASSIGNED; later reassigned (file 4) | None |
| 30000002 | Prepaid, Retail | Quarantine 40 d → UNASSIGNED | QUARANTINE_EARLY_RELEASE (also matches the quarantine SQL) |
| 30000003 | Postpaid | NEW → ASSIGNED directly | INVALID_TRANSITION |
| 30000004 | Postpaid, Web | Quarantine 95 d → RANDOM 30 d → UNASSIGNED | RANDOM_MAX_DAYS |
| 30000005 | Prepaid, Retail | Quarantine 100 d → ASSIGNED to a different customer | QUARANTINE_OWNER_MISMATCH (decide in #13 whether POST_QUARANTINE_STATE also applies to QUARANTINED → ASSIGNED) |
| 30000006 | Prepaid, Retail | Quarantine 15 d → ASSIGNED to the same customer | None (reconnection; check early-release rule does not fire) |
| 17000001 | FlexiFree, Retail | Quarantine 100 d → UNASSIGNED | QUARANTINE_EARLY_RELEASE (FlexiFree = fixed line, 180 d) |
| 17000002 | PSTN, Retail, vanity 2 | Quarantine 190 d → UNASSIGNED | None |
| 30000007 | Prepaid, non-BTC | Port-in, quarantine 35 d → PORT_IN_TERMINATE | None (30 d non-BTC period) |
| 30000008 | Postpaid, Consumer | Port out → QUARANTINED_PORT_OUT 95 d → RANDOM 10 d → UNASSIGNED | None |
| 30000009 | Postpaid, Web | Quarantine 100 d → UNASSIGNED | POST_QUARANTINE_STATE (expected RANDOM) |
| 30000010 | Prepaid, Retail | ASSIGNED → RETURNED (16) → UNASSIGNED | None (excluded status: known limitation) |
| 30000011 | Prepaid, Retail, vanity 6 | NEW → RELEASED → RESERVED → WIP → ASSIGNED | None |
| 30000012 | Prepaid, Web | RANDOM since 1 Sep 2026, still open | RANDOM_MAX_DAYS if open RANDOM periods are checked (decide in #13) |
| 30000014 | Prepaid, Retail | Split across files 1 and 4; quarantine 100 d | None |
| 30000020 | Prepaid, Retail | Quarantined 11 Jun 2025 10:00 → UNASSIGNED 9 Sep 10:00 (calendar day 90) | QUARANTINE_EARLY_RELEASE (boundary, as in the SQL) |
| 30000021 | Prepaid, Retail | Quarantined 11 Jun 2025 23:30 → UNASSIGNED 10 Sep 00:30 Bahrain time (day 91) | None. Would be wrongly flagged if days were counted in UTC (only day 90 in UTC) |
