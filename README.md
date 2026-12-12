# Sensor ingestion

.NET 8 API. It reads sensor readings and rules from disk, drops bad and duplicate rows, checks the rest against the rules (including `SustainedAbove`), stores the result in SQLite, and raises alerts with a cooldown. Acceptable readings can be grouped into time buckets. Rules are a JSON file, not an API.

The task is in `docs/`. Queues, login, a UI, deployment, and rule editing over HTTP are out of scope and not built.

## Run and test

Needs the .NET 8 SDK.

### Files

Put reading files (`*.jsonl`) in `src/Presentation/DT.SensorIngestion.Api/data/Readings/` and rule files (`*.json`) in `src/Presentation/DT.SensorIngestion.Api/data/Rules/`. The API does not take file paths from the URL or the command line. Those folders are copied next to the exe at build time. File names inside them do not matter. Every matching readings file is read in name order as one stream. Every matching rules file is merged. The same rule id in two files is an error. A missing folder, or a folder with no matching files, is an error.

Config is `src/Presentation/DT.SensorIngestion.Api/configRegistry.json`. The database path there is `data/DB/sensor-ingestion.db` (created on first run), relative to the exe folder.

### Commands

```text
dotnet run --project src/Presentation/DT.SensorIngestion.Api
dotnet test
```

The API is at `http://localhost:5080`.

```text
GET /process
GET /aggregate?device=FAN-03&metric=temperature
GET /aggregate?device=FAN-03&metric=temperature&from=2025-06-01T08:13:00Z&to=2025-06-01T08:14:00Z&bucketSeconds=60
GET /alerts
GET /alerts?device=PUMP-01&metric=temperature&rule=overheating
```

`GET /process` has no parameters. It reads those folders and returns the report as JSON. The same report is written to the log. If a run is already going, the response is 409. A missing folder, an unknown operator, or a bad rules file is 500. The same run also happens once at startup (`processing.runOnStartup`, on by default). If that fails, the error is logged and the API still starts.

I used GET so it is easy to call from a browser. A link preview can also start a run. The run is safe to repeat, so that does not add extra rows.

## Projects

| Project | What it does |
|---|---|
| `DT.SensorIngestion.Domain` | Readings, rules, operators, evaluation, alerts, buckets. No files, no SQLite, no HTTP. |
| `DT.SensorIngestion.Application` | The three use cases, and `ISensorRepo`. |
| `DT.SensorIngestion.Infrastructure` | `SqliteRepo` and the folder loaders. |
| `DT.SensorIngestion.Api` | Config, DI, and the three GET routes. |
| `DT.SensorIngestion.Tests` | xUnit. |

Checking, dedup, rules, alerts, and the acceptable/unacceptable split are in Domain and Application. The API only reads the query string. The repository only writes rows.

I picked SQLite because the duplicate key needs a real unique constraint, and I did not want a database server.

## Bad rows and duplicates

A duplicate is the same `(deviceId, metric, ts, seq)`. The first row wins (file name, then line order). The database does the same with `INSERT OR IGNORE`. The file does not mark a later row as a correction, so last-wins would not help. The same time with a different `seq` is a different reading.

A row is invalid when it is not JSON, `deviceId` or `metric` is blank, `value` is not a number, `seq` is not an integer, or `ts` is not UTC (`Z` or `+00:00`). Extra fields are ignored. A number like -9999 is valid data. It is stored, then a rule can reject it.

Invalid and duplicate rows never reach the rules. They are not "unacceptable". Unacceptable means a stored reading broke a rule.

## Rules

A rule has `id`, `name`, `enabled`, `metric`, optional `deviceId`, `operator`, and the values that operator needs (`threshold`, `min`/`max`, or `durationSeconds`). No `deviceId` means every device with that metric. A disabled rule is loaded and counted, but not run. If no enabled rule applies, the reading is acceptable.

Operators: `GreaterThan`, `GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual`, `Equal`, `Between`, and `SustainedAbove`. `GreaterThan` fires when the value is above the threshold. `Between` fires inside `[min, max]`, including the ends. `Equal` is exact `decimal` equality.

An operator name that is not registered fails the run, including on a disabled rule.

The published rule `overheating-sustained` is unchanged (PUMP-01 temperature above 80 for 30 seconds). On this file it raises no alert, because PUMP-01 peaks at 70.5. I added pressure and vibration rules so the alert path can be seen. Temperature still has only that one sustained rule. The extra limits are demo values, not real limits. They sit near normal values, so many readings are unacceptable (942 of 2103).

To add an operator: implement `IPointOperator` (one reading) or `ISeriesOperator` (a series, returns episodes), add it in `OperatorRegistry.GetAll`, and use the name in `rules.json`. The engine looks up the name. It does not switch on it. A new input is an `IReadingSource`. A new aggregation is an `IAggregator`.

## SustainedAbove

The folder is complete, so I sort and scan. I do not keep state between runs. A live feed would need a different operator.

Each series is sorted by event time, then `seq`, then scanned once. A row that appears early in the file but has a later time is still used. Nothing is dropped for being late.

An episode starts at the first sample above the threshold and ends at the first sample at or below it. Length is `end - start` in event time. 30 seconds counts, including exactly 30. One spike does not. The sample that ends the episode is not part of the peak. The peak is the highest sample that was strictly above. If the series ends while still above, `endTs` is the last sample. Missing samples do not end an episode. I do not guess values between samples.

State is per rule, device, and metric. Two thresholds on one series are two lists.

Every sample inside a long enough episode is unacceptable, even if the cooldown later skips the alert. The cooldown limits alerts, not the classification. A stretch shorter than the duration is not a violation. One reading can break more than one rule, so `rule violations` can be higher than `unacceptable readings`.

## Alerts

One alert per episode, not one per reading. It has the rule id, device, metric, start, end, and peak.

After an alert for a `(rule, device, metric)`, the next episode is a new alert only when its start is more than 5 minutes after the previous alert's end (`processing.alertCooldownMinutes`). A gap of exactly 5 minutes is still skipped. A skipped episode does not become the new "previous" alert, and it does not change the earlier alert.

Alerts are deleted and written again on every run, so a second run does not add a second copy.

`GET /alerts` returns what the last run stored. All filters are optional, so `/alerts` with no query returns every alert. `from` and `to` keep alerts whose start is in `[from, to)`. A bad timestamp is 400.

## Aggregation

`GET /aggregate` needs `device` and `metric`. `from` and `to` are optional and mean `[from, to)`. `bucketSeconds` defaults to 60. Buckets start at `from`, not on the clock. A reading on the start of a bucket is in that bucket. A reading on the end is in the next one. A short last bucket is dropped. Empty buckets are left out.

With no `from`, the first bucket starts at the first acceptable reading. With no `to`, the range includes the bucket that holds the last reading, so device and metric alone return everything. A missing device or metric, a bad timestamp, or a bucket size that is not a positive integer is 400.

Only acceptable readings are used.

N is the number of those readings, B is the number of full buckets in the range, K is how many of those buckets have data. The first version scanned all N readings for every bucket, which is O(B × N), and it cast the bucket count to `int`. It now gives each reading a bucket number in one pass, `(timestamp - from) / bucket size`, using `long` ticks, then sorts the K buckets. That is O(N + K log K). Empty buckets are never visited. Values stay `decimal`. I used LINQ `GroupBy` because it is short. A running-total dictionary would use less memory, and I would switch to that if the list got too big to hold.

## Idempotency and the report

Readings use `INSERT OR IGNORE` on `(device, metric, ts, seq)`. Rule results, both lists, and alerts are deleted and written again in one transaction. Old readings are not deleted. If you remove a file, its rows stay in `readings`, but the next run rewrites the lists without them, so aggregation no longer sees them.

Times are stored as fixed-width UTC text with fractional seconds, so order in the text matches event time. `value` and `peak` are text, because SQLite REAL would change 69.01.

On the shipped files the report is:

```text
total lines read: 2150
parsed readings: 2149
stored readings: 2103
duplicates removed: 38
invalid records rejected: 9
rules loaded: 15
rule evaluations performed: 2341
acceptable readings: 1161
unacceptable readings: 942
rule violations: 2612
alerts generated: 29
```

`rule evaluations performed` is one check per stored reading per point rule that applies, plus one check per series per sustained rule that applies. The same files again give the same numbers and no extra rows.

## Trade-offs

- Sort-then-scan for `SustainedAbove`. Fine for a finished folder. Wrong for a live feed.
- First row wins on duplicates.
- Derived tables are rewritten, not merged.
- Acceptable and unacceptable are stored separately. Aggregation reads one table. Reasons stay in `rule_results`.
- `GET /process` writes. Easy to call, easy to start by accident. Safe to repeat.

## AI

The unit tests were written by AI (Cursor, Grok). Commit messages were generated by AI. This README was corrected and completed by AI.

I also used AI to review the code, find and fix pitfalls, and improve performance. The bucket change from a scan per bucket to one pass over the readings came from that. While work was going on, the AI kept running the tests and watching the codebase for pitfalls and other potential problems.
