# DanaTadbir sensor ingestion

.NET 8 web API that reads the `*.jsonl` readings files and the `*.json` rules files from two folders, classifies readings, and raises cooldown-deduplicated sustained alerts. It processes the folders when it starts and again on `GET /process`. Aggregation of the acceptable list and the stored alerts are GET endpoints too. Domain logic does not reference SQLite, the console, or HTTP.

## Run

```text
dotnet run --project src/Presentation/DT.SensorIngestion.Api
```

```text
GET http://localhost:5080/process
GET http://localhost:5080/aggregate?device=FAN-03&metric=temperature&from=2025-06-01T08:13:00Z&to=2025-06-01T08:14:00Z&bucketSeconds=60
GET http://localhost:5080/aggregate?device=FAN-03&metric=temperature
GET http://localhost:5080/alerts
GET http://localhost:5080/alerts?device=PUMP-01&metric=temperature&rule=overheating
```

The API takes no file paths from the query string or the command line, so a caller can start a run but cannot choose which files the server reads. The inputs come from `src/Presentation/DT.SensorIngestion.Api/configRegistry.json`:

- `processing.readingsFolder` and `processing.rulesFolder` are folder names (`readings` and `rules`) relative to the application root, which is the folder of the running exe, the same place `configRegistry.json` is read from. The project copies `src/Presentation/DT.SensorIngestion.Api/data/Readings/*.jsonl` and `.../data/Rules/*.json` into those two folders at build time, so that `data/` folder is the place you edit.
- The app does not care about file names. It reads every `*.jsonl` file in the readings folder, in file name order, as one stream, and merges the rules of every `*.json` file in the rules folder. A rule id used in two files, a missing folder, or a folder with no matching files is an error that names the folder or the files.
- `database.filePath` is relative to the Api project folder (the folder that contains `DT.SensorIngestion.Api.csproj`), e.g. `data/DB/sensor-ingestion.db`. An absolute path is still accepted. When the project file is not nearby (a published layout), the path is resolved against the exe folder instead.
- `processing.runOnStartup` (default `true`) processes both folders once while the API starts. If that run fails, the error is logged and the API keeps serving what is stored. A host setting `Processing:RunOnStartup=false` turns it off.

`GET /process` has no parameters. It runs the same processing and returns the report as JSON (`200`). A run that is already going gives `409`, and a missing folder, an unknown operator, or an invalid rules file gives `500` with the message. Only one run can be active at a time. A GET that writes is a trade-off: it is easy to call from a browser, and a browser or a link preview can also start a run. The run is idempotent, so a repeat does not duplicate rows or alerts.

```text
dotnet test
```

Requires the .NET 8 SDK.

## Projects

| Layer folder | Project | Role |
|---|---|---|
| `src/Core` | `DT.SensorIngestion.Domain` | Readings, rules, operators, classification, aggregation. No I/O. |
| `src/Core` | `DT.SensorIngestion.Application` | `ProcessReadingsUseCase`, `AggregateReadingsUseCase`, and `ISensorRepo`. |
| `src/Infrastructure` | `DT.SensorIngestion.Infrastructure` | `SqliteRepo` (`Microsoft.Data.Sqlite` only), and the readings and rules folder loaders. |
| `src/Presentation` | `DT.SensorIngestion.Api` | The only host. `GET /process`, `GET /aggregate` and `GET /alerts`. `ProcessRunCoordinator` starts every run (startup and `GET /process`) and allows one at a time. It also holds `configRegistry.json`, the typed settings (`Models/`), and `AddRepoOperatorsAndUseCases` (`DependencyInjection/`), which registers the sqlite repo, the operators, the aggregator and the three use cases. Messages and log lines are written in code. |
| `tests` | `DT.SensorIngestion.Tests` | xUnit. |

There is no command line project. An earlier version had one, and its only job (process the files and print the report) is now the startup run and `GET /process`. The report is returned as JSON and also written to the log. There was also a shared presentation project for the config and the registration, used by the CLI and the API. With one host left it had no second user, so I moved it into the Api project.

That is four projects plus the test project. Api depends on Application, Infrastructure, and Domain, because the registration names `SqliteRepo`, the use cases and the operators. Application depends on Domain. Infrastructure implements `ISensorRepo`. Domain depends on nothing outward.

## Why these choices

The task allows the storage engine, architectural style, and language, and prefers C# / .NET 8 or 10. .NET 8 matches that preference and is what this solution targets. SQLite gives the idempotency keys a real unique constraint without a database server. Raw `Microsoft.Data.Sqlite` keeps the repo one concrete class. A generic repository is out of scope. So is a message broker, authentication, a UI, and rule CRUD. Rules change by editing `src/Presentation/DT.SensorIngestion.Api/data/Rules/rules.json`.

Clean Architecture here is the four projects above. The split that matters:

- `IOperator`, with `IPointOperator` and `ISeriesOperator`, exists because a new operator must be addable without editing the evaluation loop.
- `ISensorRepo` exists so the use cases depend on a port, not on SQLite.

The readings come in through `IReadingSource`. The folder implementation is `FolderReadingSource`. Rules are not behind a port: `ProcessRunCoordinator` asks `RulesFolderLoader` for them and passes the list into the use case.

## SOLID

- Each operator class handles one comparison or the sustained scan. The use cases orchestrate. `SqliteRepo` only persists.
- A new operator is a new class registered in `OperatorRegistry.GetAll`. `EvaluationEngine` looks operators up by name. A new input source implements `IReadingSource`. A new aggregation implements `IAggregator`.
- `IOperator` only carries a name. Point operators implement `IPointOperator.EvaluatePoint` and judge one reading. `SustainedAbove` implements `ISeriesOperator.EvaluateSeries` and returns episodes from an ordered series. No operator has to implement a method it does not use, and the engine picks the call by interface type.
- `ISensorRepo` only has the operations the use cases need. It is not `IRepository<T>`.
- Use cases take their ports by constructor. `AddRepoOperatorsAndUseCases` registers `SqliteRepo` as scoped, `TimeBucketAggregator` and the operators as singletons, and the three use cases as scoped. A host setting named `Database:FilePath` overrides the database path in `configRegistry.json`. The API registers the `IProcessLogger` (an adapter over `ILogger`), the run coordinator, and the startup service. API tests replace the `ISensorRepo` registration with a database of their own and switch the startup run off.

## Trade-offs

- **Batch, not streaming.** `SustainedAbove` sorts a series and scans it once. The input is a finished folder, so nothing arrives late and there is no per-series state to keep between calls. A live feed would need a different operator that remembers where each series left off. The cost of the batch version is one sort per series per run, which is fine for about 2,000 rows.
- **First row wins.** A repeat of `(deviceId, metric, ts, seq)` keeps the first row in file-name order. The database does the same with `INSERT OR IGNORE`. Last-wins would only help if the file marked a correction, and it does not. The order is file name, then line order, so two files that both contain the same key are deterministic.
- **Rewrite, don't merge.** Rule results, the acceptable list, the unacceptable list and the alerts are deleted and written again on every run. Merging with the previous run could leave a row behind after a rule or a file was removed. The rewrite is one transaction, so a failure in the middle rolls back. Readings themselves are not deleted. Dropping a file from the folder leaves its old rows in `readings`, but the next run's lists no longer contain them, and aggregation reads the acceptable list.
- **Two stored lists.** Classification builds `AcceptableReadings` and `UnacceptableReadings` and both are stored (`acceptable_readings`, `unacceptable_readings`). Aggregation reads the acceptable table. It does not filter a mixed table at query time. The per-reading reasons stay in `rule_results`, because a reading can break more than one rule.
- **Alerts are filtered in memory.** The cooldown keeps that table small, so the filter stays next to the other query rules instead of in SQL.
- **Operators are a list, not a scan of the assembly.** Adding one is a class plus a line in `OperatorRegistry`. A name that is not in that list fails the run. The engine still does not switch on names.
- **One sqlite connection per scope.** A request and a processing run each get their own. Sharing one connection across requests would not be safe. The operators and the aggregator have no fields, so one shared instance is.
- **Folders are copied next to the exe.** Editing `src/Presentation/DT.SensorIngestion.Api/data/Readings` or `.../data/Rules` is the source. The running app sees the copy made at build time. A stale copy is the thing to check if a change under `data/` does not show up.

## Rule model

A rule has `id`, `name`, `enabled`, `metric`, optional `deviceId`, `operator`, and that operator's parameters (`threshold`, `min`/`max`, or `durationSeconds`). A missing `deviceId` applies to every device that carries the metric. A disabled rule is loaded and counted, and it is not evaluated. If no enabled rule applies, the reading is acceptable. If a rule names an operator that is not in `OperatorRegistry`, the run fails with the rule id and the operator name. It is not skipped. That check covers disabled rules too, so a typo does not wait until the rule is turned on.

Operators are violation predicates. `GreaterThan` fires when the value is greater than the threshold. `Between` fires when the value is inside the inclusive `[min, max]` band. `Equal` is exact `decimal` equality.

Seed rules in `src/Presentation/DT.SensorIngestion.Api/data/Rules/rules.json`:

| id | What it does on this file |
|---|---|
| `overheating-sustained` | Published rule: PUMP-01 temperature above 80 for 30 seconds. It raises no alert. PUMP-01 peaks at 70.5. |
| `temp-spike` | Temperature greater than 80. Marks the single FAN-03 value 1000000. |
| `vibration-sentinel` | Vibration less than -100. Marks -9999 and leaves the mild negative PUMP-01 vibration alone. |
| `negative-pressure` | Pressure less than 0. Marks -3.2. |
| `pump02-hot` | PUMP-02 temperature greater than 74. |
| `disabled-demo` | Present and disabled. |
| `pressure-sustained-high` | Any device: pressure above 5 for 30 seconds. |
| `pressure-sustained-elevated` | Any device: pressure above 8 for 30 seconds. |
| `pressure-sustained-critical` | Any device: pressure above 10 for 20 seconds. |
| `vibration-sustained-high` | Any device: vibration above 3 for 30 seconds. |
| `vibration-sustained-elevated` | Any device: vibration above 4 for 20 seconds. |
| `vibration-sustained-baseline` | Any device: vibration above 1 for 60 seconds. |
| `vibration-sustained-moderate` | Any device: vibration above 2 for 40 seconds. |
| `pressure-sustained-moderate` | Any device: pressure above 6.5 for 20 seconds. |
| `pressure-sustained-watch` | Any device: pressure above 4 for 60 seconds. |

The last eight rules cover pressure and vibration only and were added so the sample file yields alerts (29 on this file). Temperature keeps the published `overheating-sustained` rule as its only sustained rule. The thresholds were chosen from the observed value ranges and are demo values, not engineering limits. Because they sit near the normal operating range, they mark many readings as unacceptable.

## Invalid rows and duplicates

A row is invalid when JSON does not parse, `deviceId` or `metric` is missing or blank, `value` is not a JSON number, `seq` is not an integer, or `ts` is not an explicit UTC timestamp (`Z` or `+00:00`). Unknown fields such as `unit` are ignored. Numeric sentinels stay in the pipeline and fail rules. They are not parse errors.

A duplicate is an equal `(deviceId, metric, ts, seq)`. The first row in the file wins, including when the later row has a different value. The same timestamp with a different `seq` is a different reading. That is why 1000000, -9999, and -3.2 sit beside a normal sample and are both eligible for storage.

Invalid and duplicate rows are rejected before evaluation. They are not unacceptable.

## SustainedAbove

Readings for a series are sorted by event time, then `seq`, then scanned. `seq` is not a clock. A row that appears early in the file with a later timestamp is still used. Nothing is dropped for lateness, because the input is a complete file.

An episode starts at the first sample strictly above the threshold. It ends at the first sample at or below the threshold. Duration is `end - start` in event time. At least 30 seconds, including exactly 30, is a qualifying episode. A single spike is not. The sample equal to the threshold ends the episode and is not part of the peak. Peak is the maximum of the strictly-above samples and is stored on the alert. If the series ends while still above, `endTs` is that series' last timestamp. Missing samples do not end an episode. Crossings are not interpolated.

State is per rule, device, and metric, because two thresholds on one series need two episode lists.

## Alerts and cooldown

`SustainedAbove` returns episodes. Alerts are produced from those episodes. After an alert for a `(rule, device, metric)`, the next qualifying episode becomes another alert only when its start is more than `processing.alertCooldownMinutes` (5) after the previous alert's end. A gap of that long or less suppresses the later alert and does not change the earlier alert's end or peak.

Classification puts every stored reading into one of two lists, acceptable or unacceptable. A sustained episode marks every strictly-above sample unacceptable, including an episode whose alert was suppressed. The sample that ends the episode is not a `SustainedAbove` violation. A stretch shorter than 30 seconds is not one either. Point-rule violations are combined with those episode violations. One reading can violate more than one rule, so `rule violations` can exceed `unacceptable readings`. The two lists are what gets stored, and `GET /aggregate` reads only the acceptable one.

## Aggregation

`GET /aggregate` reads acceptable readings only, for one device and metric. `device` and `metric` are required. `from` and `to` are optional explicit UTC timestamps and select `[from, to)`. `bucketSeconds` is optional and defaults to 60 (`api.defaultBucketSeconds`). Buckets have that size and start at `from`. With an explicit `to` they stop before a partial tail. Without `from` the first bucket starts at the first acceptable reading. Without `to` the last bucket is the one holding the last reading, so `GET /aggregate?device=...&metric=...` returns everything. Empty buckets are omitted. Each bucket has start, count, average, min, and max. A missing `device` or `metric`, a timestamp that is not explicit UTC, or a `bucketSeconds` that is not a positive integer returns 400.

**How `TimeBucketAggregator` works.** Let N be the acceptable readings given to the aggregator, B the number of full buckets in `[from, to)`, and K the number of buckets that hold at least one reading (K is at most N and at most B).

- *Before:* a loop over all B buckets, and for each one a `Where` over all N readings. That is O(B × N) time. A 24 hour range with 60 second buckets and 10,000 readings means 1,440 × 10,000 = 14.4 million checks, and the empty buckets were scanned too. The bucket count was also cast to `int`.
- *Now:* one pass over the readings. Each reading inside the range gets its bucket number from tick arithmetic, `(timestamp - from) / bucketSize` in `long`. The readings are grouped by that number, and the K groups are sorted by bucket number. That is O(N + K log K) time and O(N + K) extra memory (`GroupBy` keeps the grouped readings and a values list per bucket). It is not O(N) overall, because of the sort. The result does not depend on the input order.
- *Empty buckets:* they are never created or visited. The cost depends on N and K, not on B, so a huge range with a few readings is cheap.
- *Boundaries:* the full bucket count is `(to - from) / bucketSize` in ticks, rounded down. The effective end is `from + fullBuckets × bucketSize`, and only readings in `[from, effectiveEnd)` take part. So a reading on a bucket start is in that bucket, a reading on the end belongs to the next one, and the partial tail before `to` is dropped. Readings before `from` are filtered out before the division, because integer division rounds negative values toward zero and would put them in bucket 0.
- *Overflow:* bucket numbers and counts are `long`. All values stay between `from` and `to`, so the sums cannot pass the `DateTimeOffset` range. `DateTimeOffset.MinValue` to `MaxValue` with one second buckets (about 3.2e11 buckets) works.
- *Trade-off:* I chose `GroupBy` over a dictionary of running totals, because it is shorter and easier to read. A running-total dictionary would need O(K) memory instead of O(N + K), and I would take it if the acceptable list became too big to hold in memory. At this size the difference does not matter. Decimal values are summed as `decimal` and not rounded, as before.

`GET /alerts` returns the stored alerts: `ruleId`, `deviceId`, `metric`, `startTs`, `endTs`, and `peak`. No parameter is required, so the bare route returns every alert. `device`, `metric`, and `rule` keep only the matching alerts. `from` and `to` are optional explicit UTC timestamps and keep alerts whose start is in `[from, to)`. A timestamp that is not explicit UTC returns 400.

## Idempotency

Readings use the primary key `(device_id, metric, ts, seq)` and `INSERT OR IGNORE` after first-wins across the merged files. Timestamps are stored in UTC with a fixed seven fractional digits (`yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'`), so a value the parser accepted with fractional seconds is not truncated and a text comparison still follows event time. Rule results, both classification lists and alerts are deleted and rewritten from the current files and rules on every run. Running the same files with the same rules does not add a second reading or a second alert. The report counters describe the files of that run, so they stay the same on the second run. Readings are never deleted: if you remove a file from the readings folder, its rows stay in `readings`, but the next run rewrites the two lists without them, so aggregation no longer sees them.

On the shipped `src/Presentation/DT.SensorIngestion.Api/data/Readings/readings.jsonl` with `.../data/Rules/rules.json` the report is:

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

`rule evaluations performed` counts one evaluation per stored reading per applicable enabled point rule, plus one evaluation per series per applicable enabled sustained rule.

## Adding an operator

1. Add a class that implements `IPointOperator` (one reading at a time) or `ISeriesOperator` (an ordered series).
2. Register it in `OperatorRegistry.GetAll`.
3. Put the operator name and parameters in `rules.json`.

`EvaluationEngine` does not switch on operator names.

## AI disclosure

Implementation was assisted by Cursor Grok, an AI coding agent. Policies in this README were chosen and documented for the walkthrough. The published `overheating-sustained` rule was left unchanged and raises no alert on the sample file. The extra demo sustained rules and their thresholds were chosen by reading the sample data so the alert path can be exercised.
