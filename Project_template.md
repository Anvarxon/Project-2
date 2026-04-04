# Проектная работа 2: CinemaAbyss

## Задание 1. Проектирование архитектуры

Ссылка на контейнерную диаграмму C4:
[docs/c4-container-diagram.md](docs/c4-container-diagram.md)

Ключевые решения:

- Домен `movies` вынесен в отдельный микросервис.
- `proxy-service` используется как единая точка входа и реализует Strangler Fig.
- Домены `users`, `payments`, `subscriptions` пока остаются в монолите.
- Для событийного взаимодействия добавлен `events-service` и Kafka.
- Целевая схема рассчитана на развертывание в Kubernetes с Helm и Istio.

## Задание 2. Реализация прокси-сервиса и Kafka

### 1. Proxy

Реализация:

- Сервис реализован на `ASP.NET Core` / `C#` в [src/microservices/proxy](src/microservices/proxy).
- `GET /health` возвращает статус прокси.
- `/api/movies` маршрутизируется либо в `movies-service`, либо в монолит в зависимости от `GRADUAL_MIGRATION` и `MOVIES_MIGRATION_PERCENT`.
- `/api/events` направляется в `events-service`.
- Остальные API-запросы направляются в монолит.

Файлы:

- [src/microservices/proxy/Program.cs](src/microservices/proxy/Program.cs)
- [src/microservices/proxy/Dockerfile](src/microservices/proxy/Dockerfile)

Проверка:

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2
docker compose up -d --build
curl http://localhost:8000/api/movies
```

Для проверки постепенной миграции нужно изменить `MOVIES_MIGRATION_PERCENT` в `docker-compose.yml` и повторить запросы к `/api/movies`.

### 2. Kafka MVP

Реализация:

- Сервис реализован на `ASP.NET Core` / `C#` в [src/microservices/events](src/microservices/events).
- Реализованы эндпоинты:
  - `GET /api/events/health`
  - `POST /api/events/movie`
  - `POST /api/events/user`
  - `POST /api/events/payment`
- При вызове API сервис публикует событие в Kafka и читает его consumer-ом с записью в лог.

Файлы:

- [src/microservices/events/Program.cs](src/microservices/events/Program.cs)
- [src/microservices/events/Dockerfile](src/microservices/events/Dockerfile)
- [src/microservices/events/NuGet.config](src/microservices/events/NuGet.config)

Проверка:

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2\tests\postman
npm run test:docker
```
Или импортируйте файл с тестами в Postman и запустите коллекция (Run)

Для скриншотов:

- окно с результатом Postman/Newman-тестов;
- Kafka UI: [http://localhost:8090](http://localhost:8090);
- логи обработки событий:

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2
docker compose logs --tail=200 events-service
```

Скриншоты:

Результаты API-тестов:

![API Test 1](docs/screenshots/task-2-part-2/api-test-1.png)
![API Test 2](docs/screenshots/task-2-part-2/api-test-2.png)
![API Test 3](docs/screenshots/task-2-part-2/api-test-3.png)
![API Test 4](docs/screenshots/task-2-part-2/api-test-4.png)
![API Test 5](docs/screenshots/task-2-part-2/api-test-5.png)

Состояние топиков Kafka:

![TOPICs list](docs/screenshots/task-2-part-2/topics-list.png)
![TOPIC movie-events](docs/screenshots/task-2-part-2/topic-movie-events.png)
![TOPIC payment-events](docs/screenshots/task-2-part-2/topic-payment-events.png)
![TOPIC user-events](docs/screenshots/task-2-part-2/topic-user-events.png)

## Задание 3. Реализация CI/CD-пайплайнов

### CI/CD

Что сделано:

- Обновлён workflow [`.github/workflows/docker-build-push.yml`](.github/workflows/docker-build-push.yml).
- Добавлена сборка образов `monolith`, `movies-service`, `events-service`, `proxy-service`.
- Обновлён workflow [`.github/workflows/api-tests.yml`](.github/workflows/api-tests.yml) для запуска API-тестов.

### Proxy в Kubernetes

Что сделано:

- Добавлены Deployment и Service для:
  - [src/kubernetes/events-service.yaml](src/kubernetes/events-service.yaml)
  - [src/kubernetes/proxy-service.yaml](src/kubernetes/proxy-service.yaml)
- Обновлён ingress:
  - [src/kubernetes/ingress.yaml](src/kubernetes/ingress.yaml)
- Добавлен TLS-секрет:
  - [src/kubernetes/ingress-tls-secret.yaml](src/kubernetes/ingress-tls-secret.yaml)
- Обновлены манифесты образов:
  - [src/kubernetes/monolith.yaml](src/kubernetes/monolith.yaml)
  - [src/kubernetes/movies-service.yaml](src/kubernetes/movies-service.yaml)
  - [src/kubernetes/events-service.yaml](src/kubernetes/events-service.yaml)
  - [src/kubernetes/proxy-service.yaml](src/kubernetes/proxy-service.yaml)

Проверка:

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2
kubectl apply -f src/kubernetes/namespace.yaml
kubectl apply -f src/kubernetes/configmap.yaml
kubectl apply -f src/kubernetes/secret.yaml
kubectl apply -f src/kubernetes/dockerconfigsecret.yaml
kubectl apply -f src/kubernetes/postgres-init-configmap.yaml
kubectl apply -f src/kubernetes/postgres.yaml
kubectl apply -f src/kubernetes/kafka/kafka.yaml
kubectl apply -f src/kubernetes/monolith.yaml
kubectl apply -f src/kubernetes/movies-service.yaml
kubectl apply -f src/kubernetes/events-service.yaml
kubectl apply -f src/kubernetes/proxy-service.yaml
kubectl apply -f src/kubernetes/ingress-tls-secret.yaml
kubectl apply -f src/kubernetes/ingress.yaml
kubectl get pods -n cinemaabyss
minikube addons enable ingress
minikube tunnel
```

Нужно добавить в `hosts`:

```text
127.0.0.1 cinemaabyss.example.com
```

Проверка URL:

```powershell
curl https://cinemaabyss.example.com/api/movies
```

Postman-тесты:

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2\tests\postman
npm run test:kubernetes
```

Логи `event-service` для скриншота:

```powershell
kubectl logs -n cinemaabyss deployment/events-service --tail=200
```

Скриншоты:

Вывод при вызове `https://cinemaabyss.example.com/api/movies`:

![Задание 3.2 movies](docs/screenshots/task-3-part-2/movies-output.png)

Логи `event-service` после запуска тестов:

![Задание 3.2 event-service logs](docs/screenshots/task-3-part-2/event-service-logs.png)

## Задание 4. Реализация Helm-чартов

Что сделано:

- Обновлены repository образов в [src/kubernetes/helm/values.yaml](src/kubernetes/helm/values.yaml).
- Заполнены шаблоны:
  - [src/kubernetes/helm/templates/services/proxy-service.yaml](src/kubernetes/helm/templates/services/proxy-service.yaml)
  - [src/kubernetes/helm/templates/services/events-service.yaml](src/kubernetes/helm/templates/services/events-service.yaml)
- Добавлен шаблон TLS-секрета:
  - [src/kubernetes/helm/templates/tls-secret.yaml](src/kubernetes/helm/templates/tls-secret.yaml)

Проверка:

```powershell
helm install cinemaabyss .\src\kubernetes\helm --namespace cinemaabyss --create-namespace
minikube tunnel
curl https://cinemaabyss.example.com/api/movies
```

## Задание 5. Развёртывание Istio

Файлы:

- [src/kubernetes/circuit-breaker-config.yaml](src/kubernetes/circuit-breaker-config.yaml)
- [Project_template_adv.md](Project_template_adv.md)

Что настроено:

- `DestinationRule` для `movies-service`
- `DestinationRule` для `monolith`
- Ограничения на соединения и pending requests
- `outlierDetection` для выброса проблемных экземпляров
