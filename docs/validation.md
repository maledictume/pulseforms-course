# Проверка реплик в minikube — 15.12.2026

После обновления Microsoft.Bcl.Cryptography в d54c763: 78/78 тестов .NET повторно пройдены, все пять проверок PR #6 успешны. Обновлены обе реплики каждого backend-сервиса. Повторный запуск в 09:33 UTC: smoke прошёл, опрос закрыт Worker, HTTP 200; WebSocket и подтверждение 204 прошли с traceId 6dfabfe69cfcc3e7a1fad54367356793. Prometheus через Grafana видит 2 API, 2 Worker, 2 Realtime и RabbitMQ.

После завершения rollout в профиле pulseforms: API, Worker и Realtime — по 2/2 обновлённых и доступных экземпляра. PostgreSQL, RabbitMQ, web, Grafana, Prometheus и Jaeger — по одному. Проверены локальные образы :verify: поверх предыдущих runtime-образов скопированы результаты dotnet publish и npm run build. Это не проверка чистой Docker-сборки.

- scripts/smoke.ps1, 09:17 UTC: вход, публикация, один ответ, балл 1, уведомление Worker, статус Closed по таймеру, health 200.
- scripts/trace-demo.cjs: WebSocket pass, receipt 204, общий traceId e858b0fba114c5d7c4feb7262b151dff.
- Во время замены старых реплик наблюдались 502 и обрыв WebSocket. После завершения rollout обе проверки прошли. Непрерывная доступность при обновлении не подтверждена.
- До обновления зависимостей: 78/78 тестов .NET, покрытие Domain 94,64% строк, 4/4 Vitest, ESLint, dotnet format и 9 проверок запуска. Актуальная проверка сборки после обновления зависимостей — в GitHub Actions.

## Проверка версии от 08.12.2026

Проверены исходники после code-review, чистая Docker-сборка и работающие компоненты. Исторический отчёт прошлого спринта сохранён в [validation-2026-11-24.md](validation-2026-11-24.md).

| Проверка | Результат |
| --- | --- |
| .NET Release, анализаторы | Успешно, 0 ошибок / 0 предупреждений |
| Unit + integration | 78 passed, 0 failed, 0 skipped; настоящие PostgreSQL и RabbitMQ в Testcontainers |
| Domain coverage | 94,64% строк / 86,58% ветвей; порог CI — 60% строк бизнес-логики |
| Frontend | ESLint, 4 Vitest-теста, TypeScript/Vite production build — успешно |
| Docker | Все четыре образа собраны стандартными Dockerfile; приложения обновлены через Compose |
| Compose smoke | Вход, создание/публикация, ответ, балл, уведомление Worker, закрытие по дедлайну — успешно |
| SignalR end-to-end | Настоящий WebSocket; ответ участника → уведомление автора → HTTP receipt 204 |
| Сквозная трасса | Один traceId на API → RabbitMQ → Worker → DB → Realtime → SignalR → receipt; в Jaeger 93 span, три сервиса |
| ELK | Filebeat → Logstash → Elasticsearch: найдены JSON-логи по correlationId/traceId; Kibana доступна, Data View создан |
| K8s ELK overlay | Kubernetes API принял все ресурсы в server dry-run; этот дополнительный overlay в кластере не запускался |

Доказательства: [live-trace.json](evidence/2026-12-07/live-trace.json), [jaeger-trace.json](evidence/2026-12-07/jaeger-trace.json), [elk-search.json](evidence/2026-12-07/elk-search.json), [compose-smoke.json](evidence/2026-12-07/compose-smoke.json), [test-summary.json](evidence/2026-12-07/test-summary.json).

Публичный репозиторий: https://github.com/maledictume/pulseforms-course. Полный внешний pipeline завершился успешно: [build/test/lint → четыре Docker builds и GHCR push → deploy → smoke](https://github.com/maledictume/pulseforms-course/actions/runs/47896651282). Развёрнута ревизия `e0079142942d4d72c83220233469d0206f04d71d`; результаты [github-cd.json](evidence/2026-12-07/github-cd.json) и [kubernetes-smoke.json](evidence/2026-12-07/kubernetes-smoke.json). В main включена защита: PR и пять успешных CI checks, force push запрещён. После переноса receipt в InboxService сквозной интеграционный тест повторно прошёл; финальный PR повторяет полный CI.

Покрытие относится к PulseForms.Domain, а не ко всему backend. Testcontainers создаёт отдельные базы и брокер, пользовательские данные не очищаются. Полный ELK проверен в Compose; базовый minikube содержит приложения, PostgreSQL, RabbitMQ, Prometheus и Jaeger. Для одновременного запуска дополнительного ELK в Kubernetes требуется больший бюджет памяти.

Подтверждение SignalR означает receipt от клиента. Доставка использует повторяемые попытки и постоянный inbox; обещания exactly-once для сети нет. Realtime развёрнут в одной реплике; нескольким репликам нужен backplane. Панели наблюдаемости — локальные учебные стенды.

## Стабильность readiness при деплое

Повторный CD выявил перезапуск RabbitMQ из-за таймаута exec-liveness под нагрузкой minikube и HTTP 200 для MassTransit Degraded. Исправление: TCP startup/readiness/liveness RabbitMQ без отдельной Erlang VM на каждый probe, ограничение schedulers, timeout 5 секунд у HTTP probes, HTTP 503 для Degraded dependency при сохранении live=200. Новый регрессионный тест и сквозной SignalR-тест прошли локально. Полный набор теперь содержит 78 тестов; PR и следующий CD повторяют проверки. Smoke ожидает асинхронный результат до 150 секунд, учитывая двухминутную Job lease, и сообщает конкретно отсутствующее условие.
