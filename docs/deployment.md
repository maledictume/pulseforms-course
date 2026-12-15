# Запуск и развёртывание

## Docker Compose

На Windows основной запуск — двойной щелчок по `START.cmd` либо одна команда `.\START.cmd` из папки проекта. Он использует встроенный Windows PowerShell 5.1, при необходимости запускает Docker Desktop, находит доступный Compose, сохраняет существующий `.env`, поднимает стенд и открывает сайт после проверок готовности.

Готовые образы используются без пересборки. `.\START.cmd -Build` собирает обновлённый код; при отсутствии образов сборка включается автоматически. Первый запуск/пересборка требует Интернета; при проблемах DNS Docker нужно восстановить сетевой доступ к registry/NuGet/npm/apt. Обычный запуск существующих образов не запускает сборку. `-NoBrowser` отключает открытие браузера; `-TimeoutSeconds 300` увеличивает ожидание Docker/готовности.

`scripts/init.ps1` (PowerShell 5.1+) или `bash scripts/init.sh` создаёт `.env`, если его нет. Windows launcher отказывается генерировать новые секреты при существующем томе БД без `.env`: необходимо восстановить исходный файл. На Linux/macOS `scripts/start.sh` по-прежнему собирает и запускает стенд. Базы и брокер имеют healthchecks; на первом запуске применяются EF migrations. На хост опубликованы только сайт и локальные панели управления, адрес привязан к 127.0.0.1.

Файлы вложений хранятся в базе API и входят в её backup. Для резервного копирования используйте `pg_dump` каждой из pf_api/pf_worker/pf_realtime с правами соответствующего владельца. Данные PostgreSQL/RabbitMQ/Prometheus сохраняются в именованных томах; Jaeger all-in-one хранит трассы в памяти для демонстрации.

## Разработка без контейнеризации приложений

Запустить PostgreSQL/RabbitMQ через compose. Для .NET процессов на хосте потребуется дополнительный compose override с loopback port mappings 5432/5672. Для каждого сервиса задать env:

```text
ConnectionStrings__Database=Host=localhost;Database=pf_api;Username=pf_api;Password=<secret>
Jwt__Key=<JWT_KEY>
Privacy__Key=<PRIVACY_KEY>                  # только API
RabbitMq__Host=localhost
RabbitMq__Port=5672
RabbitMq__Username=<RABBITMQ_USER>
RabbitMq__Password=<RABBITMQ_PASSWORD>
PublicOrigin=http://localhost:5173
Database__ApplyMigrations=true
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
```

Worker использует pf_worker, Realtime — pf_realtime, собственные credentials. Запускать API на 5080, Worker на 5081, Realtime на 5082; `npm run dev` в web стартует на 5173 и проксирует API/SignalR. Никакой in-memory подмены данных в обычном запуске нет.

## Kubernetes

Манифесты используют namespace `pulseforms`; Secret **не** хранится в файлах проекта. `scripts/deploy-minikube.ps1` предполагает настроенный выделенный minikube context, собирает/загружает образы и применяет ресурсы.

Ручной вариант:

```bash
minikube start --profile pulseforms --driver=docker --memory=4096
for service in Api Worker Realtime; do
  lower=$(printf '%s' "$service" | tr '[:upper:]' '[:lower:]')
  docker build --build-arg SERVICE="$service" -t "pulseforms-$lower:local" .
  minikube --profile pulseforms image load "pulseforms-$lower:local"
done
docker build -t pulseforms-web:local ./web
minikube --profile pulseforms image load pulseforms-web:local
kubectl --context pulseforms apply -f infra/k8s/namespace.yaml
kubectl --context pulseforms -n pulseforms create secret generic pulseforms-secrets --from-env-file=.env --dry-run=client -o yaml | kubectl --context pulseforms apply -f -
kubectl --context pulseforms -n pulseforms create configmap postgres-init --from-file=01-init.sh=infra/postgres/init.sh --dry-run=client -o yaml | kubectl --context pulseforms apply -f -
kubectl --context pulseforms -n pulseforms create configmap prometheus-config --from-file=prometheus.yml=infra/observability/prometheus-k8s.yml --dry-run=client -o yaml | kubectl --context pulseforms apply -f -
kubectl --context pulseforms apply -k infra/k8s/
kubectl --context pulseforms -n pulseforms rollout status deployment/api --timeout=300s
kubectl --context pulseforms -n pulseforms port-forward service/web 8080:80
```

Метрики: `kubectl --context pulseforms -n pulseforms port-forward service/prometheus 9090:9090`. Traces: `kubectl --context pulseforms -n pulseforms port-forward service/jaeger 16686:16686`. RabbitMQ: `kubectl --context pulseforms -n pulseforms port-forward service/rabbitmq 15672:15672`.

В minikube API, Worker и Realtime имеют по две реплики. Создание администратора сериализуется транзакционной блокировкой PostgreSQL. Jobs защищены lease и блокировками строк. При SignalR__Broadcast=true диспетчер через transactional outbox публикует LiveNotification. RabbitMQ маршрутизирует его в отдельную временную очередь live-<GUID> каждого экземпляра Realtime. Эти очереди не используют общий inbox: каждая реплика отправляет событие локальным соединениям пользователя. Клиент подключается напрямую по WebSocket без отдельного negotiate. После отключения уведомления доступны в БД. Compose использует одну реплику с прямой доставкой.

ELK в compose включается через `--profile elk`. Полный набор ELK не включён в базовые K8s manifests ради бюджета памяти minikube; конфигурации агентов и Logstash находятся в `infra/observability`. Для кластера с отдельным ELK использовать официальный Filebeat DaemonSet с namespace-фильтром pulseforms и приведённым конфигом, защищённый endpoint Logstash и собственную политику хранения.

## CI/CD настройка в GitHub

1. Создать репозиторий и загрузить исходники без `.env`, secrets, bin/obj/node_modules.
2. Основная ветка `main`. PR запускает pipeline с Docker на GitHub-hosted Ubuntu.
3. В repository settings включить требование успешного `build-test-lint` перед merge.
4. Для CD создать выделенный self-hosted Windows runner с меткой `pulseforms-minikube`, Docker, minikube, kubectl --context pulseforms и доступом к выделенному кластеру.
5. Добавить GitHub environment `course-demo`, repository или environment Secret `PULSEFORMS_ENV` — поля, аналогичные `.env`, со своими значениями.
6. Manual workflow run с `deploy=true`: сборка/проверки/публикация SHA-образов, затем deploy.

Pipeline не создаёт облачные ресурсы и не требует оплаты Яндекс Облака. Для облака нужны отдельные ingress/TLS, registry credentials, PV и секреты; этот опциональный путь не реализован.


Дополнительный ELK для Kubernetes: `kubectl --context pulseforms apply -k infra/k8s/elk`. Нужны дополнительная память и скачивание четырёх Elastic-образов. Базовые 4 GB рассчитаны на стенд без ELK; overlay проверен server dry-run, живой ELK в этой сдаче проверен через Compose.

Readiness возвращает 503 и при Degraded зависимостях. Liveness приложения проверяет только жизнь процесса. RabbitMQ использует TCP probes и ограниченные Erlang schedulers, чтобы проверка не перегружала маленький minikube. Smoke имеет отдельный асинхронный бюджет 150 секунд, включая возможную lease предыдущего Worker.


Grafana запускается в базовом Compose и Kubernetes: локально http://localhost:3000, в кластере Service grafana:3000 с PVC. ConfigMap создаются kustomize из общих provisioning-файлов. Init добавляет GRAFANA_ADMIN_PASSWORD в существующий .env без изменения прежних значений. После изменения dashboard JSON файловый provider подхватывает его автоматически. Инструкция — [grafana.md](grafana.md).
