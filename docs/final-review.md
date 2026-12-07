# Code-review и доработка после прошлого спринта

Проверка проведена по code-review skill и локальному графу Graphify с подтверждением выводов исходниками, тестами и работающим стендом.

| Найденная проблема | Изменение | Проверка |
| --- | --- | --- |
| Nginx отвечал SPA-страницей 200 на readiness | `/health/ready` проксируется к настоящему API health check | Readiness обновлённого Compose и smoke |
| RabbitMQ перезапускался от тяжёлой exec-liveness, а Degraded давал readiness 200 | TCP probes, ограничение Erlang schedulers, HTTP 503 при Degraded, 5-секундные HTTP probes | Regression: ready=503 / live=200; реальный rollout и post-deploy smoke |
| Неудачный первоначальный старт SignalR оставлял вкладку без подписки | Повтор подключения каждые 5 секунд, отмена при размонтировании | TypeScript build; транспорт проверен E2E |
| CorrelationId терялся на границах очереди и отложенных задач | `OperationContext`, publish/consume filters, OperationId в контрактах, сохранение контекста доставки | Unit и интеграционный сценарий; одинаковые идентификаторы в живой трассе |
| Отправка на Hub не давала доказательства получения клиентом | Защищённый `/realtime/inbox/{id}/received`, поля ReceivedAt/CorrelationId, клиентский receipt с traceparent | WebSocket E2E, чужому пользователю 404, повторный receipt не меняет дату |
| IP за reverse proxy и доверие к заголовкам | Явные доверенные сети; middleware forwarded headers до auth/rate limiter; Nginx перезаписывает X-Forwarded-For | Три unit-проверки доверенного/недоверенного источника и неверного CIDR |
| Внешний CI/CD существовал только как конфигурация | Публичный GitHub, Actions, зашифрованный secret, Windows runner, SHA-образы GHCR, deploy script и post-deploy smoke | Результат pipeline и деплоя — в validation.md |
| ELK не был запущен | Исправлен фильтр Docker autodiscover; запущена цепочка, создан Data View; добавлен K8s overlay | Логи реально найдены в Elasticsearch по идентификаторам живого запроса |
| Стиль EF-миграций ломал Linux CI | Автосозданные файлы помечены generated в editorconfig; правила приложения сохранены | Release build с warnings-as-errors и CI |

## Что осталось от прошлого спринта

Контроллеры API остаются тонким HTTP-слоем. Прикладные сценарии расположены в `Application`, SQL/EF и блокировки — в `Persistence`, независимые правила — в `Domain`. Worker разделён на scheduler, executor, handlers и JobStore. Realtime хранит уведомления и очередь доставки отдельно от отправки SignalR. Три микросервиса владеют отдельными базами, коммуникация проходит через RabbitMQ/MassTransit.

## Главные новые файлы

- `Infrastructure/Observability/OperationContext.cs` — безопасный correlationId, AsyncLocal и восстановление Serilog scope.
- `Infrastructure/Messaging/CorrelationPublishFilter.cs` — перенос идентификатора операции в сообщение RabbitMQ.
- `Infrastructure/Http/ProxyDefaults.cs` — доверенные reverse proxy и применение forwarded headers.
- `Realtime/Controllers/ReceiptsController.cs` — HTTP-маршрут подтверждения уведомления; проверку владельца, время и идемпотентный UPDATE выполняет `Realtime/Application/InboxService.cs`.
- `Realtime/Migrations/20261207183932_NotificationReceiptsAndCorrelation.cs` — добавление двух nullable-столбцов без удаления существующих данных.
- `web/src/notificationTelemetry.ts` — проверка контекста и продолжение трассы при receipt.
- `tests/PulseForms.Tests/OperationContextTests.cs`, `ProxyDefaultsTests.cs` — новые unit-тесты; `RefactoringIntegrationTests.cs` — реальная сквозная доставка.
- `scripts/deploy-ci.ps1` — загрузка проверенных SHA-образов, Secret вне Git, kustomize, ожидание rollout и smoke; временный секрет удаляется в finally.
- `infra/k8s/kustomization.yaml`, `infra/k8s/elk/` — базовое и дополнительное развёртывания.

Все backend-пути выше начинаются с `src/PulseForms.` соответствующего проекта. Карта остальных файлов — [refactoring.md](refactoring.md), порядок показа — [defense.md](defense.md).
