> Исторический документ. Финальные изменения: [final-review.md](final-review.md); текущая матрица: [requirements-final.md](requirements-final.md); проверенные результаты: [validation.md](validation.md).

> Исторический аудит от 23.10.2026. После рефакторинга 24.11.2026 структура кода, feature flags, агрегация и доставка/тестирование SignalR изменены. Актуальное описание — в refactoring.md, результаты — в validation.md.

# Проверка соответствия требованиям курса — 23.10.2026

Основная архитектура и бизнес-сценарии реализованы. Полное соответствие всем обязательным пунктам пока не подтверждено: отсутствуют прикладные feature flags, не завершена демонстрация трассировки через SignalR, не подключён внешний CI/CD, не проверен полный ELK. Дополнительно выявлены ограничения согласованности уведомлений и повторных попыток Jobs.

Проверка основана на исходном коде, конфигурации, повторной сборке и тестах, текущем состоянии Docker/minikube/Prometheus/Jaeger и сохранённых отчётах. Код приложения не изменялся. Процент соответствия не рассчитывался: в регламенте нет весов критериев, а отсутствие обязательного пункта нельзя компенсировать другими функциями.

## Свежие проверки

- Release-сборка текущего решения: успешно, 0 ошибок, 0 предупреждений.
- Повторный запуск тестов: 57 passed, 0 failed, 0 skipped, длительность выполнения тестов 47 секунд. Использованы существующие Release-сборки; последующая сборка актуальных исходников также успешна.
- В наборе 47 unit-cases и 10 интеграционных сценариев с настоящими PostgreSQL и RabbitMQ в Testcontainers.
- Сайт: /health/live и /health/ready — HTTP 200.
- Docker: API, Worker, Realtime, Web, PostgreSQL, RabbitMQ, Prometheus и Jaeger запущены.
- minikube: все 8 Pod — Running, 1/1 Ready.
- Prometheus: API, Worker, Realtime, RabbitMQ — все четыре targets UP.
- В Prometheus найдены tasks_pending_total, job_duration_seconds_count, http_server_request_duration_seconds_count и rabbitmq_queue_messages.
- Jaeger содержит сервисы pulseforms-api, pulseforms-worker, pulseforms-realtime.
- Сохранённый пример Jaeger содержит две трассы и 128 spans с этими тремя сервисами.

Ранее сохранённые результаты, не пересчитывавшиеся в этом аудите: покрытие Domain — 94,17% строк / 85,26% ветвей; frontend — 2 теста, успешные build/lint; реальные Compose/Kubernetes smoke-сценарии. Покрытие 94,17% относится исключительно к PulseForms.Domain, а не ко всему backend.

## Матрица требований

«Выполнено» означает, что реализация найдена и есть соответствующие локальные доказательства. «Частично» означает неполную реализацию или проверку. Внешние настройки GitHub невозможно подтвердить одним наличием YAML.

| Требование | Статус | Основание / предел проверки |
| --- | --- | --- |
| C#, ASP.NET Core | Выполнено | Три backend-приложения на .NET 10, общая конфигурация сборки |
| Не менее трёх микросервисов | Выполнено | API, Worker, Realtime — отдельные процессы/контейнеры, свои DbContext и базы в рабочем стенде |
| Docker и Kubernetes | Выполнено | Общий параметризованный Dockerfile для backend, отдельный для web, манифесты; работающий Compose и minikube |
| Деплой в minikube | Выполнено | 8 Ready Pod; сохранён реальный smoke test. Яндекс Облако опционально и не реализовано |
| RabbitMQ + MassTransit | Выполнено | Реальный брокер, publisher/consumer, EF outbox/inbox, интеграционные тесты |
| WebAPI CRUD и события | Выполнено | Создание/чтение/редактирование/архивация опросов, SurveyChanged; удаление мягкое |
| Аутентификация и авторизация | Выполнено | Логин/пароль, хеширование, JWT в HttpOnly cookie, проверки владельца, роль Admin, авторизация Hub |
| Worker: очередь и периодические задачи | Выполнено | Consumer, периодические отчёты, команды закрытия по дедлайну |
| Worker: idempotency и lease | Выполнено с оговоркой | EventId, inbox/outbox, SKIP LOCKED, LeaseId/LeaseUntil, тест двух исполнителей; повторное открытие Failed требует уточнения политики |
| SignalR уведомления | Выполнено с оговоркой | Авторизованный Hub, клиент, reconnect, постоянный inbox. Доставка best effort; согласованность с коммитом см. ниже |
| HTTP 0.0.0.0:80 | Выполнено | Dockerfile, env Compose/K8s для всех трёх backend-сервисов |
| Health/readiness | Выполнено | /health/live, /health/ready, проверка БД/брокера, K8s probes |
| Env-конфигурация DB/MQ/telemetry | Выполнено | ConnectionStrings__, RabbitMq__, OTEL_* и envFrom/Secret refs |
| Feature flags через env | Не выполнено в прикладной части | Нет прикладных переключателей функций; Database__ApplyMigrations — инфраструктурный параметр |
| Секреты вне репозитория | Подготовлено корректно | Генерация .env, .gitignore/.dockerignore, K8s Secret refs, CI secret. Фактической истории Git нет, проверка утечек в истории невозможна |
| Serilog JSON stdout | Выполнено | RenderedCompactJsonFormatter; единая настройка трёх сервисов |
| correlationId и traceId | Частично | Есть поля в HTTP/consumer логах, но HTTP X-Correlation-ID явно не переносится в сообщения RabbitMQ; для фоновых задач нет единого логирующего scope |
| ELK | Частично | Compose-профиль и Filebeat/Logstash конфигурации есть, полный цикл не запускался; полного ELK/агента в K8s-манифестах нет |
| Prometheus /metrics | Выполнено | Экспортер в каждом backend, четыре живых targets |
| Все перечисленные метрики | Выполнено | HTTP duration/status, queue messages, job duration/errors, tasks_pending_total; success/error можно считать по HTTP status |
| OpenTelemetry → Jaeger | Выполнено | HTTP, MassTransit, Npgsql и собственный ActivitySource, реальные трассы |
| Propagation HTTP → RabbitMQ → Worker → DB | Выполнено локально | Сохранены реальные spans. Outbox может создавать отдельную связанную трассу, не гарантируется один непрерывный parent chain |
| Propagation через SignalR | Частично | В сообщении есть traceParent, но frontend его не использует, нет отдельного подтверждения send/receive spans |
| Users, Jobs, Events и индексы | Выполнено | API Users, Worker Jobs/Events; индексы в моделях/миграциях и архитектурном отчёте |
| Транзакции, state management | Выполнено | Транзакции, row locks, Version, уникальные индексы, Status/Attempts/LastUpdated/lease; outbox атомарен с изменениями БД |
| Топология exchange/queue в README | Выполнено | Таблица трёх контрактов и очередей, описание MassTransit bindings |
| Retry, DLQ, poison messages | Выполнено | Retry 0,5 / 2 / 5 секунд, затем _error; poison-message интеграционный тест. Используется очередь ошибок MassTransit |
| CI: build/test/lint/static analysis | Частично | Workflow содержит все стадии; локальные проверки пройдены, внешнего GitHub Actions run нет |
| Каждый PR проходит CI | Не подтверждено | Локальная папка не Git-репозиторий; удалённый репозиторий и обязательные проверки перед merge не подключены |
| CD build → push → apply K8s | Частично | Workflow подготовлен для ручного запуска и self-hosted runner; публикация в GHCR и CD из GitHub не выполнены |
| CI/K8s Secrets | Подготовлено | Манифесты и workflow используют Secret; CI environment/runner ещё нужно настроить |
| Документация и скрипты | Выполнено | README, architecture/deployment/validation, init/start/check/deploy/smoke |
| Unit >60% бизнес-логики | Выполнено для Domain | 94,17% строк Domain по сохранённому отчёту; бизнес-ветви в API/Worker/Realtime этим процентом не охвачены |
| Integration REST/БД/MQ | Выполнено | 10 сценариев, реальные PostgreSQL/RabbitMQ; повторный прогон прошёл |
| Тесты каждого сервиса | Частично при строгой трактовке | Worker/Realtime consumer участвуют в integration, но нет отдельных unit-наборов для каждого сервиса и настоящего SignalR client integration test |
| E2E до SignalR | Не реализовано полностью, опционально | Проверяется сохранённое уведомление, не получение его по WebSocket |
| Валидация и global exception middleware | Выполнено | Domain validation, ограничения файлов/запросов, ProblemDetails без внутренних деталей |
| Rate limiting | Реализовано, опционально | ASP.NET Core и Nginx; backend за proxy видит общий IP, что ограничивает применимость per-IP политики |

## Конкретные пробелы

### 1. CI/CD ещё не подключён

[Workflow](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/.github/workflows/ci.yml:1) содержит build, test, lint, Docker build/push и deploy. Однако исходники пока не находятся в Git-репозитории, успешных запусков GitHub Actions нет. Для завершения нужны удалённый репозиторий, required checks перед merge, runner pulseforms-minikube, environment course-demo и PULSEFORMS_ENV. После настройки нужен успешный запуск полного pipeline с публикацией и развёртыванием.

### 2. ELK пока подтверждён только конфигурацией

[Compose](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/compose.yaml) и [Filebeat](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/infra/observability/filebeat-compose.yml) описывают цепочку до Logstash/Elasticsearch. Нужен запуск и поиск реального события Serilog в Kibana с service, correlationId и traceId. При требовании единого Kubernetes-стенда дополнительно нужен deployment ELK либо подключение к отдельному ELK и развёрнутый агент, а не только пример его конфигурации.

### 3. Незавершённая сквозная наблюдаемость

В [HTTP middleware](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Infrastructure/ServiceDefaults.cs:148) correlationId берётся из заголовка. В [consumer filter](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Infrastructure/CorrelationFilter.cs:11) выбираются идентификаторы MassTransit. Явного переноса HTTP correlationId при publish нет. traceId и correlationId — разные идентификаторы: работающие OTel-трассы не доказывают единый correlationId.

В [SignalR send](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Realtime/Program.cs:83) добавлен traceParent. [Браузерный обработчик](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/web/src/main.tsx:63) его не обрабатывает. Для демонстрации нужны осмысленные send/receive spans с переданным контекстом и соответствующий пример трассы.

### 4. Нет прикладных feature flags

В env есть параметры инфраструктуры и миграций, но нет проверяемого переключателя прикладной функции. Достаточно добавить небольшой реальный переключатель, например доступности загрузки файлов, с чтением из env и проверкой в соответствующем endpoint.

### 5. Ограничена проверка SignalR

[Интеграционная fixture](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/tests/PulseForms.Tests/IntegrationTests.cs:66) запускает Realtime consumer, но не подключает клиент к Hub и не проверяет получение события через транспорт SignalR. Успех проверки записи Notifications подтверждает inbox, а не WebSocket-доставку. Сквозной E2E необязателен по регламенту, однако отдельный SignalR integration test даст доказательство работы третьего сервиса.

## Замечания по качеству реализации

### Уведомление SignalR отправляется до окончательного коммита

В [NotificationConsumer](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Realtime/Program.cs:81) SaveChanges идёт перед SendAsync, но внешней транзакцией владеет consumer outbox. Она коммитится после завершения consumer. Поэтому браузер может увидеть уведомление до коммита; при последующем rollback сообщение исчезнет из БД, а при повторе возможен повторный toast. Это не отменяет рабочую реализацию SignalR, но ограничивает согласованность при сбое. Нужен отдельно зафиксированный этап доставки из сохранённого inbox/outbox либо явно оформленная семантика best effort с обработкой повторов.

### Лимит попыток Jobs не окончателен

В [Schedule](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Worker/SurveyChangedConsumer.cs:44) новое событие опроса может перевести Failed в Pending и сбросить Attempts. Для Close сброс происходит при каждом подходящем новом событии. Поэтому утверждение «после пяти неудач задача окончательно Failed» неверно без оговорки. Следует отделить обычные новые голоса от намеренного перезапуска завершившейся ошибкой задачи либо явно описать эту политику и проверить её тестом.

### Дополнительные ограничения вне обязательного минимума

- Обновление от 15 декабря: две реплики Realtime получают уведомления через отдельные временные очереди RabbitMQ (см. deployment.md).
- Агрегация результатов загружает ответы в память; для больших опросов нужна серверная агрегация/пагинация.
- JWT не отзывается на сервере при logout, только удаляется cookie.
- Вложения ограничены по размеру и расширению; антивирусная проверка не реализована.
- Backup/restore, высокая доступность и нагрузочная устойчивость не проверялись.

Это не самостоятельные причины незачёта по приведённому регламенту. Они ограничивают заявление о готовности к публичной промышленной эксплуатации.

## Порядок завершения перед сдачей

1. Подключить репозиторий и выполнить полный GitHub Actions pipeline с deploy.
2. Запустить ELK и сохранить пример реального лога.
3. Добавить прикладной feature flag, единый correlationId и закончить демонстрацию trace context через SignalR.
4. Добавить SignalR integration test; определить и проверить поведение Failed Jobs и уведомлений при rollback.
5. Обновить доказательства и предъявить исходные отчёты, не выдавая конфигурацию за выполненный запуск.

Основные доказательства: [предыдущий отчёт проверок](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/docs/validation.md), [отчёт покрытия](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/docs/evidence/coverage.cobertura.xml), [Kubernetes smoke](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/docs/evidence/kubernetes-smoke.json), [Jaeger trace](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/docs/evidence/worker-traces.json).
