# Архитектура микросервисов CinemaAbyss

## Обзор

В проекте реализовано:

- выделение `movies-service` из монолита по паттерну Strangler Fig;
- `proxy-service` как API Gateway;
- `events-service` с Kafka producer/consumer;
- развертывание в Kubernetes;
- Helm-чарт для развертывания сервисов;
- конфигурация Istio Circuit Breaker.

## Компоненты

### Монолит

Монолит обрабатывает:

- пользователей;
- платежи;
- подписки;
- legacy-часть API.

Расположение: `src/monolith/`

### Movies Service

Отвечает за:

- каталог фильмов;
- метаданные;
- жанры;
- рейтинги.

Расположение: `src/microservices/movies/`

### Events Service

Отвечает за:

- события фильмов;
- события пользователей;
- события платежей;
- публикацию и чтение сообщений Kafka.

Расположение: `src/microservices/events/`

### Proxy Service

Отвечает за:

- маршрутизацию запросов;
- постепенную миграцию `/api/movies`;
- единую точку входа для клиентов.

Расположение: `src/microservices/proxy/`

## Инфраструктура

- Kubernetes-манифесты: `src/kubernetes/`
- Helm chart: `src/kubernetes/helm/`
- Kafka: `src/kubernetes/kafka/`
- GitHub Actions: `.github/workflows/`

## Локальный запуск через Docker Compose

Запуск:

```bash
docker compose up -d --build
```

Сервисы:

- Monolith: `http://localhost:8080`
- Movies Service: `http://localhost:8081`
- Events Service: `http://localhost:8082`
- Proxy Service: `http://localhost:8000`
- Kafka UI: `http://localhost:8090`

Остановка:

```bash
docker compose down -v
```

## Kubernetes

Базовое развертывание:

```bash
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
```

## Helm

Установка chart:

```bash
helm install cinemaabyss .\src\kubernetes\helm --namespace cinemaabyss --create-namespace
```

## Istio

Установка:

```bash
helm repo add istio https://istio-release.storage.googleapis.com/charts
helm repo update
helm install istio-base istio/base -n istio-system --set defaultRevision=default --create-namespace
helm install istio-ingressgateway istio/gateway -n istio-system
helm install istiod istio/istiod -n istio-system --wait
```

Применение circuit breaker:

```bash
kubectl label namespace cinemaabyss istio-injection=enabled --overwrite
kubectl apply -f .\src\kubernetes\circuit-breaker-config.yaml -n cinemaabyss
```

## Postman / Newman

Запуск тестов:

```bash
cd tests/postman
npm install
npm run test:local
```

или

```bash
npm run test:docker
```

## Проверка по заданиям

### Задание 2.2

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2
docker compose up -d --build
cd tests\postman
npm run test:docker
```

Для скриншотов:

- результат прогона тестов;
- Kafka UI: `http://localhost:8090`;
- логи `events-service`:

```powershell
cd C:\Users\AKhamzaev\source\practicum\Project-2
docker compose logs --tail=200 events-service
```

### Задание 3.2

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

Добавить в `hosts`:

```text
127.0.0.1 cinemaabyss.example.com
```

Проверка:

```powershell
curl https://cinemaabyss.example.com/api/movies
cd tests\postman
npm run test:kubernetes
kubectl logs -n cinemaabyss deployment/events-service --tail=200
```

### Задание 5

```powershell
helm repo add istio https://istio-release.storage.googleapis.com/charts
helm repo update
helm install istio-base istio/base -n istio-system --set defaultRevision=default --create-namespace
helm install istio-ingressgateway istio/gateway -n istio-system
helm install istiod istio/istiod -n istio-system --wait
helm install cinemaabyss .\src\kubernetes\helm --namespace cinemaabyss --create-namespace
kubectl label namespace cinemaabyss istio-injection=enabled --overwrite
kubectl apply -f .\src\kubernetes\circuit-breaker-config.yaml -n cinemaabyss
kubectl apply -f https://raw.githubusercontent.com/istio/istio/release-1.25/samples/httpbin/sample-client/fortio-deploy.yaml -n cinemaabyss
$FORTIO_POD = (kubectl get pod -n cinemaabyss -o name | Select-String fortio | Select-Object -First 1).ToString().Replace('pod/','')
kubectl exec -n cinemaabyss $FORTIO_POD -c fortio -- fortio load -c 50 -qps 0 -n 500 -loglevel Warning http://movies-service:8081/api/movies
kubectl exec -n cinemaabyss $FORTIO_POD -c istio-proxy -- pilot-agent request GET stats | Select-String 'movies-service|pending|overflow'
```
