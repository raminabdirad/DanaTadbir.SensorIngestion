# DanaTadbir sensor ingestion

.NET 8 CLI that reads `readings.jsonl`, loads seed rules from `rules.json`, classifies readings, and raises cooldown-deduplicated sustained alerts. Aggregation of acceptable readings is a GET endpoint. Domain logic does not reference SQLite, the console, or HTTP.

## Run

```text
dotnet run --project src/Presentation/DT.SensorIngestion.Cli
dotnet run --project src/Presentation/DT.SensorIngestion.Api
```

```text
GET http://localhost:5080/aggregate?device=FAN-03&metric=temperature&from=2025-06-01T08:13:00Z&to=2025-06-01T08:14:00Z&bucketSeconds=60
GET http://localhost:5080/aggregate?device=FAN-03&metric=temperature
GET http://localhost:5080/alerts
GET http://localhost:5080/alerts?device=PUMP-01&metric=temperature&rule=overheating
```

The CLI and the API take no paths from the command line or the query string. Every path comes from `src/Presentation/DT.SensorIngestion.Presentation.Common/configRegistry.json` as an absolute path: `processing.readingsPath`, `processing.rulesPath` and `database.filePath`. They point into the `data/` folder at the solution root: `data/Readings/readings.jsonl`, `data/Rules/rules.json`, and `data/DB/sensor-ingestion.db` (created on the first run). The CLI and the API therefore share one database. The CLI rejects any argument. The loader rejects a relative path. The paths in the shipped file match this checkout (`D:/DanaTadbir.SensorIngestion`), so edit them if the repository lives elsewhere.

```text
dotnet test
```

Requires the .NET 8 SDK.

## Projects

| Layer folder | Project | Role |
|---|---|---|
| `src/Core` | `DT.SensorIngestion.Domain` | Readings, rules, operators, classification, aggregation. No I/O. |
| `src/Core` | `DT.SensorIngestion.Application` | `ProcessReadingsUseCase`, `AggregateReadingsUseCase`, and `ISensorRepo`. |
| `src/Infrastructure` | `DT.SensorIngestion.Infrastructure` | `SqliteRepo` (`Microsoft.Data.Sqlite` only) and the rules file loader. |
| `src/Presentation` | `DT.SensorIngestion.Presentation.Common` | `configRegistry.json`, the typed settings, and `AddSensorIngestion`, the registration both hosts call. Messages and log lines are written in code. |
| `src/Presentation` | `DT.SensorIngestion.Cli` | Composition root for processing. Adds the console logger and `ProcessReadingsUseCase` on top of the shared registration. |
| `src/Presentation` | `DT.SensorIngestion.Api` | `GET /aggregate` and `GET /alerts`. Resolves the query use cases from the host container. |
| `tests` | `DT.SensorIngestion.Tests` | xUnit. |

Cli and Api depend on Application, Infrastructure, and Presentation.Common. Presentation.Common references Application and Infrastructure as well, because `AddSensorIngestion` names `SqliteRepo` and the use cases. Application depends on Domain. Infrastructure implements `ISensorRepo`. Domain depends on nothing outward.

## Why these choices

The task allows the storage engine, architectural style, and language, and prefers C# / .NET 8 or 10. .NET 8 matches that preference and is what this solution targets. SQLite gives the idempotency keys a real unique constraint without a database server. Raw `Microsoft.Data.Sqlite` keeps the repo one concrete class. A generic repository is out of scope. So is a message broker, authentication, a UI, and rule CRUD. Rules change by editing `data/Rules/rules.json`.

Clean Architecture here is six projects and two interfaces:

- `IOperator`, with `IPointOperator` and `ISeriesOperator`, exists because a new operator must be addable without editing the evaluation loop.
- `ISensorRepo` exists so the use cases depend on a port, not on SQLite.

There is no port for the file system. The CLI reads `readings.jsonl` and asks `RulesFileLoader` for rules, then passes those values into the use case.

## SOLID

- Each operator class handles one comparison or the sustained scan. The use cases orchestrate. `SqliteRepo` only persists.
- A new operator is a new class registered in `OperatorRegistry.GetAll`. `EvaluationEngine` looks operators up by name. A new input source implements `IReadingSource`. A new aggregation implements `IAggregator`.
- `IOperator` only carries a name. Point operators implement `IPointOperator.EvaluatePoint` and judge one reading. `SustainedAbove` implements `ISeriesOperator.EvaluateSeries` and returns episodes from an ordered series. No operator has to implement a method it does not use, and the engine picks the call by interface type.
- `ISensorRepo` only has the operations the use cases need. It is not `IRepository<T>`.
- Use cases take their ports by constructor. `AddSensorIngestion` registers `SqliteRepo` as scoped, `TimeBucketAggregator` and the operators as singletons, and the two query use cases as scoped. A host setting named `Database:FilePath` overrides the database path in `configRegistry.json`. The CLI registers `ConsoleProcessLogger` and `ProcessReadingsUseCase` itself, because processing is not an API service. API tests replace the `ISensorRepo` registration with a database of their own.

## Rule model

A rule has `id`, `name`, `enabled`, `metric`, optional `deviceId`, `operator`, and that operator's parameters (`threshold`, `min`/`max`, or `durationSeconds`). A missing `deviceId` applies to every device that carries the metric. A disabled rule is loaded and counted, and it is not evaluated. If no enabled rule applies, the reading is acceptable.

Operators are violation predicates. `GreaterThan` fires when the value is greater than the threshold. `Between` fires when the value is inside the inclusive `[min, max]` band. `Equal` is exact `decimal` equality.

Seed rules in `data/Rules/rules.json`:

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

Classification still marks every strictly-above sample inside a qualifying episode, including an episode whose alert was suppressed. The sample that ends the episode is not a `SustainedAbove` violation. A stretch shorter than 30 seconds is not one either. Point-rule violations are combined with those episode violations. One reading can violate more than one rule, so `rule violations` can exceed `unacceptable readings`.

## Aggregation

`GET /aggregate` reads acceptable readings only, for one device and metric. `device` and `metric` are required. `from` and `to` are optional explicit UTC timestamps and select `[from, to)`. `bucketSeconds` is optional and defaults to 60 (`api.defaultBucketSeconds`). Buckets have that size and start at `from`. With an explicit `to` they stop before a partial tail. Without `from` the first bucket starts at the first acceptable reading. Without `to` the last bucket is the one holding the last reading, so `GET /aggregate?device=...&metric=...` returns everything. Empty buckets are omitted. Each bucket has start, count, average, min, and max. A missing `device` or `metric`, a timestamp that is not explicit UTC, or a `bucketSeconds` that is not a positive integer returns 400.

`GET /alerts` returns the stored alerts: `ruleId`, `deviceId`, `metric`, `startTs`, `endTs`, and `peak`. No parameter is required, so the bare route returns every alert. `device`, `metric`, and `rule` keep only the matching alerts. `from` and `to` are optional explicit UTC timestamps and keep alerts whose start is in `[from, to)`. A timestamp that is not explicit UTC returns 400.

## Idempotency

Readings use the primary key `(device_id, metric, ts, seq)` and `INSERT OR IGNORE` after within-file first-wins. Timestamps are stored in UTC with a fixed seven fractional digits (`yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'`), so a value the parser accepted with fractional seconds is not truncated and a text comparison still follows event time. Rule results and alerts are deleted and rewritten from the current file and rules on every `process`. Running the same file with the same rules does not add a second reading or a second alert. The printed counters describe that file, so they stay the same on the second run.

On `data/Readings/readings.jsonl` with `data/Rules/rules.json` the report is:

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
