# Gherkin scan report

| Measure | Value |
|---|---:|
| Files | 34 |
| Features | 34 |
| Rules (`Rule:` blocks) | 1 |
| Scenarios | 132 |
| Scenario outlines | 1 |
| Example rows | 3 |
| Steps | 512 |
| Violations | 188 |
| Violations per 100 scenarios | 142.42 |
| Scenarios with violations | 80 (60.61%) |
| Errors | 12 |
| Warnings | 140 |
| Info | 36 |
| Suppressed | 1 |
| Parse errors | 0 |
| Untagged scenarios | 131 |

## Violations by rule

```mermaid
xychart-beta
    title "Violations by rule"
    x-axis ["GS001", "GS002", "GS003", "GS004", "GS005", "GS006", "GS007", "GS008"]
    y-axis "Violations"
    bar [6, 6, 42, 6, 12, 31, 49, 36]
```

| Rule | Severity | Count | Description |
|---|---|---:|---|
| GS001 | error | 6 | Scenario has no Then. |
| GS002 | error | 6 | Scenario has no When. |
| GS003 | warning | 42 | More than one When action (including And/But after When). |
| GS004 | warning | 6 | Given or When appears after Then. |
| GS005 | warning | 12 | More than 8 steps, excluding Background. |
| GS006 | warning | 31 | UI implementation language (click, button, textbox, dropdown, CSS/XPath selectors). |
| GS007 | warning | 49 | Vague outcome in Then ("works", "correctly", "as expected", "successfully"). |
| GS008 | info | 36 | Near-duplicate scenarios. |

## Worst files

```mermaid
xychart-beta horizontal
    title "Errors + warnings"
    x-axis ["cinema_01.feature", "gym_02.feature", "hotel_04.feature", "library_03.feature", "parcel_04.feature", "shop_05.feature", "cinema_04.feature", "gym_01.feature", "hotel_03.feature", "library_05.feature"]
    y-axis "Errors + warnings"
    bar [13, 13, 13, 13, 13, 13, 8, 8, 8, 8]
```

| File | Errors | Warnings |
|---|---:|---:|
| cinema_01.feature | 2 | 11 |
| gym_02.feature | 2 | 11 |
| hotel_04.feature | 2 | 11 |
| library_03.feature | 2 | 11 |
| parcel_04.feature | 2 | 11 |
| shop_05.feature | 2 | 11 |
| cinema_04.feature | 0 | 8 |
| gym_01.feature | 0 | 8 |
| hotel_03.feature | 0 | 8 |
| library_05.feature | 0 | 8 |

## Steps per scenario

Excluding Background: mean 3.87, median 3, 95th percentile 9, max 9.

```mermaid
xychart-beta
    title "Scenarios by step count"
    x-axis ["0", "1-3", "4-6", "7-8", "9-12", "13+"]
    y-axis "Scenarios"
    bar [0, 77, 43, 0, 12, 0]
```

## Violations by file and rule

| File | GS001 | GS002 | GS003 | GS004 | GS005 | GS006 | GS007 | GS008 | Total |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| cinema_01.feature | 1 | 1 | 3 | 1 | · | 3 | 4 | 5 | 18 |
| library_03.feature | 1 | 1 | 3 | 1 | · | 3 | 4 | 5 | 18 |
| gym_02.feature | 1 | 1 | 3 | 1 | · | 3 | 4 | 1 | 14 |
| hotel_04.feature | 1 | 1 | 3 | 1 | · | 3 | 4 | 1 | 14 |
| parcel_04.feature | 1 | 1 | 3 | 1 | · | 3 | 4 | 1 | 14 |
| shop_05.feature | 1 | 1 | 3 | 1 | · | 3 | 4 | 1 | 14 |
| gym_01.feature | · | · | 2 | · | 1 | 2 | 3 | 5 | 13 |
| hotel_03.feature | · | · | 2 | · | 1 | 2 | 3 | 5 | 13 |
| parcel_02.feature | · | · | 2 | · | 1 | 2 | 3 | 5 | 13 |
| shop_01.feature | · | · | 2 | · | 1 | 2 | 3 | 5 | 13 |
| cinema_04.feature | · | · | 2 | · | 1 | 2 | 3 | 1 | 9 |
| library_05.feature | · | · | 2 | · | 1 | 2 | 3 | 1 | 9 |
| cinema_05.feature | · | · | 1 | · | 1 | · | 1 | · | 3 |
| gym_05.feature | · | · | 1 | · | 1 | · | 1 | · | 3 |
| hotel_02.feature | · | · | 1 | · | 1 | · | 1 | · | 3 |
| library_01.feature | · | · | 1 | · | 1 | · | 1 | · | 3 |
| parcel_03.feature | · | · | 1 | · | 1 | · | 1 | · | 3 |
| shop_03.feature | · | · | 1 | · | 1 | · | 1 | · | 3 |
| museum_01.feature | · | · | · | · | · | 1 | 1 | · | 2 |
| cinema_02.feature | · | · | 1 | · | · | · | · | · | 1 |
| gym_03.feature | · | · | 1 | · | · | · | · | · | 1 |
| hotel_05.feature | · | · | 1 | · | · | · | · | · | 1 |
| library_04.feature | · | · | 1 | · | · | · | · | · | 1 |
| parcel_01.feature | · | · | 1 | · | · | · | · | · | 1 |
| shop_04.feature | · | · | 1 | · | · | · | · | · | 1 |
