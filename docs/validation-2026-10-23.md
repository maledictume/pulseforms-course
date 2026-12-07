# Результаты проверки — 23.10.2026

## Выполнено

| Проверка | Результат |
| --- | --- |
| .NET 10 Release build, анализаторы | Успешно, 0 предупреждений / 0 ошибок |
| Unit + integration | **57 / 57**, без пропусков; 47 unit-case и 10 integration-сценариев |
| Покрытие `PulseForms.Domain` | **94,17% строк**, 85,26% ветвей, 100% методов; порог 60% выполнен |
| TypeScript + Vite production build | Успешно |
| ESLint | Успешно, без замечаний |
| Frontend Vitest | 2 / 2 |
| C# whitespace gate | `dotnet format whitespace --verify-no-changes` прошёл |
| NuGet audit, включая transitive/test packages | Уязвимых пакетов не обнаружено на дату проверки |
| npm audit | 0 известных уязвимостей на дату установки |
| Docker | Собраны и запущены API, Worker, Realtime, Web; PostgreSQL/RabbitMQ healthy |
| Prometheus | Все 4 targets UP: API, Worker, Realtime, RabbitMQ |
| Jaeger | Получены трассы трёх сервисов; сохранён пример HTTP → MassTransit → Worker → PostgreSQL → Notification |
| Kubernetes | Отдельный minikube `pulseforms`, Kubernetes v1.33.4: манифесты прошли server dry-run; все 8 компонентов 1/1 Ready |
| Реальный K8s smoke test | JWT-вход admin, создание/публикация, ответ с 1 баллом, сводка 1 ответа, Worker notification, автоматический `Closed`, HTTP 200 |
| Интерфейс | Проверены 1440×900 и 390×844, создание/публикация, мобильное прохождение и результаты |
| Частичный сбой | Realtime остановлен отдельно: опросы остаются доступны, inbox показывает ошибку с retry; затем сервис восстановлен |

## Что покрывают интеграционные сценарии

1. Реальный REST → PostgreSQL/outbox → RabbitMQ → Worker → сохраняемое уведомление.
2. Пять параллельных отправок одного аккаунта: ровно один успех и четыре 409.
3. Запрет доступа к чужому опросу, private results, admin API и account-only submit.
4. Закрытый опрос отклоняет ответы; устаревшая Version даёт 409.
5. Guest cookie, ограничения повторного прохождения, результаты после отправки.
6. Периодическая задача и закрытие по таймеру через команду Worker → API.
7. Два сообщения с одним business EventId не дублируют событие/уведомление.
8. Просроченная lease восстанавливается; две Worker-задачи не создают двойной отчёт.
9. Чужой fileId отклоняется; вложение доступно автору, скрыто в публичной статистике.
10. Poison message после retries попадает в `survey-changed_error`.

Каждый integration run использует собственные disposable PostgreSQL/RabbitMQ через Testcontainers. Базы работающего сайта тесты не очищают.

## Файлы доказательств

- `evidence/coverage.cobertura.xml` — исходный отчёт покрытия.
- `evidence/test-summary.json` — счётчики последнего успешного Release-прогона.
- `evidence/kubernetes-smoke.json` — результат реального сценария в minikube.
- `evidence/kubernetes-pods.json` — состояние Pod (значений Secret в нём нет).
- `evidence/prometheus-targets.json` — статусы scrape targets.
- `evidence/worker-traces.json` — две настоящие трассы Jaeger. Есть полный путь отправки ответа от HTTP до notification consumer и запросов PostgreSQL; персональных ответов в spans нет.
- `ui-evidence/` — снимки desktop/mobile, receipt, results, inbox, error и partial state. `report.json` прошёл skill evidence checker; снимки просмотрены при проверке.

## Исправления, найденные проверками

- Отключён schema caching в MassTransit lock provider: несколько разных service DbContext в одном integration-процессе иначе использовали неверную схему inbox. В рабочем запуске сервисы физически разделены, тест также проходит.
- UTC-дедлайны нормализованы до миллисекунд; проверка команды закрытия не зависит от потери 100ns ticks при записи в PostgreSQL.
- Nginx разрешает backend DNS динамически после перезапусков контейнеров; Kubernetes использует полные service DNS имена. Один и тот же образ обслуживает оба окружения.
- Исправлен порядок exception/request-logging middleware: ожидаемые 4xx не логируются как необработанные HTTP 500.

## Не запускалось / пределы проверки

- Внешний GitHub Actions и публикация в GHCR: репозиторий, runner и CI secrets ещё не подключены. Проверены локальные команды, соответствующие build/test/lint/docker стадиям; workflow подготовлен.
- Полный ELK-профиль не поднимался: предоставлены compose и конфигурация Filebeat → Logstash → Elasticsearch/Kibana. Prometheus и Jaeger проверены вживую.
- Яндекс Облако не использовалось.
- Нагрузочный тест, полный WCAG-аудит, внешнее penetration testing, backup restore и антивирус вложений не проводились. Не следует выдавать текущий отчёт за production-сертификацию.
- Для Realtime задана одна реплика; множество реплик потребует backplane. Масштабирование обработки Jobs проверено двумя исполнителями.

Снимки содержат учебную тестовую запись `course_demo` и созданную через интерфейс пятиминутку. Это реальные результаты локальной проверки, а не данные, автоматически подставляемые приложением.
