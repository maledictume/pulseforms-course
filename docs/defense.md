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

Показать [compose.yaml](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/compose.yaml): API, Worker, Realtime, Web, PostgreSQL, RabbitMQ, Jaeger, Prometheus.

Затем [API Program.cs](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Program.cs) и [SurveysController](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Controllers/SurveysController.cs).

Сказать: «Program собирает приложение. Контроллер занимается HTTP и вызывает прикладной сервис. Здесь нет SQL или управления транзакциями. Сервисы могут вызываться и из HTTP, и из обработчиков сообщений».

## 3. Основная бизнес-логика и БД — 2 минуты

Показать [SurveyService](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Application/SurveyService.cs), [SurveyPolicy](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Domain/SurveyPolicy.cs) и [ResponseService](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Application/ResponseService.cs).

Объяснить:
- владелец проверяется на сервере;
- Version предотвращает перезапись изменений из другой вкладки;
- после первого ответа фиксируется структура вопросов;
- при отправке проверяются статус и дедлайн, даже если страница участника устарела;
- ответ, счётчик и outbox сохраняются одной транзакцией.

Показать [ApiDb](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Persistence/ApiDb.cs) и [SubmissionConfiguration](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Persistence/Configurations/SubmissionConfiguration.cs). Уникальный SurveyId/VoterKey — дополнительная защита от повторной отправки при гонке.

В резерве: [ResultsStore](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Persistence/ResultsStore.cs). Статистика агрегируется PostgreSQL; тексты и файлы выдаются страницами, CSV записывается в поток.

## 4. Очереди и Worker — 2 минуты

Показать [контракты событий](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Contracts/Events.cs), [SurveyWriter](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Application/SurveyWriter.cs) и [MessagingDefaults](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Infrastructure/Messaging/MessagingDefaults.cs).

Сказать: «Outbox устраняет окно между записью в БД и публикацией. Если брокер временно недоступен, событие остаётся в БД для последующей отправки. Consumer inbox и business EventId защищают от повторной обработки. Retry: 0,5 / 2 / 5 секунд, затем очередь _error».

Показать [JobStore](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Worker/Persistence/JobStore.cs) и [JobExecutor](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Worker/Jobs/JobExecutor.cs):
- FOR UPDATE SKIP LOCKED позволяет нескольким исполнителям разбирать разные задачи;
- LeaseId/LeaseUntil защищают активную задачу и позволяют восстановиться после аварии;
- исполнитель повторно проверяет token и срок lease;
- результат задачи и outbox коммитятся вместе.

В резерве: [JobScheduler](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Worker/Jobs/JobScheduler.cs). Новый голос не сбрасывает Failed/Attempts и не отменяет активную lease закрытия с неизменным дедлайном.

## 5. SignalR — 1 минута

Показать [NotificationConsumer](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Realtime/Messaging/NotificationConsumer.cs), [NotificationDispatcher](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Realtime/Delivery/NotificationDispatcher.cs) и [Hub](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Realtime/Hubs/NotificationsHub.cs).

Сказать: «Consumer сохраняет уведомление и задание доставки. Отдельный исполнитель видит их только после коммита. После ошибки отправки есть retry. При аварии возможен повтор с тем же ID, поэтому браузер подавляет дубли. Постоянный inbox восстанавливается после отключения».

Не обещать exactly-once для сети: подтверждения получения браузером нет. Для нескольких Realtime-реплик нужен backplane.

## 6. Безопасность и наблюдаемость — 1 минута

Показать [JwtTokenService](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Api/Security/JwtTokenService.cs) и [AuthenticationDefaults](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Infrastructure/Security/AuthenticationDefaults.cs): JWT, подпись, issuer/audience/lifetime, роли. Пароли хешируются; токен хранится в HttpOnly cookie.

Затем [ObservabilityDefaults](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/src/PulseForms.Infrastructure/Observability/ObservabilityDefaults.cs): Serilog JSON stdout, OpenTelemetry и Prometheus /metrics.

Панели локального Compose:
- Prometheus: http://localhost:9090 — Targets и метрики HTTP/Jobs/RabbitMQ.
- Jaeger: http://localhost:16686 — сервисы API/Worker/Realtime и трассы.
- RabbitMQ: http://localhost:15672 — очереди и состояние сообщений.

Значения секретов и файл .env на экране не показывать. Для структуры конфигурации достаточно compose.yaml и ссылок на K8s Secrets.

## 7. Kubernetes, CI и доказательства — 1–2 минуты

Показать [K8s API deployment](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/infra/k8s/api.yaml): probes, ресурсы, env и Secret refs.

Показать [GitHub Actions workflow](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/.github/workflows/ci.yml): build, tests, lint, docker-build/push, deploy. Честно уточнить: workflow подготовлен, но внешний GitHub pipeline и GHCR/CD ещё не подключены. Полный ELK тоже пока не проверен.

Показать [новые интеграционные тесты](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/tests/PulseForms.Tests/RefactoringIntegrationTests.cs) и [результаты](C:/Users/IVAN/Documents/Codex/2026-10-23/https-docs-google-com-document-d-2/outputs/PulseForms/docs/evidence/test-summary.json):
- 67 backend-тестов: 52 unit-cases и 15 integration-сценариев;
- 2 frontend-теста, успешные lint/build;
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

