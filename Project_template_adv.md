# Дополнительное задание: Istio / Circuit Breaker

Файл с конфигурацией:

- [src/kubernetes/circuit-breaker-config.yaml](src/kubernetes/circuit-breaker-config.yaml)

Что настроено:

- `DestinationRule` для `movies-service`
- `DestinationRule` для `monolith`
- `tcp.maxConnections: 1`
- `http.http1MaxPendingRequests: 1`
- `http.maxRequestsPerConnection: 1`
- `outlierDetection.consecutive5xxErrors: 1`
- `outlierDetection.interval: 1s`
- `outlierDetection.baseEjectionTime: 30s`
- `outlierDetection.maxEjectionPercent: 100`

Порядок применения:

```powershell
helm repo add istio https://istio-release.storage.googleapis.com/charts
helm repo update

helm install istio-base istio/base -n istio-system --set defaultRevision=default --create-namespace
helm install istio-ingressgateway istio/gateway -n istio-system
helm install istiod istio/istiod -n istio-system --wait

helm install cinemaabyss .\src\kubernetes\helm --namespace cinemaabyss --create-namespace
kubectl label namespace cinemaabyss istio-injection=enabled --overwrite
kubectl apply -f .\src\kubernetes\circuit-breaker-config.yaml -n cinemaabyss
```

Проверка через Fortio:

```powershell
kubectl apply -f https://raw.githubusercontent.com/istio/istio/release-1.25/samples/httpbin/sample-client/fortio-deploy.yaml -n cinemaabyss
$FORTIO_POD = (kubectl get pod -n cinemaabyss -o name | Select-String fortio | Select-Object -First 1).ToString().Replace('pod/','')
kubectl exec -n cinemaabyss $FORTIO_POD -c fortio -- fortio load -c 50 -qps 0 -n 500 -loglevel Warning http://movies-service:8081/api/movies
kubectl exec -n cinemaabyss $FORTIO_POD -c istio-proxy -- pilot-agent request GET stats | Select-String 'movies-service|pending|overflow'
```

Ожидаемый результат:

- часть запросов получает `503`;
- в статистике Envoy появляются счётчики `upstream_rq_pending_overflow`, `upstream_rq_pending_total` и метрики `outlier_detection`.

Скриншоты:

Состояние pod'ов Istio и приложения:

![Istio stats](docs/screenshots/task-5/istio-stats.png)

Вывод Fortio:

![Fortio logs](docs/screenshots/task-5/fortio-logs.png)

![Fortio logs 2](docs/screenshots/task-5/fortio-logs-2.png)

Статистика circuit breaker / Envoy:

![Circuit breaker stats log](docs/screenshots/task-5/circuit-breaker-stats-log.png)
