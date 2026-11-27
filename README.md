# PhotoLab

Навчальний застосунок для лабораторних робіт з дисципліни «Аналіз продуктивності та оптимізація ПЗ».
ASP.NET Core 8 (Web API) + HTML/JS (`wwwroot`) + SQLite + ImageSharp.

Користувач завантажує фото та обирає фільтр. Фото потрапляє в чергу, фоновий воркер накладає
фільтр, створює мініатюру й автоматично тегує зображення (орієнтація, яскравість, домінантний колір).

## Швидкий старт

```bash
# 1. Відновити пакети (створить packages.lock.json, його потрібно закомітити для Trivy)
dotnet restore

# 2. Тести
dotnet test

# 3. Локальний запуск
dotnet run --project src/PhotoLab        # http://localhost:5000 (порт у консолі)

# 4. Усе разом: застосунок + Jaeger + Prometheus + Grafana
docker compose up --build
```

| Сервіс | URL |
|---|---|
| PhotoLab | http://localhost:8080 |
| Метрики | http://localhost:8080/metrics |
| Jaeger | http://localhost:16686 |
| Prometheus | http://localhost:9090 |
| Grafana | http://localhost:3000 (admin / admin, datasource вже підключений) |

> Проєкт написано без компіляції в середовищі генерації. Якщо `dotnet build` покаже помилку
> (наприклад, через версію пакета), виправ її та закомітити; зазвичай це одна-дві правки.

## Генерація навантаження

```bash
# 10 синтетичних фото 1000x700 з фільтром blur (сильне CPU-навантаження)
curl -X POST "http://localhost:8080/api/dev/generate?count=10&filter=blur"
```

Те саме робить кнопка «Згенерувати 10 тестових фото» в інтерфейсі.

## API

| Метод | Шлях | Опис |
|---|---|---|
| POST | `/api/photos` | multipart: `file`, `filter` (`none/grayscale/sepia/invert/blur`) |
| GET | `/api/photos` | список (до 100) |
| GET | `/api/photos/{id}` | один запис |
| GET | `/api/photos/{id}/{original\|processed\|thumbnail}` | зображення |
| DELETE | `/api/photos/{id}` | видалити |
| POST | `/api/dev/generate?count=&filter=` | згенерувати тестові фото |
| DELETE | `/api/dev/purge` | видалити все (заголовок `X-Admin-Key`) |
| GET | `/health`, `/metrics` | health-check, Prometheus |

## Навмисні недоліки (Intentional flaws)

Усі позначені в коді коментарем `FLAW`. Після аналізу їх виправляють, а в звіті порівнюють «до/після».

| # | Де | Недолік | Чим знаходиться | Як виправити |
|---|---|---|---|---|
| 1 | `ImageProcessor.ApplyBlur` | Наївний box blur: `List` і 3 LINQ-проходи на кожен піксель, O(w·h·r²) | flame graph (`dotnet-trace`), `cpu-usage`, histogram `photolab_processing_seconds` | `image.Mutate(c => c.GaussianBlur(...))` або `ProcessPixelRows` |
| 2 | `ImageProcessor` (Grayscale/Sepia/Invert) | Дубльований код, повільний індексатор `image[x,y]` | Sonar: Duplications | Один метод із делегатом + `ProcessPixelRows` / `Mutate` |
| 3 | `LocalStorageService.OpenReadAsync` | Весь файл читається в пам'ять (`ReadAllBytesAsync`) | `gc-heap-size`, LOH, gcdump | Повертати `FileStream` |
| 4 | `ThumbnailCache` + `ProcessingWorker` | Статичний список мініатюр, що тільки росте (витік пам'яті) | `dotnet-counters` (working-set росте), `dotnet-gcdump` | `IMemoryCache` з лімітом або прибрати |
| 5 | `PhotosController.List` | N+1: окремий запит тегів для кожного фото | Jaeger: багато спанів `LoadTags` | `.Include(p => p.Tags)` |
| 6 | `LocalTaggingService` | Повторне декодування зображення + прохід по пікселях | flame graph | Передавати вже декодоване зображення, `ProcessPixelRows` |
| 7 | `ChannelQueueService` | Необмежена черга, немає back-pressure | метрика `photolab_queue_length` | `Channel.CreateBounded` |
| 8 | `ImageProcessor.Process` | Невикористана змінна `started`, закоментований код | Sonar: Code Smells | Видалити |
| 9 | `ProcessingWorker` | Порожній `catch (Exception)` | Sonar: Code Smells | Логувати помилку |
| 10 | `DevController` | Захардкоджений пароль `AdminPassword` | Sonar: Security Hotspot / Vulnerability | Секрет із конфігурації / змінної середовища |
| 11 | `PhotoLab.csproj` | `SixLabors.ImageSharp 3.1.4`, `Newtonsoft.Json 12.0.1` із відомими CVE | Trivy (`fs`, `image`), `dotnet list package --vulnerable` | Оновити до актуальних версій |
| 12 | `Dockerfile` | Контейнер працює від root | Trivy misconfig (DS002) | `USER $APP_UID` |

## Відповідність пунктам Лаби 1

| Пункт завдання | Де в проєкті |
|---|---|
| 2. Аналіз CPU / I/O / memory | `dotnet-counters`, метрики Prometheus, навантаження через `/api/dev/generate` |
| 3. Логування й трейсинг | Serilog (`Program.cs`, `TraceId` у логах), OpenTelemetry → Jaeger, власні спани `ProcessPhoto`, `ImageProcessor.Process`, `LoadTags` |
| 4. Профілювання | `dotnet-trace collect -p <PID> --format Speedscope`, `dotnet-gcdump` |
| 5. Sonar | `.github/workflows/ci.yml` (потрібні `SONAR_TOKEN`, org, project key) |
| 6. `.editorconfig` | `.editorconfig` у корені |
| 7. Trivy | `docker run --rm -v "$PWD":/src aquasec/trivy fs /src` та `trivy image` (див. також CI) |
| 8. Метрики | `prometheus-net`: `photolab_photos_uploaded_total`, `photolab_processing_seconds`, `photolab_queue_length`, `photolab_processing_failures_total` + HTTP-метрики |
| 9. CI | `.github/workflows/ci.yml` (build, test, Sonar, Trivy) |
| 10. C4 | `docs/c4-container.puml` |

### Корисні PromQL-запити

```
sum(rate(http_requests_received_total[1m]))
histogram_quantile(0.95, sum(rate(photolab_processing_seconds_bucket[1m])) by (le, filter))
photolab_queue_length
process_working_set_bytes
rate(process_cpu_seconds_total[1m])
```

## Заготовка під Лабу 2 (хмарні сервіси)

Інтерфейси вже відокремлені, тож для кожного провайдера достатньо додати реалізацію й
змінити реєстрацію в `Program.cs`:

| Інтерфейс | AWS | Azure | Google Cloud |
|---|---|---|---|
| `IStorageService` | S3 | Blob Storage | Cloud Storage |
| `IQueueService` | SQS | Service Bus | Pub/Sub |
| `ITaggingService` | Rekognition | AI Vision | Vision API |
| `IImageProcessor` (воркер) | Lambda | Functions | Cloud Functions |
| Метадані (замість SQLite) | DynamoDB / RDS | Cosmos DB / Azure SQL | Firestore / Cloud SQL |
