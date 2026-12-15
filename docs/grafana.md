# Grafana: дашборд PulseForms

На Windows дважды щёлкните `GRAFANA.cmd` в корне проекта. Скрипт сам запускает Docker Desktop, поднимает Prometheus и Grafana, ждёт их готовности и открывает дашборд. Для запуска без браузера: `.\GRAFANA.cmd -NoBrowser`. Для метрик приложения запустите сайт через `START.cmd`; отдельный запуск мониторинга не запускает API, Worker и Realtime.

Адрес: http://localhost:3000. Прямая ссылка: http://localhost:3000/d/pulseforms-overview. Просмотр без входа, роль Viewer; настройки редактируются в исходниках и загружаются автоматически.

## Что показывать на защите

1. Верхняя строка: четыре источника метрик UP, принятые ответы, HTTP-запросы/сек, доля 5xx, незавершённые Jobs, подключения SignalR.
2. HTTP: нагрузка и p95 времени ответа по API/Worker/Realtime. Health и /metrics исключены из пользовательского HTTP-трафика.
3. RabbitMQ: ожидающие и неподтверждённые сообщения; Jobs: число попыток и средняя длительность после запуска Worker.
4. Память и CPU процессов, HTTP-коды за выбранный период, ошибки Jobs и повторные доставки RabbitMQ.
5. Отправить новый ответ на сайте, подождать 10 секунд — счётчик ответов и графики обновятся. Для проверки Jobs задать опросу дедлайн и дождаться автоматического закрытия.

Число ответов и выполнений — процессные счётчики, они сбрасываются при перезапуске соответствующего сервиса. Pending включает будущие Pending и текущие Running Jobs. Для ещё не созданных счётчиков показан 0. Все значения берутся из Prometheus, демонстрационных чисел в дашборде нет.

## Где конфигурация

- `infra/observability/grafana/dashboards/pulseforms.json` — 16 панелей и PromQL.
- `infra/observability/grafana/provisioning/datasources/prometheus.yml` — источник `http://prometheus:9090`, стабильный UID `pulseforms-prometheus`.
- `infra/observability/grafana/provisioning/dashboards/pulseforms.yml` — автоматическая загрузка дашборда.
- `compose.yaml` — Grafana 13.3.3, порт только `127.0.0.1:3000`, отдельный том, provisioning mounts.
- `infra/k8s/grafana.yaml` и `infra/observability/grafana/kustomization.yaml` — Deployment/Service/PVC и ConfigMap из тех же файлов.
- `scripts/init.ps1` / `init.sh` — добавление отдельного случайного Grafana admin secret без ротации существующих секретов.

Администратор Grafana: `admin`, пароль — `GRAFANA_ADMIN_PASSWORD` в `.env` или K8s Secret. Это bootstrap-пароль для новой базы Grafana; его дальнейшая ротация выполняется средствами Grafana. Секреты не включены в Git. Автоматическая установка внешних plugins и analytics отключены; панели используют встроенные возможности.

Файлы дашборда перечитываются polling-проверкой каждые 30 секунд: это надёжно работает с Windows bind mounts и K8s ConfigMaps. Обновление значений графиков выполняется отдельно, каждые 10 секунд.

## Kubernetes

Grafana входит в базовый `kubectl apply -k infra/k8s`. Secret `pulseforms-secrets` должен содержать `GRAFANA_ADMIN_PASSWORD`. Init и CI-конфигурация создают его из приватного env-файла. Для доступа: `kubectl --context pulseforms -n pulseforms port-forward service/grafana 3000:3000`. Когда локальный Compose уже занял 3000, используйте `3001:3000` и http://localhost:3001.

## Проверки

Prometheus config проверяется promtool, dashboard JSON — JSON parser, Compose — config --quiet; проверки входят в CI. Регрессии init проверяют сохранение старых секретов и отсутствие ротации при повторном запуске. Реальные панели и datasource проверяются через Grafana API и браузер; K8s-манифесты — через server dry-run и rollout.
