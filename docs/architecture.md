# Архитектурный отчёт

## Выбор стека

ASP.NET Core 10 / C#, EF Core 10, PostgreSQL 17. PostgreSQL разрешён условием «любая БД» и выбран ради транзакций, уникальных ограничений, row locks и MassTransit EF outbox. MassTransit 8.5.7 — ветка с Apache-2.0, поддерживает .NET 10. Redis и отдельный API gateway не добавлены: Nginx обслуживает SPA и маршрутизирует REST/SignalR; очереди и state находятся в предусмотренных PostgreSQL/RabbitMQ.

Сервисы независимы при запуске и владеют отдельными базами с отдельными логинами. Общая библиотека содержит инфраструктурный plumbing и версионируемые integration contracts; бизнес-правила вынесены в Domain без EF/HTTP. Контракты сообщений стоит расширять обратно совместимым добавлением полей; удаление/переименование требует нового типа события.

## Данные и индексы

| База / сущность | Индекс | Обоснование |
| --- | --- | --- |
| api / Users | UNIQUE NormalizedLogin | Уникальность без учёта регистра, быстрый вход |
| api / Surveys | OwnerId, UpdatedAt | Список автора в порядке изменения |
| api / Surveys | Listed, Status, UpdatedAt | Публичный каталог |
| api / Submissions | UNIQUE SurveyId, VoterKey | Один финальный ответ на аккаунт/guest cookie, даже при гонке |
| api / Submissions | SurveyId, CreatedAt | Выборка для сводки и дальнейшей временной аналитики |
| api / Uploads | SurveyId, Committed, CreatedAt | Файлы опроса и сборка старых незавершённых загрузок |
| worker / Events | PK EventId; SurveyId, CreatedAt | Business idempotency и аудит обработки без содержания ответа |
| worker / Jobs | UNIQUE SurveyId, Kind | Одна периодическая и одна closing task на опрос |
| worker / Jobs | Status, DueAt, LeaseUntil | Выбор готовой или просроченной задачи |
| realtime / Notifications | PK EventId; UserId, CreatedAt | Дедупликация и последние сообщения пользователя |
| realtime / NotificationDeliveries | PK/FK Id; DeliveredAt, DueAt | Доставка после коммита, retry и SKIP LOCKED |
| все / MassTransit | Сгенерированные inbox/outbox индексы | Блокировки доставки, дедупликация, очистка inbox |

Поиск в каталоге — ограниченный contains-запрос по названию, не полнотекстовый индекс. Для большого каталога нужен pg_trgm/GIN и отдельная миграция. Сводка агрегируется в PostgreSQL через ResultsStore; API получает ограниченные страницы текстов/файлов и агрегаты. GET results принимает page/pageSize (до 100 элементов на вопрос). CSV записывается в поток из SQL-агрегатов. Для очень больших объёмов потребуется отдельная агрегатная проекция: разбор JSON всё ещё выполняет БД. Подробности слоёв и миграции доставки — в refactoring.md.

## Атомарность и конкуренция

Отправка ответа, изменение настроек и ручное закрытие блокируют строку Surveys через `SELECT ... FOR UPDATE` внутри транзакции. После блокировки сервер заново проверяет статус и UTC-дедлайн. Сохранение Submissions, увеличение ResponseCount/Version и запись outbox атомарны. Уникальный индекс VoterKey является вторым барьером от дублей. Дедлайн проверяется непосредственно на API, поэтому задержка Worker не продлевает время прохождения.

Редактирование требует ожидаемой Version и возвращает 409 при конфликте. После появления ответа структура, правильные ответы, IsQuiz и RequireLogin фиксируются; иначе статистика и смысл старых ответов могли бы измениться. Оставшиеся параметры — название, видимость, deadline, подписки — изменяемы. Для нового содержания создаётся независимая копия без старых голосов.

Worker применяет монотонную версию проекции и EventId под блокировкой строки проекции. Поздно доставленное событие не откатывает состояние. Событие голоса содержит собственный EventId и aggregate count, но не ответы или пользователя.

## Lease / задачи

`Pending → Running → Completed` для закрытия; `Pending → Running → Pending` для периодического отчёта. Подписка выключена/опрос закрыт → `Cancelled`. Новые голоса не сбрасывают Failed/Attempts и активную Close lease. При сбое после пяти попыток → `Failed`, последняя ошибка — имя типа исключения, без содержимого запросов и секретов.

Claim — один SQL UPDATE с подзапросом `FOR UPDATE SKIP LOCKED`; так две реплики не берут одну активную задачу. Сохраняются random LeaseId и UTC LeaseUntil. Исполнение повторно блокирует строку, проверяет token/expiry, пишет уведомление в outbox и сбрасывает lease в одной транзакции. При аварии незавершённая lease истекает. Отдельное продление lease не нужно текущим коротким задачам; при добавлении длительных вычислений нужен heartbeat с fencing token.

## Безопасность и анонимность

Пароли: ASP.NET Identity PasswordHasher (PBKDF2, случайная соль). JWT HS256, issuer/audience/lifetime validation, секрет минимум 32 bytes; cookie HttpOnly, SameSite=Strict, Secure при HTTPS. Токен не выдаётся в JSON и не хранится в localStorage. Logout удаляет cookie; JWT живёт 8 часов, серверной таблицы revocation нет. SignalR закрывает соединение при окончании аутентификации; самоизоляция Hub — по `sub`, произвольного Join чужих групп нет.

Cookie mutations проверяют Origin по PublicOrigin; без Origin можно вызывать API небраузерным клиентом. Ограничены размеры запросов/файлов, длины полей/массивов, допустимые типы вопросов, числа, даты, собственность файлов и состояния. Rate limits: login/register 15/min/IP, ответы 30/min/IP, файлы 20/min/IP. За Nginx backend видит адрес proxy, поэтому эти лимиты дополнительно работают как общий предел стенда; edge Nginx также ограничивает запросы по IP. Для большого класса за общим NAT настройки необходимо увеличить. Глобальное middleware не возвращает stack traces, SQL или секреты; CSV защищён от spreadsheet formula injection, React экранирует текст, файлы выдаются как attachment и nosniff.

VoterKey = HMAC-SHA256(PrivacyKey, SurveyId + account-sub либо guest-id). Хеши между опросами различаются. VoterKey не публикуется; Results не возвращает строки Submission, userId, receiptId, время отдельного ответа или связку ответов разных вопросов. Свободные ответы сортируются независимо, файлы доступны только владельцу. Ключи теста удаляются из публичного определения. Владельцу не доступен API просмотра технических таблиц.

Оператор с ключом PrivacyKey и доступом к базе теоретически может перебрать известные UserId и связать записи; это ограничение не скрывается. Не следует обещать анонимность от администратора инфраструктуры. Содержание ответов и имена файлов также могут раскрывать личность добровольно.

## Наблюдаемость

- **Логи:** Serilog Compact JSON в stdout; service, correlationId, traceId, HTTP method/path/status/duration. HTTP correlation header ограничен безопасными символами. Для consumer correlation берётся из CorrelationId/ConversationId/MessageId, trace из Activity. Payload с паролем, ответом, токеном и DB connection string не логируется приложением.
- **ELK:** профиль compose `elk`: Filebeat autodiscover выбирает только Docker Compose project=pulseforms → Logstash beats:5044 → JSON parse → Elasticsearch index `pulseforms-*` → Kibana. Создать data view `pulseforms-*`, time field `@timestamp`. Это локальный стенд с отключённой аутентификацией Elasticsearch, без наружного порта ES. В K8s агент может читать `/var/log/containers/*pulseforms*.log`; конфиг-образец рядом.
- **Метрики:** `/metrics` от OTel Prometheus exporter. ASP.NET request duration и status позволяют считать success/error; runtime metrics; `survey.responses.accepted`, `job.duration`, `job.errors`, `tasks_pending_total`. Длина очередей — RabbitMQ Prometheus plugin на 15692. Точные суффиксы экспортируемых имён зависят от OTel exporter; смотреть `/metrics` и Prometheus Targets.
- **Трассы:** W3C HTTP Activity → EF/Npgsql span; EF outbox доставка может начать отдельную трассу с messaging link вместо непрерывного parent chain. MassTransit сохраняет транспортный trace context через RabbitMQ; Worker consumer → Npgsql/DB → notification publish → Realtime consumer → SignalR send. В SignalR envelope добавлен `traceParent`; frontend сейчас не создаёт собственные browser spans. Полностью непрерывной родительской трассы через отложенный outbox не обещаем.

Для демонстрации в Jaeger выбрать `pulseforms-api`, отправить ответ и найти HTTP span по времени. Затем открыть связанный MassTransit producer/consumer trace и запросы Npgsql Worker. По `EventId` в Worker Events и notification можно сопоставить событие; содержимое анкеты в telemetry не передаётся.

## Что потребуется для публичной эксплуатации

TLS/Ingress, managed secrets и ротация, backup/restore tests, HA брокера/БД, SignalR backplane при масштабировании Realtime, object storage + antivirus, аудит зависимостей в непрерывном режиме, нагрузочное тестирование, ограничение хранения Events/inbox/ответов. Текущая реализация предназначена для сдачи курса и локального стенда; наличие паттернов outbox, idempotency и lease не является утверждением о готовности публичного многопользовательского production.
