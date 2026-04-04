# C4 Container Diagram

```mermaid
C4Container
title To-Be архитектура CinemaAbyss

Person(user, "Пользователь", "Смотрит контент с web/mobile/smart TV")

System_Ext(payment, "Платёжная система", "Внешний провайдер оплат")
System_Ext(content, "Внешние онлайн-кинотеатры", "Источники фильмов и сериалов")
System_Ext(recommendation, "Рекомендательная система", "Сторонний сервис рекомендаций")

Container_Boundary(cinema, "CinemaAbyss") {
    Container(proxy, "Proxy / API Gateway", "ASP.NET Core", "Единая точка входа, Strangler Fig и feature flags")
    Container(monolith, "Monolith", "Go", "Пользователи, платежи, подписки и legacy-часть API")
    Container(movies, "Movies Service", "Go", "Каталог фильмов, метаданные, жанры, рейтинги")
    Container(events, "Events Service", "ASP.NET Core + Kafka", "Публикует и читает события User/Movie/Payment")
    Container(adapter, "Recommendation Adapter", "Worker / Integration", "Асинхронная интеграция с рекомендательной системой")
    ContainerDb(postgres, "PostgreSQL", "PostgreSQL", "Операционные данные сервиса")
    ContainerQueue(kafka, "Kafka", "Kafka", "Доменные события и интеграционные сообщения")
}

Rel(user, proxy, "HTTPS / REST")
Rel(proxy, monolith, "REST /api/users /api/payments /api/subscriptions")
Rel(proxy, movies, "REST /api/movies")
Rel(proxy, events, "REST /api/events")

Rel(monolith, postgres, "SQL")
Rel(movies, postgres, "SQL")
Rel(events, kafka, "Produce / consume")
Rel(adapter, kafka, "Consume")

Rel(monolith, payment, "HTTPS")
Rel(monolith, content, "REST / batch")
Rel(adapter, recommendation, "Async integration")
```

## Домены

- `Catalog / Metadata` -> `movies-service`
- `Users / Identity` -> пока остаётся в монолите
- `Billing / Subscriptions` -> пока остаётся в монолите
- `Events / Integrations` -> `events-service` + Kafka
- `Edge / Routing` -> `proxy-service`

## Почему такая схема

- Позволяет вынести `movies` первым без простоя и без изменения клиентского API.
- Даёт контролируемую миграцию трафика через feature flag и процентную маршрутизацию.
- Подготавливает систему к переходу на асинхронные интеграции и к дальнейшему дроблению монолита.
- Совместима с Kubernetes, Helm и Istio.
