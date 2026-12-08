# План защиты PulseForms

## Короткое вступление

«Это сервис опросов и тестов. Автор создаёт опрос, публикует ссылку и управляет приёмом ответов. Участники отвечают анонимно для автора. Backend состоит из API, Worker и Realtime. Между сервисами — RabbitMQ и MassTransit; каждый сервис владеет своей базой PostgreSQL».

## 1. Сначала работающий сайт — 2–3 минуты

Открыть http://localhost:8080.

1. Войти и создать опрос с вопросом на выбор; включить режим теста и указать правильный вариант.
2. Опубликовать опрос и открыть ссылку прохождения в другом браузере/приватном окне. Для демонстрации без второго аккаунта выключить требование входа.
3. Отправить ответ и показать статистику в кабинете автора: автор видит агрегаты без аккаунта участника.
4. Показать уведомление автора. Если вкладка была отключена, уведомление остаётся в inbox.
5. Закрыть приём ответов вручную и показать отказ дальнейшей отправки. Автоматическое закрытие по дедлайну дополнительно подтверждено интеграционными и smoke-тестами.

Для демонстрации разных участников использовать отдельные браузерные сессии. Защита от повторов привязана к аккаунту либо гостевой cookie, а не к IP. Свободный текст/имя файла может раскрыть личность, если участник сам её укажет.

## 2. Архитектура и контроллеры — 1 минута

Показать [compose.yaml](../compose.yaml): API, Worker, Realtime, Web, PostgreSQL, RabbitMQ, Jaeger, Prometheus.

Затем [API Program.cs](../src/PulseForms.Api/Program.cs) и [SurveysController](../src/PulseForms.Api/Controllers/SurveysController.cs).

Сказать: «Program собирает приложение. Контроллер занимается HTTP и вызывает прикладной сервис. Здесь нет SQL или управления транзакциями. Сервисы могут вызываться и из HTTP, и из обработчиков сообщений».

## 3. Основная бизнес-логика и БД — 2 минуты

Показать [SurveyService](../src/PulseForms.Api/Application/SurveyService.cs), [SurveyPolicy](../src/PulseForms.Domain/SurveyPolicy.cs) и [ResponseService](../src/PulseForms.Api/Application/ResponseService.cs).

Объяснить:
- владелец проверяется на сервере;
- Version предотвращает перезапись изменений из другой вкладки;
- после первого ответа фиксируется структура вопросов;
- при отправке проверяются статус и дедлайн, даже если страница участника устарела;
- ответ, счётчик и outbox сохраняются одной транзакцией.

Показать [ApiDb](../src/PulseForms.Api/Persistence/ApiDb.cs) и [SubmissionConfiguration](../src/PulseForms.Api/Persistence/Configurations/SubmissionConfiguration.cs). Уникальный SurveyId/VoterKey — дополнительная защита от повторной отправки при гонке.

В резерве: [ResultsStore](../src/PulseForms.Api/Persistence/ResultsStore.cs). Статистика агрегируется PostgreSQL; тексты и файлы выдаются страницами, CSV записывается в поток.

## 4. Очереди и Worker — 2 минуты

Показать [контракты событий](../src/PulseForms.Contracts/Events.cs), [SurveyWriter](../src/PulseForms.Api/Application/SurveyWriter.cs) и [MessagingDefaults](../src/PulseForms.Infrastructure/Messaging/MessagingDefaults.cs).

Сказать: «Outbox устраняет окно между записью в БД и публикацией. Если брокер временно недоступен, событие остаётся в БД для последующей отправки. Consumer inbox и business EventId защищают от повторной обработки. Retry: 0,5 / 2 / 5 секунд, затем очередь _error».

Показать [JobStore](../src/PulseForms.Worker/Persistence/JobStore.cs) и [JobExecutor](../src/PulseForms.Worker/Jobs/JobExecutor.cs):
- FOR UPDATE SKIP LOCKED позволяет нескольким исполнителям разбирать разные задачи;
- LeaseId/LeaseUntil защищают активную задачу и позволяют восстановиться после аварии;
- исполнитель повторно проверяет token и срок lease;
- результат задачи и outbox коммитятся вместе.

В резерве: [JobScheduler](../src/PulseForms.Worker/Jobs/JobScheduler.cs). Новый голос не сбрасывает Failed/Attempts и не отменяет активную lease закрытия с неизменным дедлайном.

## 5. SignalR — 1 минута

Показать [NotificationConsumer](../src/PulseForms.Realtime/Messaging/NotificationConsumer.cs), [NotificationDispatcher](../src/PulseForms.Realtime/Delivery/NotificationDispatcher.cs) и [Hub](../src/PulseForms.Realtime/Hubs/NotificationsHub.cs).

Сказать: «Consumer сохраняет уведомление и задание доставки. Отдельный исполнитель видит их только после коммита. После ошибки отправки есть retry. При аварии возможен повтор с тем же ID, поэтому браузер подавляет дубли. Постоянный inbox восстанавливается после отключения».

Не обещать exactly-once для сети: подтверждения получения браузером нет. Для нескольких Realtime-реплик нужен backplane.

## 6. Безопасность и наблюдаемость — 1 минута

Показать [JwtTokenService](../src/PulseForms.Api/Security/JwtTokenService.cs) и [AuthenticationDefaults](../src/PulseForms.Infrastructure/Security/AuthenticationDefaults.cs): JWT, подпись, issuer/audience/lifetime, роли. Пароли хешируются; токен хранится в HttpOnly cookie.

Затем [ObservabilityDefaults](../src/PulseForms.Infrastructure/Observability/ObservabilityDefaults.cs): Serilog JSON stdout, OpenTelemetry и Prometheus /metrics.

Панели локального Compose:
- Prometheus: http://localhost:9090 — Targets и метрики HTTP/Jobs/RabbitMQ.
- Jaeger: http://localhost:16686 — сервисы API/Worker/Realtime и трассы.
- RabbitMQ: http://localhost:15672 — очереди и состояние сообщений.

Значения секретов и файл .env на экране не показывать. Для структуры конфигурации достаточно compose.yaml и ссылок на K8s Secrets.

## 7. Kubernetes, CI и доказательства — 1–2 минуты

Показать [K8s API deployment](../infra/k8s/api.yaml): probes, ресурсы, env и Secret refs.

Показать [GitHub Actions workflow](../.github/workflows/ci.yml): build, tests, lint, docker-build/push, deploy. Открыть фактический запуск в GitHub Actions и показать build/test/lint → четыре образа → deploy. Полный ELK работает в Compose: Kibana http://localhost:5601, Data View PulseForms JSON logs.

Показать [новые интеграционные тесты](../tests/PulseForms.Tests/RefactoringIntegrationTests.cs) и [актуальные результаты CI](https://github.com/maledictume/pulseforms-course/actions):
- 78 backend-тестов, включая реальные PostgreSQL/RabbitMQ и SignalR;
- 4 frontend-теста, успешные lint/build;
- 94,64% покрытия строк Domain — не всего backend;
- настоящий PostgreSQL/RabbitMQ, настоящий WebSocket SignalR;
- проверка отсутствия доставки до коммита/после rollback;
- успешные Compose и Kubernetes smoke-сценарии.

Результаты относятся к проверке 24.11.2026. Исходный .trx и подробные ограничения приведены в validation.md.

## Что изменилось после review — коротко

«Я разделил HTTP-контроллеры, прикладные сценарии и работу с БД. Разбил Worker на планирование, захват и исполнение задач. Перенёс отправку SignalR после коммита с отдельной очередью доставки. Исправил сброс попыток Failed-задач. Перенёс агрегацию в PostgreSQL, добавил пагинацию и потоковый CSV. Вынес контракты сообщений, сохранил маршруты и данные, добавил тесты».

## Если времени мало

Показать сайт, SurveysController → ResponseService → SurveyWriter/MessagingDefaults → JobStore → NotificationDispatcher → RefactoringIntegrationTests → test-summary.json. Остальные открытые файлы — для дополнительных вопросов.

Чистая Docker-сборка с нуля не подтверждена из-за DNS внутри Docker. Текущие рабочие образы обновлены из проверенных publish/dist на имеющихся образах. Не представлять это как успешную чистую сборку с внешними загрузками.



## Новое в финальной версии

Показать `OperationContext.cs`, `CorrelationPublishFilter.cs`, `ReceiptsController.cs` и `web/src/notificationTelemetry.ts`. Объяснить: сервер передаёт traceparent и correlationId в уведомлении, клиент подтверждает приём HTTP-запросом, продолжая ту же трассу. В Jaeger открыть trace `41f2208212bb37e721974bf81036d9c7`; в Kibana найти `correlationId : "defense-1ebe52ce-3cf2-4bd7-a9e9-6a826a3bf5f4"`. Трассы Jaeger in-memory, после перезапуска пример нужно воспроизвести заново. Сохранённые данные — docs/evidence/2026-12-07.

Для нового примера трассы: установить зависимости `npm ci` в web и из корня проекта выполнить `node scripts/trace-demo.cjs`. Скрипт создаёт два демонстрационных аккаунта и опрос, получает настоящее WebSocket-уведомление и проверяет равенство traceId до HTTP receipt; результат сохраняет в artifacts/trace-demo.json без паролей/cookie.


## Grafana для демонстрации метрик

Открыть http://localhost:3000 и показать готовый дашборд: четыре источника UP, ответы, HTTP-нагрузка и p95, RabbitMQ/Jobs, CPU/память. Отправить ответ и через 10 секунд показать рост счётчика. Подробный сценарий — [grafana.md](grafana.md).
