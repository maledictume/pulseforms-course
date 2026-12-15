# Соответствие регламенту: финальная версия

Проверка с 15 декабря: в minikube по две реплики API, Worker и Realtime. Запуск на Windows: `MINIKUBE.cmd`, проверка: `kubectl --context pulseforms -n pulseforms get deploy,pods`. Доставка SignalR между экземплярами и результаты проверки описаны в [deployment.md](deployment.md) и [validation.md](validation.md).

Реализация рассчитана на локальную сдачу курса с Docker/minikube. Здесь перечислены обязательные пункты и конкретные места проверки. Численные результаты и пределы проверки — [validation.md](validation.md).

| Требование | Что реализовано / где смотреть |
| --- | --- |
| C# / ASP.NET Core, минимум 3 сервиса | `Api`, `Worker`, `Realtime`: отдельные процессы, Docker images, Deployment/Service, DbContext и базы PostgreSQL |
| REST CRUD и аутентификация | Восемь API controllers; Application services; JWT bearer и HttpOnly session cookie, хеширование паролей, проверка владельца |
| Worker, периодические задачи | SurveyChangedConsumer, JobScheduler/JobRunner/JobExecutor, Close/Report handlers; status, attempts, lastUpdated, lease owner/expiry, блокировки строк |
| Idempotency | MassTransit inbox/outbox, EventId/уникальные ограничения, атомарные изменения и leased Jobs; тесты повторной и конкурентной обработки |
| SignalR | Авторизованный Hub, постоянный inbox, durable delivery, retry и клиентское подтверждение; контекст traceparent в payload |
| БД и индексы | Users/API, Jobs/Worker, EventLog/Worker, Notifications/Realtime; EF migrations; индексы и владение данными описаны в architecture.md |
| RabbitMQ + MassTransit | События создания/изменения, закрытие опроса и NotificationReady; retry 0,5/2/5 секунд, error/skipped queues, poison-message isolation; топология в README |
| Env, secrets, feature flags | DB/MQ/telemetry/PublicOrigin/Features__FileUploads из env; `.env` исключён, K8s Secret и GitHub encrypted secret |
| Контейнеры и K8s | Dockerfile и kustomize; minikube; HTTP `0.0.0.0:80`, probes `/health/live`, `/health/ready`, ресурсы, PVC |
| Логи → ELK | Serilog JSON stdout с service/correlationId/traceId; Filebeat → Logstash → Elasticsearch → Kibana; живое доказательство поиска в evidence |
| Prometheus | `/metrics` у трёх сервисов, HTTP duration/status, Jobs duration/pending, RabbitMQ queue metrics; конфигурации Compose/K8s |
| OpenTelemetry → Jaeger | ASP.NET/HttpClient/MassTransit/Npgsql, trace context в RabbitMQ и SignalR; сохранён живой пример API → Worker → DB и receipt |
| CI | PR/main: locked restore, Release build с анализаторами и warnings-as-errors, 78 backend tests, coverage gate >60%, C# whitespace, frontend lint/4 tests/build, четыре Docker builds |
| CD | GHCR SHA tags → выделенный Windows self-hosted runner → image preload → apply kustomize → rollout → настоящий smoke-сценарий; manual deploy на main |
| Unit и integration | Реальные PostgreSQL/RabbitMQ в Testcontainers, REST + consumers + Jobs + SignalR; Domain 94,64% строк |
| Валидация и ошибки | Domain/DTO validation; общий middleware Problem Details; 401/403/404 и контроль владельца; ограничение частоты запросов |
| Локальный запуск | `START.cmd` / `scripts/start.ps1`; Compose fallback; `.env` сохраняется; `-Build` для пересборки; инструкции README/deployment.md |

Яндекс Облако и E2E формально опциональны: облако не используется, E2E API/Worker/DB/SignalR выполнен. ELK проверен в Compose, дополнительный K8s overlay проверен server dry-run. Полный внешний pipeline и фактический CD подтверждены успешным [запуском Actions](https://github.com/maledictume/pulseforms-course/actions/runs/47896651282), включая post-deploy smoke. Защита main требует PR и всех пяти CI checks.
