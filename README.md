# Отклик / PulseForms

Учебный аналог Google Forms: полноценный сайт опросов и тестов с тремя сервисами на C# / ASP.NET Core 10, PostgreSQL, RabbitMQ + MassTransit, Worker, SignalR и инфраструктурой наблюдаемости.

## Быстрый запуск

На Windows дважды щёлкните **START.cmd** в папке проекта. Он при необходимости запускает Docker Desktop, поднимает контейнеры, ждёт готовности сайта и открывает браузер.

Для отдельного запуска мониторинга дважды щёлкните **GRAFANA.cmd**: он запускает Docker Desktop, Prometheus и Grafana и открывает дашборд. Остальные сервисы запускаются через `START.cmd`. Для запуска без браузера: `.\GRAFANA.cmd -NoBrowser`.

Одна команда из папки проекта:

```powershell
.\START.cmd
```

Нужен установленный Docker Desktop с Linux containers. Отдельная установка .NET и Node.js для обычного запуска через готовые образы не требуется. Используется встроенный Windows PowerShell 5.1; поддержаны `docker compose` и `docker-compose`.

`START.cmd` сам запускает Docker Desktop и ждёт готовности движка. Если интерфейс Docker остался запущенным, а движок перестал отвечать, скрипт выполняет одну автоматическую попытку перезапуска Docker Desktop. Проверки имеют таймаут; `.env`, образы и тома с данными сохраняются.

Готовые образы запускаются без пересборки. При отсутствии образов скрипт собирает их; для первого запуска нужен Интернет. Для пересборки после изменения кода: `.\START.cmd -Build`.

Для разработки без контейнеров нужны .NET SDK 10 и Node.js 24 LTS. На Linux/macOS:

```bash
bash scripts/start.sh
```

Открыть **http://localhost:8080**. Скрипт создаёт `.env` со случайными секретами. Учётные данные администратора находятся в полях `ADMIN_LOGIN` и `ADMIN_PASSWORD` этого файла. Обычные пользователи регистрируются на сайте; создавать опросы может каждый. В репозитории секретов нет; `.env` исключён из Git и Docker build context.

| Сервис | Адрес |
| --- | --- |
| Сайт | http://localhost:8080 |
| OpenAPI JSON | http://localhost:8080/openapi/v1.json |
| RabbitMQ Management | http://localhost:15672 — данные входа из `.env` |
| Jaeger | http://localhost:16686 |
| Prometheus | http://localhost:9090 |
| Grafana: готовый дашборд | http://localhost:3000 — просмотр без входа |
| Kibana, профиль `elk` | http://localhost:5601 |

```bash
docker compose ps
docker compose logs -f api worker realtime
docker compose stop
# ELK требует дополнительной памяти; включается отдельно:
docker compose --profile elk up -d
```

`stop` сохраняет данные. `down` удаляет контейнеры, но сохраняет тома. Не используйте `down -v`, если нужны собранные ответы. Смена паролей в `.env` сама по себе не меняет пароли в уже созданной БД/RabbitMQ: выполняйте ротацию учётных записей отдельно.

## Что умеет сайт

- Регистрация и вход по логину/паролю, HttpOnly JWT-cookie, роли `User` и `Admin`.
- Личный кабинет, публичный каталог с поиском и пагинацией, доступ по прямой ссылке.
- Конструктор до 100 вопросов, порядок, дублирование и удаление вопросов, обязательность, подсказки и ограничения.
- Один/несколько вариантов, короткий/длинный текст, оценка 1–10, дата, файл.
- Режим теста: ключи правильных ответов, баллы, автоматическая проверка точного набора вариантов. Текстовые и файловые задания не оцениваются автоматически.
- Черновик → публикация; пауза через API, ручное закрытие, закрытие по времени, повторное открытие, архив и копирование.
- Настраиваемый вход для прохождения; один ответ на аккаунт. Для гостей — cookie текущего браузера, без обещания защиты от очистки cookies.
- Отправка только финальной кнопкой, без последующего редактирования и без сохранения незавершённых ответов.
- Четыре режима результатов: только автору, после ответа, всем, всем после завершения.
- Сводные диаграммы, текстовые ответы без связки с участниками, средняя оценка/балл, скачивание приложенных файлов автором, экспорт сводки в CSV.
- Подписка автора на новые голоса и периодические отчёты: 5/15 минут, час, сутки, неделя либо выключено.
- SignalR и сохраняемый список уведомлений: после возвращения на сайт доступны сообщения, созданные офлайн.
- Администратор видит общие счётчики и может архивировать чужой опрос. Административного API для просмотра личности голосовавших нет.

## Сценарий пятиминутки

1. Создать аккаунт и нажать шаблон «Пятиминутка».
2. Добавить задания и правильные варианты, включить требование входа.
3. В настройках нажать «Закрыть через 5 минут», сохранить и опубликовать.
4. Отправить студентам ссылку из «Поделиться».
5. Студенты отправляют ответы один раз. Преподаватель получает уведомления и видит сводку.
6. В момент дедлайна API немедленно перестаёт принимать ответы. Worker затем переводит статус в `Closed`. Преподаватель также может закрыть опрос вручную.

## Архитектура

```mermaid
flowchart LR
  Browser[React + SignalR client] --> Nginx[Nginx :80]
  Nginx --> API[WebAPI :80]
  Nginx --> RT[Realtime :80]
  API --> A[(pf_api)]
  A --> AO[Transactional outbox]
  AO --> MQ[RabbitMQ]
  MQ --> W[Worker :80]
  W --> B[(pf_worker: projection/jobs/events)]
  B --> WO[Transactional outbox]
  WO --> MQ
  MQ --> RT
  RT --> C[(pf_realtime: inbox)]
  RT -->|personal notifications| Browser
  MQ -->|CloseSurvey| API
```

| Проект | Ответственность |
| --- | --- |
| `PulseForms.Domain` | Чистые правила опросов, валидация, оценивание и контракты событий |
| `PulseForms.Infrastructure` | JWT validation, PostgreSQL, MassTransit outbox/inbox, JSON logging, метрики, traces и middleware |
| `PulseForms.Api` | Users, Surveys, Submissions, Uploads; HTTP API; публикация событий |
| `PulseForms.Worker` | Проекция опроса, обработанные Events, Jobs, lease, периодические отчёты, команды закрытия |
| `PulseForms.Realtime` | Собственная БД уведомлений, авторизованный Hub и HTTP inbox |
| `web` | React + TypeScript + Vite, Nginx reverse proxy |

Сервисы владеют разными PostgreSQL-базами и учётными записями. Межсервисные изменения идут через RabbitMQ; прямых запросов Worker к базе API нет. Один PostgreSQL-сервер используется для экономии ресурсов учебного стенда. Это допускает последующее физическое разделение БД без изменения бизнес-кода. Подробнее: [архитектурный отчёт](docs/architecture.md).

## API

Браузер использует cookie; небраузерные клиенты также могут передать JWT в `Authorization: Bearer`. Вход выдаёт cookie, токен не сохраняется в localStorage. Все даты передаются в ISO 8601 UTC. Ошибки — RFC Problem Details с `traceId`.

| Метод | Путь | Доступ / назначение |
| --- | --- | --- |
| POST | `/api/auth/register`, `/api/auth/login`, `/api/auth/logout` | Регистрация/вход/выход |
| GET | `/api/auth/me` | Текущий пользователь |
| GET, POST | `/api/surveys/` | Свои опросы / создать |
| GET, PUT, DELETE | `/api/surveys/{id}` | Автор: прочитать, изменить с `version`, архивировать |
| POST | `/api/surveys/{id}/status` | Автор: `{status, version}` |
| POST | `/api/surveys/{id}/duplicate` | Автор: новая независимая копия |
| GET | `/api/surveys/{id}/export` | Автор: CSV сводки |
| GET | `/api/surveys/{id}/files/{fileId}` | Автор: вложение как скачиваемый файл |
| GET | `/api/catalog?search=...&page=1` | Публичный каталог |
| GET | `/api/public/{id}` | Публичное определение без ключей теста |
| POST | `/api/public/{id}/responses` | Отправка финального ответа |
| POST | `/api/public/{id}/files/{questionId}` | multipart поле `file` |
| GET | `/api/public/{id}/results` | Доступ по политике автора |
| GET | `/realtime/inbox` | Личные уведомления |
| POST | `/realtime/inbox/read` | Отметить свои сообщения прочитанными |
| WS | `/realtime/hub` | Авторизованный Hub, событие `notification` |
| GET | `/api/admin/overview`, `/api/admin/surveys` | Admin |
| POST | `/api/admin/surveys/{id}/archive` | Admin: модерация |

Пример ответа:

```json
{"answers":[{"questionId":"q1","choiceIds":["a"],"text":null,"fileId":null}]}
```

Все три сервиса слушают `0.0.0.0:80`, имеют `/health/live`, `/health/ready`, `/metrics`. Метрики бэкенда не проксируются наружу через Nginx; `/health/ready` сайта проверяет готовность API. В K8s ими пользуются probes и Prometheus.

## Очереди и надёжность

| Событие / fanout exchange | Durable receive queue | Издатель → обработчик |
| --- | --- | --- |
| `PulseForms.Domain:SurveyChanged` | `survey-changed` | API → Worker |
| `PulseForms.Domain:CloseSurvey` | `close-survey` | Worker → API |
| `PulseForms.Domain:NotificationReady` | `notification` | Worker → Realtime |

MassTransit создаёт дополнительные exchange по именам receive endpoint и привязки. Имена очередей следуют kebab-case formatter (суффикс `Consumer` удалён). Для каждой очереди есть `<queue>_error` — очередь ошибок после retry, и `<queue>_skipped` — сообщения без подходящего обработчика. Retry: 0.5, 2 и 5 секунд, затем сообщение остаётся в `_error`; бесконечного повторения нет. Poison message не блокирует всю очередь. Восстановление: найти причину по `Fault`/логам, исправить, затем выборочно повторно отправить сообщение через RabbitMQ Management. Массовый автоматический replay не предусмотрен.

API и Worker используют **EF transactional bus outbox**. Изменения домена и исходящие сообщения сохраняются одним `SaveChanges` в одной транзакции PostgreSQL. Доставка в RabbitMQ повторяется при восстановлении брокера. Получатели используют **consumer outbox/inbox**; Worker дополнительно хранит уникальный `EventId`. Порядок доставки не предполагается: проекция принимает только более новую `Version`.

Для задач используются `FOR UPDATE SKIP LOCKED`, `LeaseId`, `LeaseUntil`, `Attempts`, `LastUpdated`; срок lease — 2 минуты. После аварии просроченная задача подхватывается другим Worker. На выполнении token проверяется под row lock. Задача и notification outbox коммитятся вместе. Ошибка задачи повторяется через 30 секунд, после 5 попыток статус `Failed`. Это не обещание exactly-once для сети: SignalR работает best effort, а постоянный inbox позволяет восстановить сообщения после reconnect.

## Проверки

Для интеграционных тестов должен работать Docker; Testcontainers сам создаёт и удаляет изолированные PostgreSQL/RabbitMQ, не использует `.env` и базы приложения.

```powershell
./scripts/check.ps1
```

```bash
bash scripts/check.sh
# Только быстрые unit tests:
dotnet test --filter 'Category!=Integration'
# Только интеграционные:
dotnet test --filter 'Category=Integration'
```

Порог покрытия `PulseForms.Domain` — **60% строк**, проверяется Coverlet в локальном скрипте и CI. Проверки включают бизнес-валидацию, баллы, дедлайн, видимость, а также HTTP с реальной БД/брокером, атомарность повторных голосов, Worker, idempotency и сохраняемые уведомления. Фактические результаты текущей проверки описаны в [validation.md](docs/validation.md).

## Kubernetes / minikube

Топология уведомлений при нескольких репликах: Realtime → outbox → exchange LiveNotification → временная очередь live-<GUID> каждого экземпляра → локальные WebSocket-клиенты адресата. Постоянная история хранится в PostgreSQL. При обновлении стенда дождитесь завершения rollout перед проверкой.

Для проверки на Windows: Docker Desktop (Linux containers), kubectl и minikube в PATH. Освободите порт 8080 и запустите `MINIKUBE.cmd` из корня проекта. После развёртывания откройте http://localhost:8080, оставив окно открытым. Для дополнительного ELK: `MINIKUBE.cmd -WithElk` (8 ГБ для кластера). START.cmd запускает отдельную среду Compose.

Проверка реплик: `kubectl --context pulseforms -n pulseforms get deploy,pods`. Ожидается 2/2 для api, worker, realtime. Для функциональной проверки во втором окне выполните `pwsh -File scripts/smoke.ps1`. Для проверки WebSocket после npm ci в web: `node scripts/trace-demo.cjs` из корня.

Требуются `minikube`, `kubectl`, Docker; рекомендуется не менее 4 GB памяти для кластера без ELK.

```powershell
minikube start --profile pulseforms --driver=docker --memory=4096
./scripts/deploy-minikube.ps1
kubectl --context pulseforms -n pulseforms port-forward service/web 8080:80
```

Ручной вариант описан в [deployment.md](docs/deployment.md). Секрет создаётся из локального `.env`, не включён в YAML. Для другого адреса сайта измените `PublicOrigin` в ConfigMap, затем перезапустите Deployments. В манифестах есть ресурсы, startup/liveness/readiness probes и PVC для PostgreSQL/RabbitMQ.

## CI/CD

`.github/workflows/ci.yml`: каждый PR проходит restore с lock-файлами → build + анализаторы → unit/integration + coverage → C# whitespace lint → frontend lint/build → Docker build четырёх образов. На `main` и manual run образы отправляются в GHCR под неизменяемым commit SHA. Deploy запускается вручную на выделенном self-hosted runner `pulseforms-minikube`, использует GitHub environment `course-demo` и секрет `PULSEFORMS_ENV` (содержимое `.env`). Репозиторий и runner подключены: [GitHub Actions](https://github.com/maledictume/pulseforms-course/actions). После apply pipeline ждёт rollout и выполняет smoke-тест реального опроса. Для CD компьютер с выделенным runner должен быть включён, а minikube — запущен.

## Осознанные границы учебной реализации

- Образец бизнес-сценария — Google Forms, не совместное редактирование документов Google Docs. Ветвления анкеты и совместные редакторы не входят в согласованный объём.
- Подписки — у автора опроса, канал — уведомления внутри сайта. Email/Telegram не подключены.
- Файлы до 5 MB лежат в PostgreSQL; разрешены PDF/TXT/PNG/JPG/CSV/DOCX/XLSX, выдаются как download. Антивируса и object storage нет. При публичном запуске их следует добавить. Незавершённые загрузки удаляются через 24 часа.
- Один браузер гостя не равен одному человеку. Для строгого ограничения используйте опрос с обязательным входом.
- Анонимность означает отсутствие личности и связки ответов в API автора. Это не криптографическая анонимность от оператора БД; технические пределы описаны в отчёте.
- Персистентные тома — не резервные копии. Автоматическое резервирование и HA баз/брокера не включены.
- ELK и Jaeger здесь — локальные учебные конфигурации. Для публичного хостинга потребуются TLS на входе, защита панелей, отдельный секретный storage, резервное копирование и политика хранения данных.

## Структура после code-review (24.11.2026)

HTTP использует контроллеры; сценарии вынесены в Application, сложные запросы и блокировки — в Persistence, сущности и EF configurations разделены. Worker разделён на планировщик/claim/исполнение/обработчики; Realtime отправляет уведомления отдельным исполнителем после коммита. Контракты сообщений находятся в PulseForms.Contracts.

Карта файлов, совместимость, новые настройки и аддитивная миграция: [refactoring.md](docs/refactoring.md). Актуальные результаты проверок: [validation.md](docs/validation.md).


Финальная проверка регламента: [requirements-final.md](docs/requirements-final.md). Изменения после code-review: [final-review.md](docs/final-review.md).


## Grafana

`START.cmd` запускает Grafana вместе с проектом и ждёт её готовности. Откройте http://localhost:3000: дашборд PulseForms и источник Prometheus подключены автоматически. На нём 16 панелей: доступность, ответы, HTTP-нагрузка/p95/5xx, Jobs, RabbitMQ, SignalR, CPU и память. Обновление каждые 10 секунд, фильтр по сервису и диапазону времени.

Просмотр доступен без входа с ролью Viewer на локальном адресе. Для администрирования: пользователь `admin`, отдельный `GRAFANA_ADMIN_PASSWORD` в `.env`. Init добавляет этот ключ в существующую конфигурацию, сохраняя прежние секреты. SQLite Grafana сохраняется в отдельном томе/PVC. Подробности и порядок демонстрации: [grafana.md](docs/grafana.md).
